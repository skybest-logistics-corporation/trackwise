using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Platform.Reports.Queries;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class CclOperationsReportBuilderTests
{
    private static readonly DateTime ReadAt = new(2026, 12, 3, 2, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly From = new(2026, 11, 1), To = new(2026, 12, 3);
    private const long Bookings = 1, Dispatch = 2, Trips = 3, Clients = 4, People = 5;

    private readonly CclOperationsBoards cfg = new()
    {
        Bookings = Bookings,
        Dispatch = Dispatch,
        Deliveries = Trips,
        Clients = Clients,
        People = People,
        AccountUrl = "https://example.monday.com",
        ClientAliases = new Dictionary<string, string> { ["ACME FOODS"] = "ACME" }
    };

    private readonly List<MondayRow> bookings = [], dispatch = [], trips = [], clients = [], people = [];
    private CclOperationsColumns C => cfg.Columns;

    #region Clients, cut-off and temperature

    [Fact]
    public void Build_TripFollowsDispatchToBooking_ClientNameUsesAlias()
    {
        Booking(10, "Acme Foods");
        Unit(20, "NGL7043 (2T)", "DECEMBER 2 -WEDNESDAY", booking: 10);
        Trip(30, "NGL7043 (2T)", "DECEMBER 2 2026 -WEDNESDAY", dispatch: 20);

        var report = Build();

        Assert.Equal("ACME", report.Clients.Single().Client);
        Assert.Equal(new DateOnly(2026, 12, 2), report.Days.Single().Date);
    }

    [Fact]
    public void Build_ArrivalAfterCutoff_IsLateAndListed()
    {
        Booking(10, "ACME");
        Unit(20, "NGL7043 (2T)", "DECEMBER 2 -WEDNESDAY", booking: 10);
        Trip(30, "NGL7043 (2T)", "DECEMBER 2 2026 -WEDNESDAY", dispatch: 20,
            drops: [Drop("SM NORTH", "10:30 AM", "12:00 PM", "-12"), Drop("SM SOUTH", "01:15 PM", "12:00 PM", "-12")]);

        var report = Build();

        Assert.Equal(50m, report.Summary.OnTimePercent);
        Assert.Equal(1, report.Summary.LateDrops);
        var late = report.Exceptions.Single();
        Assert.Equal(("SM SOUTH", "Late"), (late.Outlet, late.Issue));
        Assert.Equal("https://example.monday.com/boards/3/pulses/30", late.Url);
    }

    [Fact]
    public void Build_TempOutsideClientRange_FromClientMaster()
    {
        ClientMaster(40, "ACME", -25, -5);
        Booking(10, "ACME", client: 40);
        Unit(20, "NGL7043 (2T)", "DECEMBER 2 -WEDNESDAY", booking: 10);
        Trip(30, "NGL7043 (2T)", "DECEMBER 2 2026 -WEDNESDAY", dispatch: 20,
            drops: [Drop("A", "09:00 AM", "12:00 PM", "-11"), Drop("B", "09:30 AM", "12:00 PM", "+2"), Drop("C", "10:00 AM", "12:00 PM", "OFF")]);

        var report = Build();

        Assert.Equal(2, report.Summary.TempChecked);
        Assert.Equal(50m, report.Summary.TempOkPercent);
        var e = report.Exceptions.Single();
        Assert.Equal(("B", "Too warm", "-25 to -5 °C"), (e.Outlet, e.Issue, e.Range));
    }

    [Fact]
    public void Build_NoClientMaster_TemperatureNotJudged()
    {
        Booking(10, "ACME");
        Unit(20, "NGL7043 (2T)", "DECEMBER 2 -WEDNESDAY", booking: 10);
        Trip(30, "NGL7043 (2T)", "DECEMBER 2 2026 -WEDNESDAY", dispatch: 20, drops: [Drop("A", "09:00 AM", "12:00 PM", "+9")]);

        var report = Build();

        Assert.Null(report.Summary.TempOkPercent);
        Assert.Empty(report.Exceptions);
    }

    #endregion

    #region Loading checks, kilos and dates

    [Fact]
    public void Build_LoadingCheck_MissingQtyAndWeightLoss()
    {
        Booking(10, "ACME");
        Unit(20, "NGL7043 (2T)", "DECEMBER 2 -WEDNESDAY", booking: 10);
        Trip(30, "NGL7043 (2T)", "DECEMBER 2 2026 -WEDNESDAY", dispatch: 20, qtyOnDr: "100", loaded: "98", kgLoaded: "1000",
            drops: [Drop("A", "09:00 AM", "12:00 PM", "-12", kg: "600"), Drop("B", "10:00 AM", "12:00 PM", "-12", kg: "385")]);

        var report = Build();

        var check = report.LoadingChecks.Single();
        Assert.Equal((2m, 985m, 15m), (check.Missing!.Value, check.KilosDelivered!.Value, check.WeightLoss!.Value));
        Assert.Equal((1, 15m, 2m), (report.Summary.TripsWithWeightLoss, report.Summary.WeightLossKilos, report.Summary.MissingQty));
        Assert.Equal(985m, report.Summary.Kilos);
    }

    [Fact]
    public void Build_TripOutsidePeriod_Left()
    {
        Unit(20, "NGL7043 (2T)", "OCTOBER 2 -FRIDAY");
        Trip(30, "NGL7043 (2T)", "OCTOBER 2 2026 -FRIDAY", dispatch: 20);
        Trip(31, "NGL7043 (2T)", "NOVEMBER 2 2026 -MONDAY", dispatch: 20);

        Assert.Equal(1, Build().Summary.Trips);
    }

    [Theory]
    [InlineData("DECEMBER 3 -THURSDAY", "2026-12-01", "2026-12-03")]
    [InlineData("DECEMBER 30 -WEDNESDAY", "2026-01-05", "2025-12-30")]
    [InlineData("NOVEMBER 28 2026 -SATURDAY", "2026-01-05", "2026-11-28")]
    [InlineData("DECEMBER 08, 2026 - TUESDAY HOLIDAY", "2026-12-01", "2026-12-08")]
    public void GroupDay_YearMissing_TakesYearNearestTheRow(string title, string rowMade, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), CclOpsValues.GroupDay(title, DateOnly.Parse(rowMade)));

    [Theory]
    [InlineData("09:15 AM", 9, 15)]
    [InlineData("12:05 PM", 12, 5)]
    [InlineData("0915H", 9, 15)]
    [InlineData("21:05", 21, 5)]
    public void Time_ReadsStaffFormats(string text, int h, int m) =>
        Assert.Equal(new TimeOnly(h, m), CclOpsValues.Time(text));

    #endregion

    #region Pay and units

    [Fact]
    public void Build_Pay_BasePlusSizeRateTimesTrips()
    {
        Person(50, "JUAN DELA CRUZ", rate2: 300, rate4: 450, basePay: 695);
        Person(51, "PEDRO SANTOS", rate2: 250, rate4: 350, basePay: 695);
        Unit(20, "IAG3727 (4T)", "DECEMBER 2 -WEDNESDAY", driver: 50, helper: 51, trips: "2");

        var report = Build();

        var driver = report.People.Single(p => p.Role == "Driver");
        Assert.Equal(("JUAN DELA CRUZ", 900m, 1595m), (driver.Name, driver.Allowance!.Value, driver.Pay!.Value));
        Assert.Equal(1395m, report.Summary.HelperPay);
    }

    [Fact]
    public void Build_PersonNotOnMasterList_NoPayFigures()
    {
        Unit(20, "IAG3727 (4T)", "DECEMBER 2 -WEDNESDAY", driverText: "NEW DRIVER", trips: "1");

        var p = Build().People.Single();

        Assert.Equal("NEW DRIVER", p.Name);
        Assert.Null(p.Pay);
    }

    [Fact]
    public void Build_Units_CountsLatestDispatchDayByStatus()
    {
        Unit(20, "A (2T)", "DECEMBER 1 -TUESDAY", status: "Available");
        Unit(21, "A (2T)", "DECEMBER 2 -WEDNESDAY", status: "Available");
        Unit(22, "B (2T)", "DECEMBER 2 -WEDNESDAY", status: "For Repair");
        Unit(23, "C (4T)", "DECEMBER 2 -WEDNESDAY", status: "Available");

        var report = Build();

        Assert.Equal(new DateOnly(2026, 12, 2), report.UnitsDay);
        Assert.Equal([("Available", 2), ("For Repair", 1)], report.Units.Select(u => (u.Label, u.Count)));
    }

    #endregion

    private Trackwise.Shared.Models.CclOperationsReportDto Build() =>
        new CclOperationsReportBuilder(cfg).Build(new Dictionary<long, (MondayBoardRead?, string?)>
        {
            [Bookings] = (new MondayBoardRead(Bookings, "Bookings", ReadAt, bookings), null),
            [Dispatch] = (new MondayBoardRead(Dispatch, "Dispatch", ReadAt, dispatch), null),
            [Trips] = (new MondayBoardRead(Trips, "Trips", ReadAt, trips), null),
            [Clients] = (new MondayBoardRead(Clients, "Clients", ReadAt, clients), null),
            [People] = (new MondayBoardRead(People, "People", ReadAt, people), null)
        }, ReadAt, From, To);

    private void Booking(long id, string name, long? client = null) =>
        bookings.Add(Row(id, name, "DECEMBER 02, 2026 - WEDNESDAY", new()
        {
            [C.BookingStatus] = Col("status", "Confirmed"),
            [C.BookingClientLink] = Link(client)
        }));

    private void Unit(long id, string name, string group, long? booking = null, long? driver = null, long? helper = null,
        string? driverText = null, string? trips = null, string status = "Available") =>
        dispatch.Add(Row(id, name, group, new()
        {
            [C.UnitStatus] = Col("status", status),
            [C.DispatchDriver] = Col("dropdown", driverText),
            [C.DispatchBookingLink] = Link(booking),
            [C.DispatchDriverLink] = Link(driver),
            [C.DispatchHelperLink] = Link(helper),
            [C.DispatchTrips] = Col("numbers", trips)
        }));

    private void Trip(long id, string name, string group, long dispatch, string? qtyOnDr = null, string? loaded = null,
        string? kgLoaded = null, List<MondaySubitem>? drops = null) =>
        trips.Add(Row(id, name, group, new()
        {
            [C.TripDispatchLink] = Link(dispatch),
            [C.TripQtyOnDr] = Col("numbers", qtyOnDr),
            [C.TripQtyLoaded] = Col("numbers", loaded),
            [C.TripKgLoaded] = Col("numbers", kgLoaded)
        }, drops));

    private void ClientMaster(long id, string name, decimal min, decimal max) =>
        clients.Add(Row(id, name, "Clients", new()
        {
            [C.ClientTempMin] = Col("numbers", min.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            [C.ClientTempMax] = Col("numbers", max.ToString(System.Globalization.CultureInfo.InvariantCulture))
        }));

    private void Person(long id, string name, decimal rate2, decimal rate4, decimal basePay) =>
        people.Add(Row(id, name, "Drivers", new()
        {
            [C.PersonRate2T] = Col("numbers", rate2.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            [C.PersonRate4T] = Col("numbers", rate4.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            [C.PersonBasePay] = Col("numbers", basePay.ToString(System.Globalization.CultureInfo.InvariantCulture))
        }));

    private int dropId = 1000;
    private MondaySubitem Drop(string outlet, string arrival, string cutoff, string temp, string? kg = null) =>
        new(dropId++, outlet, null, new Dictionary<string, MondayColumnValue>
        {
            [C.DropOutlet] = Col("text", outlet),
            [C.DropArrival] = Col("hour", arrival),
            [C.DropCutoff] = Col("hour", cutoff),
            [C.DropTempArrival] = Col("text", temp),
            [C.DropKgBoxes] = Col("numbers", kg)
        });

    private static MondayRow Row(long id, string name, string group, Dictionary<string, MondayColumnValue> columns,
        List<MondaySubitem>? subitems = null) =>
        new(id, name, group, ReadAt.AddDays(-1), ReadAt, columns, subitems ?? []);

    private static MondayColumnValue Col(string type, string? text) => new(type, text, []);

    private static MondayColumnValue Link(long? id) => new("board_relation", null, id is { } i ? [i] : []);
}
