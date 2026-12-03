using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>Turns the CCL MARKETING boards, as read from Monday, into the CCL Sales report.</summary>
internal sealed class CclSalesReportBuilder
{
    /// <summary>The Philippines has no daylight saving, so "this month" is UTC+8 all year.</summary>
    private static readonly TimeSpan Manila = TimeSpan.FromHours(8);

    private readonly CclSalesBoards cfg;
    private readonly CclSalesColumns col;
    private readonly IReadOnlyDictionary<string, string> aliases;
    private readonly DateTime now;
    private readonly DateOnly today;
    private readonly List<string> problems = [];

    public CclSalesReportBuilder(CclSalesBoards cfg, DateTime now)
    {
        this.cfg = cfg;
        col = cfg.Columns;
        aliases = new Dictionary<string, string>(cfg.Owners, StringComparer.OrdinalIgnoreCase);
        this.now = now;
        today = DateOnly.FromDateTime(now + Manila);
    }

    /// <param name="reads">Each configured board id with what was read, or the error that stopped the read.</param>
    public CclSalesReportDto Build(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads, DateTime readAt)
    {
        var deals = Rows(reads, cfg.Deals, "Deals", col.DealStatus, col.DealOwner, col.DealDate);
        var quotes = Rows(reads, cfg.RateOffers, "Rate offers", col.QuoteClient, col.QuoteStatus, col.QuoteSentDate);
        var clients = Rows(reads, cfg.Clients, "Clients", col.ClientStatus, col.ClientOwner);
        var leads = Rows(reads, cfg.BoothLeads, "Booth leads", col.LeadStatus, col.LeadCompany);

        var matcher = new CclClientMatcher(clients.Select(c => (c.Id, c.Name)));
        var clientOwners = clients.ToDictionary(c => c.Id, c => CclSalesNames.Owners(c.Text(col.ClientOwner), aliases));

        var dealRows = deals.Select(d => Deal(d, matcher)).ToList();
        var quoteRows = quotes.Select(q => Quote(q, matcher, clientOwners)).ToList();
        var dealDtos = dealRows.Select(d => d.Dto).ToList();
        var quoteDtos = quoteRows.Select(q => q.Dto).ToList();

        return new CclSalesReportDto
        {
            ReadAt = readAt,
            StaleDays = cfg.StaleDays,
            OpenDeals = dealDtos.Count(d => d.IsOpen),
            StaleDeals = dealDtos.Count(d => d.IsStale),
            WonThisMonth = dealRows.Count(d => d.WonOn is { } w && w.Year == today.Year && w.Month == today.Month),
            OpenQuotes = quoteDtos.Count(q => q.IsOpen),
            OpenBoothLeads = leads.Count(l => !IsDone(l.Text(col.LeadStatus))),
            Stages = CclDealStages.AllNames()
                .Select(s => new CclSalesCountDto(s, dealDtos.Count(d => d.Stage == s), dealDtos.Count(d => d.Stage == s && d.IsOpen)))
                .ToList(),
            Sources = dealDtos.GroupBy(d => d.Source ?? "(no group)")
                .Select(g => new CclSalesCountDto(g.Key, g.Count(), g.Count(d => d.IsOpen)))
                .OrderByDescending(s => s.Count)
                .ToList(),
            Owners = Owners(dealRows, quoteRows),
            Deals = dealDtos
                .OrderByDescending(d => d.IsStale).ThenByDescending(d => d.IsOpen)
                .ThenByDescending(d => d.DaysSinceUpdate ?? int.MaxValue)
                .ToList(),
            Quotes = quoteDtos
                .OrderByDescending(q => q.IsOpen).ThenByDescending(q => q.DaysWaiting ?? 0)
                .ToList(),
            ClientStatuses = clients.GroupBy(c => c.Text(col.ClientStatus) ?? "(blank)")
                .Select(g => new CclSalesCountDto(g.Key, g.Count(), 0))
                .OrderByDescending(s => s.Count)
                .ToList(),
            Clients = clients.Select(c => Client(c, dealRows, quoteRows, clientOwners[c.Id])).ToList(),
            BoothLeads = leads.Select(l => new CclSalesLeadDto(l.Id, l.Name, l.Text(col.LeadCompany),
                    l.Text(col.LeadServices), l.Text(col.LeadStatus), Date(l.Text(col.LeadDate)), Url(cfg.BoothLeads, l.Id)))
                .ToList(),
            Boards = Boards(reads),
            Problems = problems
        };
    }

