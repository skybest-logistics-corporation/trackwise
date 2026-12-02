using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Modules.Integrations.Monday;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

internal sealed class CclPipelineReportHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<CclPipelineReportQuery, Result<CclPipelineReportDto>>
{
    private static readonly string[] Sent = ["Sent", "Negotiating", "Accepted", "Declined", "Expired"];

    public async Task<Result<CclPipelineReportDto>> Handle(CclPipelineReportQuery req, CancellationToken ct)
    {
        var from = req.StartDate is { } s ? DateOnly.FromDateTime(s) : DateOnly.MinValue;
        var to = req.EndDate is { } e ? DateOnly.FromDateTime(e) : DateOnly.MaxValue;

        var all = await tenantUow.Repository<MondayItem>().Query().AsNoTracking()
            .Where(i => !i.IsRemoved)
            .ToListAsync(ct);
        var accounts = all.Where(i => i.Kind == MondayBoardKind.Account).ToDictionary(i => i.ItemId, i => i.Name);
        var rows = all
            .Where(i => i.Kind != MondayBoardKind.Account)
            .Where(i => (i.Date ?? DateOnly.FromDateTime(i.MondayCreatedAt)) is var d && d >= from && d <= to)
            .ToList();

        var rowKeys = rows.Select(i => i.Id).ToList();
        var changes = await tenantUow.Repository<MondayStatusChange>().Query().AsNoTracking()
            .Where(c => rowKeys.Contains(c.MondayItemId))
            .ToListAsync(ct);

        var inquiries = rows.Where(i => i.Kind == MondayBoardKind.Inquiry).ToList();
        var quotations = rows.Where(i => i.Kind == MondayBoardKind.Quotation).ToList();
        var bookings = rows.Where(i => i.Kind == MondayBoardKind.Booking).ToList();
        var quotedInquiryIds = all.Where(i => i.Kind == MondayBoardKind.Quotation && i.InquiryItemId is not null)
            .Select(i => i.InquiryItemId!.Value).ToHashSet();

        var dto = new CclPipelineReportDto
        {
            Inquiries = inquiries.Count,
            InquiriesQuoted = inquiries.Count(i =>
                quotedInquiryIds.Contains(i.ItemId) || i.Status is "Quoted" or "Won"),
            InquiriesWon = inquiries.Count(i => i.Status == "Won"),
            InquiriesLost = inquiries.Count(i => i.Status == "Lost"),
            Quotations = quotations.Count,
            QuotationsSent = quotations.Count(i => i.Status is not null && Sent.Contains(i.Status)),
            QuotationsAccepted = quotations.Count(i => i.Status == "Accepted"),
            QuotationsDeclined = quotations.Count(i => i.Status == "Declined"),
            Bookings = bookings.Count,
            BookingsDelivered = bookings.Count(i => i.Status == "Delivered"),
            BookingsCancelled = bookings.Count(i => i.Status is "Cancelled" or "Lost"),
            BookingsWithoutQuotation = bookings.Count(i => i.QuotationItemId is null),
            AverageProposalRounds = quotations.Count > 0 ? Math.Round(quotations.Average(q => q.SubitemCount), 1) : 0,
            DeliveredRevenue = bookings.Where(i => i.Status == "Delivered").Sum(i => i.Amount ?? 0)
        };
        dto.InquiryToQuotePercent = Percent(dto.InquiriesQuoted, dto.Inquiries);
        dto.QuoteAcceptPercent = Percent(dto.QuotationsAccepted, dto.QuotationsSent);
        dto.InquiryWinPercent = Percent(dto.InquiriesWon, dto.InquiriesWon + dto.InquiriesLost);
        dto.BookingCompletionPercent = Percent(dto.BookingsDelivered, dto.BookingsDelivered + dto.BookingsCancelled);

        dto.StatusCounts = rows
            .GroupBy(i => (i.Kind, Status: i.Status ?? "(blank)"))
            .Select(g => new CclStatusCountDto(Board(g.Key.Kind), g.Key.Status, g.Count()))
            .OrderBy(x => x.Board).ThenByDescending(x => x.Count)
            .ToList();

        dto.StageTimes = StageTimes(changes);

        dto.Reasons = rows.Where(i => i.Reason is not null)
            .GroupBy(i => (i.Kind, i.Reason!))
            .Select(g => new CclReasonCountDto(Board(g.Key.Kind), g.Key.Item2, g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();

        dto.Clients = rows
            .GroupBy(i => i.AccountItemId is { } a && accounts.TryGetValue(a, out var n) ? n : "(no account)")
            .Select(g => new CclClientRowDto(
                g.Key,
                g.Count(i => i.Kind == MondayBoardKind.Inquiry),
                g.Count(i => i.Kind == MondayBoardKind.Quotation),
                g.Count(i => i.Kind == MondayBoardKind.Booking),
                g.Count(i => i.Kind == MondayBoardKind.Booking && i.Status == "Delivered"),
                g.Where(i => i.Kind == MondayBoardKind.Booking && i.Status == "Delivered").Sum(i => i.Amount ?? 0)))
            .OrderByDescending(c => c.Bookings).ThenByDescending(c => c.Inquiries)
            .ToList();

        var now = DateTime.UtcNow;
        dto.Stuck = rows
            .Where(i => i.Status is not null && MondayBoardSchema.For(i.Kind).OpenStatuses.Contains(i.Status))
            .Where(i => i.StatusSince is { } since && (now - since).TotalDays >= req.StuckDays)
            .OrderBy(i => i.StatusSince)
            .Select(i => Item(i, now, null))
            .ToList();

        dto.Problems = all.Where(i => i.SyncProblem is not null)
            .OrderBy(i => i.Kind)
            .Select(i => Item(i, now, i.SyncProblem))
            .ToList();

        var counts = all.GroupBy(i => i.BoardId).ToDictionary(g => g.Key, g => g.Count());
        dto.Boards = (await tenantUow.Repository<MondayBoardSync>().Query().AsNoTracking().ToListAsync(ct))
            .OrderBy(b => b.Kind)
            .Select(b => new CclBoardSyncDto(Board(b.Kind), b.BoardId, counts.GetValueOrDefault(b.BoardId),
                b.LastSyncedAt, b.LastError))
            .ToList();

        return Result<CclPipelineReportDto>.Ok(dto);
    }

    /// <summary>
    /// Time in a status = from the change into it to the next change. The last entry is still open
    /// and is left out, so a fresh status doesn't drag the average down.
    /// </summary>
    private static List<CclStageTimeDto> StageTimes(List<MondayStatusChange> changes)
    {
        var spans = new List<(MondayBoardKind Kind, string Status, double Hours)>();
        foreach (var item in changes.GroupBy(c => c.MondayItemId))
        {
            var ordered = item.OrderBy(c => c.ChangedAt).ToList();
            for (var n = 0; n < ordered.Count - 1; n++)
            {
                if (ordered[n].ToStatus is { } status)
                {
                    spans.Add((ordered[n].Kind, status, (ordered[n + 1].ChangedAt - ordered[n].ChangedAt).TotalHours));
                }
            }
        }

        return spans
            .GroupBy(s => (s.Kind, s.Status))
            .Select(g =>
            {
                var hours = g.Select(s => s.Hours).Order().ToList();
                var median = hours.Count % 2 == 1
                    ? hours[hours.Count / 2]
                    : (hours[hours.Count / 2 - 1] + hours[hours.Count / 2]) / 2;
                return new CclStageTimeDto(Board(g.Key.Kind), g.Key.Status, hours.Count,
                    Math.Round(hours.Average(), 1), Math.Round(median, 1));
            })
            .OrderBy(x => x.Board)
            .ToList();
    }

    private static CclItemDto Item(MondayItem i, DateTime now, string? note) =>
        new(Board(i.Kind), i.Name, i.ReferenceNumber, i.Status, i.StatusSince,
            i.StatusSince is { } since ? Math.Round((now - since).TotalDays, 1) : 0, note);

    private static string Board(MondayBoardKind kind) => kind switch
    {
        MondayBoardKind.Account => "Accounts",
        MondayBoardKind.Inquiry => "Inquiries",
        MondayBoardKind.Quotation => "Quotations",
        MondayBoardKind.Tariff => "Tariffs",
        _ => "Bookings"
    };

    private static double Percent(int part, int whole) => whole == 0 ? 0 : Math.Round(100.0 * part / whole, 1);
}
