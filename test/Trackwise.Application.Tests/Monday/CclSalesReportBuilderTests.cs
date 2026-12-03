using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Platform.Reports.Queries;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class CclSalesReportBuilderTests
{
    // 2026-12-03 10:00 in Manila.
    private static readonly DateTime Now = new(2026, 12, 3, 2, 0, 0, DateTimeKind.Utc);

    private const long DealsBoard = 10, QuotesBoard = 20, ClientsBoard = 30, LeadsBoard = 40;

    private readonly CclSalesBoards cfg = new()
    {
        Deals = DealsBoard,
        RateOffers = QuotesBoard,
        Clients = ClientsBoard,
        BoothLeads = LeadsBoard,
        StaleDays = 14,
        AccountUrl = "https://example.monday.com/",
        Owners = new Dictionary<string, string> { ["ANA"] = "Ana Cruz", ["BEN"] = "Ben Reyes" }
    };

    private readonly List<MondayRow> deals = [];
    private readonly List<MondayRow> quotes = [];
    private readonly List<MondayRow> clients = [];
    private readonly List<MondayRow> leads = [];

    #region Deal stages

    [Fact]
    public void Build_StageSubitems_DealIsAtFurthestFilledStage()
    {
        AddDeal(1, "ACME", Stages(("Telemarketing", "Done", "2026-11-01"), ("Costing", "Done", null),
            ("Quotation", "Working on it", "2026-11-28"), ("Negotation", null, null)));

        var deal = Build().Deals.Single();

        Assert.Equal("Quotation", deal.Stage);
        Assert.Equal("Working on it", deal.StageStatus);
        Assert.Equal(new DateOnly(2026, 11, 28), deal.StageDate);
        Assert.True(deal.IsOpen);
    }

    [Fact]
    public void Build_NoStageFilledIn_DealIsNotStarted()
    {
        AddDeal(1, "ACME", Stages(("Telemarketing", null, null), ("Costing", null, null)));

        Assert.Equal(CclDealStages.NotStarted, Build().Deals.Single().Stage);
    }

    [Theory]
    [InlineData("Closed Deal", "Done", true)]
    [InlineData("Closed Deal", "Working on it", false)]
    [InlineData("Booking", "On going", true)]
    [InlineData("Booking (copy)", "HOLD BOOKING", true)]
    public void Build_LastStage_DecidesWon(string stage, string status, bool won)
    {
        AddDeal(1, "ACME", Stages((stage, status, "2026-12-01")));

        var report = Build();

        Assert.Equal(!won, report.Deals.Single().IsOpen);
        Assert.Equal(won ? 1 : 0, report.WonThisMonth);
    }

    [Fact]
    public void Build_ParentStatusDone_DealIsClosedEvenIfNotWon()
    {
        AddDeal(1, "ACME", Stages(("Costing", "Done", null)), status: "Done");

        Assert.False(Build().Deals.Single().IsOpen);
    }

    #endregion

    #region Staleness

    [Fact]
    public void Build_NoChangeForThreeWeeks_OpenDealIsStale()
    {
        AddDeal(1, "OLD", Stages(("Telemarketing", "On going", "2026-11-01")), updatedAt: Now.AddDays(-21));
        AddDeal(2, "NEW", Stages(("Telemarketing", "On going", null)), updatedAt: Now.AddDays(-3));

        var report = Build();

        Assert.Equal(1, report.StaleDeals);
        Assert.True(report.Deals.Single(d => d.Name == "OLD").IsStale);
        Assert.Equal(21, report.Deals.Single(d => d.Name == "OLD").DaysSinceUpdate);
        Assert.Equal("OLD", report.Deals[0].Name);
    }

    [Fact]
    public void Build_RecentFollowUpDateOnSubitem_CountsAsUpdate()
    {
        AddDeal(1, "ACME", Stages(("Telemarketing", "On going", "2026-12-01")), updatedAt: Now.AddDays(-40));

        Assert.False(Build().Deals.Single().IsStale);
    }

    [Fact]
    public void Build_FollowUpDateInTheFuture_IsNotAnUpdate()
    {
        AddDeal(1, "ACME", Stages(("Telemarketing", "On going", "2027-01-15")), updatedAt: Now.AddDays(-40));

        Assert.True(Build().Deals.Single().IsStale);
    }

    #endregion

    #region Owners and clients

    [Fact]
    public void Build_ShortAndFullNames_CountAsOneSalesperson()
    {
        AddClient(100, "ACME TRADING CORPORATION", owner: "ANA, BEN");
        AddDeal(1, "ACME TRADING CORP.", Stages(("Telemarketing", "On going", null)), owner: "Ana Cruz");
        AddDeal(2, "BETA FOODS", Stages(("Telemarketing", "On going", null)));
        AddQuote(200, "SLC - RFVQ - 0001 - 26 - M", "2026 - ACME", "Working on it", sent: "2026-11-23");

        var report = Build();

        var ana = report.Owners.Single(o => o.Owner == "Ana Cruz");
        Assert.Equal((1, 1), (ana.OpenDeals, ana.OpenQuotes));
        Assert.Equal(1, report.Owners.Single(o => o.Owner == "Ben Reyes").OpenQuotes);
        Assert.Equal(1, report.Owners.Single(o => o.Owner == CclSalesNames.Unassigned).OpenDeals);
        Assert.Equal("ACME TRADING CORPORATION", report.Deals.Single(d => d.ItemId == 1).Client);
        var client = report.Clients.Single();
        Assert.Equal((1, 1), (client.OpenDeals, client.Quotes));
    }

    [Fact]
    public void Match_TwoClientsFitEqually_MatchesNeither()
    {
        var sut = new CclClientMatcher([(1, "GLOBAL FOODS"), (2, "GLOBAL MEATS")]);

        Assert.Null(sut.Match("GLOBAL"));
        Assert.Equal(1, sut.Match("Global Foods Inc.")?.ItemId);
        Assert.Equal(2, sut.Match("NEW RATES GLOBAL MEATS, BATANGAS")?.ItemId);
    }

    #endregion

    #region Quotes, leads and boards

    [Fact]
    public void Build_OpenQuote_CountsDaysWaitingAndRound()
    {
        AddQuote(200, "SLC - RFVQ - 0001 - 26 - M", "ACME", "Working on it", sent: "2026-11-23", second: "negotiate");
        AddQuote(201, "SLC - RFVQ - 0002 - 26 - M", "ACME", "Done", sent: "2026-11-01", second: "None");

        var report = Build();

        Assert.Equal(1, report.OpenQuotes);
        var open = report.Quotes[0];
        Assert.Equal((10, 2), (open.DaysWaiting, open.Round));
        Assert.Equal(1, report.Quotes[1].Round);
        Assert.Null(report.Quotes[1].DaysWaiting);
        Assert.Equal("https://example.monday.com/boards/20/pulses/200", open.Url);
    }

    [Fact]
    public void Build_BoothLeads_CountsTheOnesNotDone()
    {
        leads.Add(Row(300, "Lead A", new() { ["status"] = Col("status", "Working on it") }));
        leads.Add(Row(301, "Lead B", new() { ["status"] = Col("status", "Done") }));

        Assert.Equal(1, Build().OpenBoothLeads);
    }

    [Fact]
    public void Build_ColumnMissingOrBoardUnreadable_IsReported()
    {
        deals.Add(Row(1, "ACME", new() { ["person"] = Col("people", "Ana Cruz") }));
        var reads = Reads();
        reads[QuotesBoard] = (null, "Monday refused the request");

        var report = new CclSalesReportBuilder(cfg, Now).Build(reads, Now);

        Assert.Contains(report.Problems, p => p.Contains(cfg.Columns.DealStatus));
        Assert.Equal("Monday refused the request", report.Boards.Single(b => b.BoardId == QuotesBoard).Error);
        Assert.Empty(report.Quotes);
    }

    #endregion

    private Trackwise.Shared.Models.CclSalesReportDto Build() => new CclSalesReportBuilder(cfg, Now).Build(Reads(), Now);

    private Dictionary<long, (MondayBoardRead? Board, string? Error)> Reads() => new()
    {
        [DealsBoard] = (new MondayBoardRead(DealsBoard, "Deals", Now, deals), null),
        [QuotesBoard] = (new MondayBoardRead(QuotesBoard, "Quotes", Now, quotes), null),
        [ClientsBoard] = (new MondayBoardRead(ClientsBoard, "Clients", Now, clients), null),
        [LeadsBoard] = (new MondayBoardRead(LeadsBoard, "Leads", Now, leads), null)
    };

    private void AddDeal(long id, string name, List<MondaySubitem> subitems, string? status = "Working on it",
        string? owner = null, DateTime? updatedAt = null)
    {
        var c = cfg.Columns;
        deals.Add(Row(id, name, new()
        {
            [c.DealStatus] = Col("status", status),
            [c.DealOwner] = Col("people", owner),
            [c.DealDate] = Col("date", null),
            [c.DealService] = Col("dropdown", "REEFER DELIVERY")
        }, subitems, updatedAt ?? Now.AddDays(-1), group: "COLD CHAIN LOGISTICS"));
    }

    private void AddClient(long id, string name, string owner)
    {
        var c = cfg.Columns;
        clients.Add(Row(id, name, new()
        {
            [c.ClientStatus] = Col("status", "ACTIVE"),
            [c.ClientOwner] = Col("dropdown", owner),
            [c.ClientContract] = Col("text", "✅")
        }));
    }

    private void AddQuote(long id, string reference, string client, string status, string sent, string? second = null)
    {
        var c = cfg.Columns;
        quotes.Add(Row(id, reference, new()
        {
            [c.QuoteClient] = Col("dropdown", client),
            [c.QuoteStatus] = Col("status", status),
            [c.QuoteSentDate] = Col("date", sent),
            [c.QuoteSecondProposal] = Col("text", second)
        }));
    }

    private static List<MondaySubitem> Stages(params (string Name, string? Status, string? Date)[] stages) =>
        stages.Select((s, i) => new MondaySubitem(1000 + i, s.Name, null, new Dictionary<string, MondayColumnValue>
        {
            ["status"] = Col("status", s.Status),
            ["date0"] = Col("date", s.Date),
            ["text_remarks"] = Col("text", s.Status is null ? null : $"{s.Name} note")
        })).ToList();

    private static MondayRow Row(long id, string name, Dictionary<string, MondayColumnValue> columns,
        List<MondaySubitem>? subitems = null, DateTime? updatedAt = null, string? group = null) =>
        new(id, name, group, Now.AddDays(-60), updatedAt ?? Now.AddDays(-1), columns, subitems ?? []);

    private static MondayColumnValue Col(string type, string? text) => new(type, text, []);
}