    private DealRow Deal(MondayRow d, CclClientMatcher matcher)
    {
        var progress = CclDealStages.Read(d.Subitems);
        var parentDone = IsDone(d.Text(col.DealStatus));
        var lastUpdate = LastUpdate(d);
        var days = DaysSince(lastUpdate);
        var isOpen = !progress.Won && !parentDone;
        var owners = CclSalesNames.Owners(d.Text(col.DealOwner), aliases);
        var client = matcher.Match(d.Name);
        DateOnly? wonOn = progress.Won ? progress.Date ?? (lastUpdate is { } u ? DateOnly.FromDateTime(u + Manila) : null) : null;

        return new DealRow(owners, client?.ItemId, wonOn, new CclSalesDealDto(
            d.Id, d.Name, client?.Name, d.GroupTitle, CclSalesNames.Join(owners), progress.Stage, progress.Status,
            progress.Date, isOpen, isOpen && days >= cfg.StaleDays, progress.OnHold, lastUpdate, days,
            d.Text(col.DealService), progress.Remark, Url(cfg.Deals, d.Id)));
    }

    private QuoteRow Quote(MondayRow q, CclClientMatcher matcher, IReadOnlyDictionary<long, IReadOnlyList<string>> clientOwners)
    {
        var clientText = q.Text(col.QuoteClient);
        var client = matcher.Match(clientText);
        var owners = client is { } c ? clientOwners[c.ItemId] : [];
        var inquiry = Date(q.Text(col.QuoteInquiryDate));
        var sent = Date(q.Text(col.QuoteSentDate));
        var isOpen = !IsDone(q.Text(col.QuoteStatus));
        int? waiting = isOpen && (sent ?? inquiry) is { } from ? today.DayNumber - from.DayNumber : null;
        var round = Filled(q.Text(col.QuoteThirdProposal)) ? 3 : Filled(q.Text(col.QuoteSecondProposal)) ? 2 : 1;

        return new QuoteRow(owners, client?.ItemId, new CclSalesQuoteDto(
            q.Id, q.Name, client?.Name ?? clientText, q.Text(col.QuoteService), inquiry, sent, q.Text(col.QuoteStatus),
            round, q.Text(col.QuoteRemarks), isOpen, isOpen && DaysSince(LastUpdate(q)) >= cfg.StaleDays, waiting,
            CclSalesNames.Join(owners), Url(cfg.RateOffers, q.Id)));
    }

    private CclSalesClientDto Client(MondayRow c, List<DealRow> deals, List<QuoteRow> quotes, IReadOnlyList<string> owners) =>
        new(c.Id, c.Name, c.Text(col.ClientStatus), CclSalesNames.Join(owners), c.Text(col.ClientService),
            c.Text(col.ClientFrequency), Ticked(c.Text(col.ClientContract)), Ticked(c.Text(col.ClientRatesUpdated)),
            deals.Count(d => d.ClientId == c.Id && d.Dto.IsOpen), quotes.Count(q => q.ClientId == c.Id),
            LastUpdate(c), Url(cfg.Clients, c.Id));

