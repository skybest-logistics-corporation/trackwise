using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Abstractions.Modules.Operations.FreightForwarding;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Integrations.Monday.Services;

internal sealed class MondaySyncService(
    ITenantUnitOfWork tenantUow,
    IMondayClient monday,
    IWorkfileReferenceGenerator references,
    ILogger<MondaySyncService> logger) : IMondaySyncService
{
    private static readonly HashSet<string> RemovalEvents = ["delete_pulse", "archive_pulse"];

    public async Task<MondaySyncSummary> CatchUpAsync(MondayTenantBoards boards, CancellationToken ct = default)
    {
        var totals = new Totals();
        foreach (var (kind, boardId) in boards.InSyncOrder())
        {
            if (boardId == 0)
            {
                continue;
            }

            var state = await tenantUow.Repository<MondayBoardSync>().GetAsync(b => b.BoardId == boardId, ct);
            if (state is null)
            {
                state = new MondayBoardSync { Kind = kind, BoardId = boardId };
                await tenantUow.Repository<MondayBoardSync>().AddAsync(state, ct);
            }

            try
            {
                await CatchUpBoardAsync(kind, state, totals, ct);
                state.LastError = null;
            }
            catch (MondayApiException ex)
            {
                logger.LogWarning("Monday catch-up of the {Kind} board {BoardId} failed: {Message}", kind, boardId,
                    ex.Message);
                state.LastError = Truncate(ex.Message, 1000);
                totals.Errors.Add($"{kind}: {ex.Message}");
            }

            state.LastSyncedAt = DateTime.UtcNow;
            await tenantUow.SaveChangesAsync(ct);
        }

        return new MondaySyncSummary(totals.RowsRead, totals.StatusChanges, totals.WriteBacks, totals.Errors);
    }

    public async Task SyncItemsAsync(MondayBoardKind kind, IReadOnlyCollection<long> itemIds,
        CancellationToken ct = default)
    {
        var snapshots = await monday.GetItemsAsync(itemIds, ct);
        var totals = new Totals();
        await ApplyAsync(kind, snapshots, [], itemIds.Except(snapshots.Select(s => s.Id)).ToList(), totals, ct);
    }

    private async Task CatchUpBoardAsync(MondayBoardKind kind, MondayBoardSync state, Totals totals,
        CancellationToken ct)
    {
        if (state.ActivityCursor is null)
        {
            // Activity after this moment is picked up by the next run; re-reading a row twice is harmless.
            var startedAt = DateTime.UtcNow.AddMinutes(-1);
            var all = await monday.GetBoardItemsAsync(state.BoardId, ct);
            await ApplyAsync(kind, all, [], [], totals, ct);
            state.ActivityCursor = startedAt;
            return;
        }

        var activity = await monday.GetActivityAsync(state.BoardId, state.ActivityCursor.Value, ct);
        if (activity.Count == 0)
        {
            return;
        }

        var schema = MondayBoardSchema.For(kind);
        var touched = activity
            .Where(a => a.ColumnId is null || !MondayBoardSchema.TrackWiseColumns.Contains(a.ColumnId))
            .Select(a => a.ItemId)
            .Distinct()
            .ToList();
        var statusMoves = activity.Where(a => a.ColumnId == schema.StatusColumn).ToList();
        var removed = activity.Where(a => RemovalEvents.Contains(a.Event)).Select(a => a.ItemId).ToHashSet();

        var snapshots = touched.Count > 0 ? await monday.GetItemsAsync(touched, ct) : [];
        var gone = touched.Where(id => removed.Contains(id) || snapshots.All(s => s.Id != id)).ToList();
        await ApplyAsync(kind, snapshots, statusMoves, gone, totals, ct);

        state.ActivityCursor = activity.Max(a => a.At);
    }

    private async Task ApplyAsync(MondayBoardKind kind, IReadOnlyList<MondayItemSnapshot> snapshots,
        IReadOnlyList<MondayActivity> statusMoves, IReadOnlyList<long> goneIds, Totals totals, CancellationToken ct)
    {
        var schema = MondayBoardSchema.For(kind);
        var ids = snapshots.Select(s => s.Id).Concat(goneIds).Distinct().ToList();
        var items = await tenantUow.Repository<MondayItem>().Query()
            .Where(i => ids.Contains(i.ItemId))
            .ToDictionaryAsync(i => i.ItemId, ct);
        var itemKeys = items.Values.Select(i => i.Id).ToList();
        var log = await tenantUow.Repository<MondayStatusChange>().Query()
            .Where(c => itemKeys.Contains(c.MondayItemId))
            .ToListAsync(ct);

        var context = await LoadContextAsync(kind, snapshots, ct);
        var now = DateTime.UtcNow;
        var pending = new List<(MondayItem Item, MondayItemSnapshot Snapshot)>();

        foreach (var snapshot in snapshots)
        {
            totals.RowsRead++;
            var isNew = !items.TryGetValue(snapshot.Id, out var item);
            if (isNew)
            {
                item = new MondayItem
                {
                    Kind = kind, BoardId = snapshot.BoardId, ItemId = snapshot.Id, Name = snapshot.Name
                };
                await tenantUow.Repository<MondayItem>().AddAsync(item, ct);
                items[snapshot.Id] = item;
            }

            Copy(schema, snapshot, item!, now);
            var status = snapshot.Text(schema.StatusColumn);
            var moves = statusMoves.Where(a => a.ItemId == snapshot.Id).OrderBy(a => a.At).ToList();
            var itemLog = log.Where(c => c.MondayItemId == item!.Id).ToList();

            if (isNew)
            {
                var first = moves.Count > 0 ? moves[0].PreviousLabel : status;
                totals.StatusChanges += await AddChangeAsync(item!, itemLog, log, null, first, snapshot.CreatedAt, null,
                    MondayChangeSource.FirstSeen, ct);
            }

            foreach (var move in moves)
            {
                totals.StatusChanges += await AddChangeAsync(item!, itemLog, log, move.PreviousLabel, move.Label,
                    move.At, move.UserId, MondayChangeSource.ActivityLog, ct);
            }

            var lastLogged = itemLog.OrderBy(c => c.ChangedAt).LastOrDefault();
            if (lastLogged is not null && lastLogged.ToStatus != status)
            {
                totals.StatusChanges += await AddChangeAsync(item!, itemLog, log, lastLogged.ToStatus, status, now, null,
                    MondayChangeSource.Webhook, ct);
            }

            item!.Status = status;
            item.StatusSince = itemLog.Where(c => c.ToStatus == status).Select(c => (DateTime?)c.ChangedAt).Max()
                               ?? snapshot.CreatedAt;
            pending.Add((item, snapshot));
        }

        foreach (var goneId in goneIds)
        {
            if (items.TryGetValue(goneId, out var gone))
            {
                gone.IsRemoved = true;
                gone.LastSyncedAt = now;
            }
        }

        foreach (var (item, snapshot) in pending)
        {
            await DeriveAsync(schema, item, snapshot, context, ct);
        }

        await tenantUow.SaveChangesAsync(ct);

        foreach (var (item, snapshot) in pending)
        {
            totals.WriteBacks += await WriteBackAsync(schema, item, snapshot, context, ct);
        }
    }

    private static void Copy(MondayBoardSchema schema, MondayItemSnapshot s, MondayItem item, DateTime now)
    {
        item.Name = Truncate(s.Name, 300);
        item.BoardId = s.BoardId;
        item.GroupTitle = s.GroupTitle is null ? null : Truncate(s.GroupTitle, 200);
        item.ValuesJson = JsonSerializer.Serialize(s.Columns
            .Where(c => c.Value.Text is not null || c.Value.LinkedItemIds.Count > 0)
            .ToDictionary(c => c.Key,
                c => c.Value.LinkedItemIds.Count > 0 ? string.Join(",", c.Value.LinkedItemIds) : c.Value.Text));
        item.AccountItemId = Link(s, schema.AccountColumn);
        item.InquiryItemId = Link(s, schema.InquiryColumn);
        item.QuotationItemId = Link(s, schema.QuotationColumn);
        item.TariffItemId = Link(s, schema.TariffColumn);
        item.Date = schema.DateColumn is not null &&
                    DateOnly.TryParse(s.Text(schema.DateColumn), CultureInfo.InvariantCulture, out var d)
            ? d
            : null;
        item.Service = Clip(s, schema.ServiceColumn, 100);
        item.Reason = Clip(s, schema.ReasonColumn, 200);
        item.Cost = Number(s, schema.CostColumn);
        if (schema.AmountColumn is not null)
        {
            item.Amount = Number(s, schema.AmountColumn);
        }

        item.SubitemCount = s.SubitemCount;
        item.MondayCreatedAt = s.CreatedAt;
        item.MondayUpdatedAt = s.UpdatedAt;
        item.IsRemoved = s.State != "active";
        item.LastSyncedAt = now;
    }

    /// <summary>
    /// Adds a status change unless the log already has it. A webhook re-read and the activity log
    /// report the same change minutes apart; the activity log's exact time and author win.
    /// </summary>
    private async Task<int> AddChangeAsync(MondayItem item, List<MondayStatusChange> itemLog,
        List<MondayStatusChange> allLog, string? from, string? to, DateTime at, long? by, MondayChangeSource source,
        CancellationToken ct)
    {
        var same = itemLog.FirstOrDefault(c =>
            c.ToStatus == to && (c.ChangedAt - at).Duration() <= MondayStatusChange.SameChangeWindow);
        if (same is not null)
        {
            if (source == MondayChangeSource.ActivityLog && same.Source == MondayChangeSource.Webhook)
            {
                same.ChangedAt = at;
                same.ChangedBy = by;
                same.FromStatus = from;
                same.Source = source;
            }

            return 0;
        }

        if (source == MondayChangeSource.FirstSeen && itemLog.Count > 0)
        {
            return 0;
        }

        var change = new MondayStatusChange
        {
            MondayItemId = item.Id, ItemId = item.ItemId, Kind = item.Kind, FromStatus = from, ToStatus = to,
            ChangedAt = at, ChangedBy = by, Source = source
        };
        await tenantUow.Repository<MondayStatusChange>().AddAsync(change, ct);
        itemLog.Add(change);
        allLog.Add(change);
        return 1;
    }

    private async Task<SyncContext> LoadContextAsync(MondayBoardKind kind, IReadOnlyList<MondayItemSnapshot> snapshots,
        CancellationToken ct)
    {
        var context = new SyncContext();
        if (kind == MondayBoardKind.Account)
        {
            var customers = await tenantUow.Repository<Customer>().Query()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync(ct);
            foreach (var c in customers)
            {
                context.Customers.TryAdd(CompanyName.Key(c.Name), (c.Id, c.Name));
            }
        }

        if (kind == MondayBoardKind.Booking)
        {
            var tariffIds = snapshots.Select(s => s.FirstLink(MondayBoardSchema.Booking.TariffColumn!))
                .OfType<long>().Distinct().ToList();
            context.TariffRates = await tenantUow.Repository<MondayItem>().Query()
                .Where(i => tariffIds.Contains(i.ItemId))
                .ToDictionaryAsync(i => i.ItemId, i => i.Amount, ct);
        }

        return context;
    }

    private async Task DeriveAsync(MondayBoardSchema schema, MondayItem item, MondayItemSnapshot snapshot,
        SyncContext context, CancellationToken ct)
    {
        var problems = new List<string>();
        if (item.Status is not null && !schema.Statuses.Contains(item.Status))
        {
            problems.Add($"Unknown status '{item.Status}'");
        }

        switch (schema.Kind)
        {
            case MondayBoardKind.Account:
                item.CustomerId = context.Customers.TryGetValue(CompanyName.Key(item.Name), out var customer)
                    ? customer.Id
                    : null;
                break;
            case MondayBoardKind.Quotation:
            case MondayBoardKind.Inquiry:
            case MondayBoardKind.Tariff:
                if (item.AccountItemId is null)
                {
                    problems.Add("No account linked");
                }

                if (schema.Kind == MondayBoardKind.Tariff && item.Amount is null)
                {
                    problems.Add("No rate");
                }

                break;
            case MondayBoardKind.Booking:
                if (item.AccountItemId is null)
                {
                    problems.Add("No account linked");
                }

                if (item.QuotationItemId is null)
                {
                    problems.Add("No quotation linked");
                }

                item.Amount = item.TariffItemId is { } tariff && context.TariffRates.GetValueOrDefault(tariff) is { } rate
                    ? rate
                    : null;
                if (item.Amount is null)
                {
                    problems.Add(item.TariffItemId is null ? "No tariff line linked, so no price" : "Tariff line has no rate");
                }

                break;
        }

        item.SyncProblem = problems.Count > 0 ? Truncate(string.Join("; ", problems), 500) : null;

        if (schema.ReferenceSeries is not null && item.ReferenceNumber is null && !item.IsRemoved)
        {
            // A number already on the row (e.g. issued before this database was reset) is kept, never re-issued.
            item.ReferenceNumber = snapshot.Text(MondayBoardSchema.RefColumn)
                                   ?? await references.NextAsync(schema.ReferenceSeries, ct);
        }
    }

    /// <summary>Writes TrackWise's own columns back to the row, only where they differ from what Monday shows.</summary>
    private async Task<int> WriteBackAsync(MondayBoardSchema schema, MondayItem item, MondayItemSnapshot snapshot,
        SyncContext context, CancellationToken ct)
    {
        if (item.IsRemoved)
        {
            return 0;
        }

        string? reference = item.ReferenceNumber;
        string? note = item.SyncProblem;
        if (schema.Kind == MondayBoardKind.Account)
        {
            var match = item.CustomerId is { } id ? context.Customers.Values.FirstOrDefault(c => c.Id == id) : default;
            reference = match.Id == Guid.Empty ? null : match.Name;
            note ??= match.Id == Guid.Empty ? "Not a TrackWise customer yet" : null;
        }

        var wanted = new Dictionary<string, string?>
        {
            [MondayBoardSchema.RefColumn] = reference,
            [MondayBoardSchema.SyncColumn] = item.SyncProblem is null ? MondayBoardSchema.Synced : MondayBoardSchema.Error,
            [MondayBoardSchema.NoteColumn] = note
        };
        if (schema.Kind == MondayBoardKind.Booking)
        {
            wanted[MondayBoardSchema.BookingPriceColumn] = item.Amount?.ToString("0.##", CultureInfo.InvariantCulture);
        }

        var changes = new Dictionary<string, object>();
        foreach (var (column, value) in wanted)
        {
            if ((snapshot.Text(column) ?? "") == (value ?? ""))
            {
                continue;
            }

            changes[column] = column == MondayBoardSchema.SyncColumn
                ? new MondayStatusLabel(value!)
                : value ?? "";
        }

        if (changes.Count == 0)
        {
            return 0;
        }

        try
        {
            await monday.ChangeColumnValuesAsync(item.BoardId, item.ItemId, changes, ct);
            return 1;
        }
        catch (MondayApiException ex)
        {
            // The copy is saved already; the next sync tries the write-back again.
            logger.LogWarning("Write-back to Monday item {ItemId} failed: {Message}", item.ItemId, ex.Message);
            return 0;
        }
    }

    private static long? Link(MondayItemSnapshot s, string? column) => column is null ? null : s.FirstLink(column);

    private static string? Clip(MondayItemSnapshot s, string? column, int max) =>
        column is not null && s.Text(column) is { } t ? Truncate(t, max) : null;

    private static decimal? Number(MondayItemSnapshot s, string? column) =>
        column is not null && decimal.TryParse(s.Text(column), NumberStyles.Number, CultureInfo.InvariantCulture,
            out var n)
            ? n
            : null;

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    private sealed class Totals
    {
        public int RowsRead;
        public int StatusChanges;
        public int WriteBacks;
        public List<string> Errors { get; } = [];
    }

    private sealed class SyncContext
    {
        public Dictionary<string, (Guid Id, string Name)> Customers { get; } = [];
        public Dictionary<long, decimal?> TariffRates { get; set; } = [];
    }
}