    private static List<CclSalesOwnerDto> Owners(List<DealRow> deals, List<QuoteRow> quotes)
    {
        var names = deals.SelectMany(d => Named(d.Owners)).Concat(quotes.SelectMany(q => Named(q.Owners)))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return names
            .Select(n => new CclSalesOwnerDto(n,
                deals.Count(d => Has(d.Owners, n) && d.Dto.IsOpen),
                deals.Count(d => Has(d.Owners, n) && d.Dto.IsStale),
                deals.Count(d => Has(d.Owners, n) && d.WonOn is not null),
                quotes.Count(q => Has(q.Owners, n) && q.Dto.IsOpen)))
            .OrderByDescending(o => o.StaleDeals).ThenByDescending(o => o.OpenDeals)
            .ToList();

        static IReadOnlyList<string> Named(IReadOnlyList<string> owners) =>
            owners.Count == 0 ? [CclSalesNames.Unassigned] : owners;

        static bool Has(IReadOnlyList<string> owners, string name) =>
            Named(owners).Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The rows of one board; a board that isn't set up or couldn't be read gives none. A column the
    /// report needs that the board doesn't have is listed as a problem.
    /// </summary>
    private IReadOnlyList<MondayRow> Rows(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads,
        long boardId, string label, params string[] needed)
    {
        if (boardId == 0 || !reads.TryGetValue(boardId, out var read) || read.Board is null)
        {
            return [];
        }

        if (read.Board.Rows.Count > 0)
        {
            var present = read.Board.Rows.SelectMany(r => r.Columns.Keys).ToHashSet();
            foreach (var missing in needed.Where(c => !present.Contains(c)))
            {
                problems.Add($"{label} board: column '{missing}' not found - check MondaySync Sales:Columns.");
            }
        }

        return read.Board.Rows;
    }

    private List<CclSalesBoardDto> Boards(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads) =>
        new (string Label, long Id)[]
            {
                ("Deals", cfg.Deals), ("Rate offers", cfg.RateOffers), ("Clients", cfg.Clients), ("Booth leads", cfg.BoothLeads)
            }
            .Where(b => b.Id != 0)
            .Select(b => reads.TryGetValue(b.Id, out var r)
                ? new CclSalesBoardDto(b.Label, b.Id, r.Board?.Name, r.Board?.Rows.Count ?? 0, r.Board?.UpdatedAt, r.Error)
                : new CclSalesBoardDto(b.Label, b.Id, null, 0, null, "Not read"))
            .ToList();

    /// <summary>The latest of the row's own change, its subitems' changes, and any date typed on a subitem up to today.</summary>
    private DateTime? LastUpdate(MondayRow row)
    {
        var times = new List<DateTime?> { row.UpdatedAt };
        foreach (var s in row.Subitems)
        {
            times.Add(s.UpdatedAt);
            if (CclDealStages.LatestDate(s, today) is { } d)
            {
                times.Add(d.ToDateTime(TimeOnly.MinValue) - Manila);
            }
        }

        return times.Where(t => t is not null && t <= now).Max();
    }

    private int? DaysSince(DateTime? at) => at is { } t ? (int)Math.Floor((now - t).TotalDays) : null;

    private string? Url(long boardId, long itemId) =>
        string.IsNullOrWhiteSpace(cfg.AccountUrl) ? null : $"{cfg.AccountUrl.TrimEnd('/')}/boards/{boardId}/pulses/{itemId}";

    private static DateOnly? Date(string? text) =>
        text is { Length: >= 10 } && DateOnly.TryParse(text[..10], System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? d
            : null;

    private static bool IsDone(string? status) => string.Equals(status, "Done", StringComparison.OrdinalIgnoreCase);

    private static bool Ticked(string? text) => text?.Contains('✅') == true;

    /// <summary>A proposal-round note counts unless it is blank or "None".</summary>
    private static bool Filled(string? text) =>
        !string.IsNullOrWhiteSpace(text) && !string.Equals(text.Trim(), "None", StringComparison.OrdinalIgnoreCase);

    private sealed record DealRow(IReadOnlyList<string> Owners, long? ClientId, DateOnly? WonOn, CclSalesDealDto Dto);

    private sealed record QuoteRow(IReadOnlyList<string> Owners, long? ClientId, CclSalesQuoteDto Dto);
}
