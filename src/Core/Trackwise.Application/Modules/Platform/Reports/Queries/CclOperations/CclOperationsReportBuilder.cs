using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>Turns the CCL operations boards, as read from Monday, into the CCL Operations report.</summary>
internal sealed class CclOperationsReportBuilder
{
    /// <summary>The Philippines has no daylight saving: Manila is UTC+8 all year.</summary>
    private static readonly TimeSpan Manila = TimeSpan.FromHours(8);

    private readonly CclOperationsBoards cfg;
    private readonly CclOperationsColumns col;
    private readonly IReadOnlyDictionary<string, string> aliases;
    private readonly List<string> problems = [];

    public CclOperationsReportBuilder(CclOperationsBoards cfg)
    {
        this.cfg = cfg;
        col = cfg.Columns;
        aliases = new Dictionary<string, string>(cfg.ClientAliases, StringComparer.OrdinalIgnoreCase);
    }

    public CclOperationsReportDto Build(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads,
        DateTime readAt, DateOnly from, DateOnly to)
    {
        var bookings = Rows(reads, cfg.Bookings, "Booking", col.BookingStatus).ToDictionary(r => r.Id);
        var dispatch = Rows(reads, cfg.Dispatch, "Dispatch", col.UnitStatus, col.DispatchDriver).ToDictionary(r => r.Id);
        var tripRows = Rows(reads, cfg.Deliveries, "Delivery monitoring", col.TripDispatchLink);
        var clientMaster = Rows(reads, cfg.Clients, "Client master", col.ClientTempMin, col.ClientTempMax).ToDictionary(r => r.Id);
        var people = Rows(reads, cfg.People, "Drivers & helpers master", col.PersonRate2T, col.PersonRate4T).ToDictionary(r => r.Id);
        var ranges = clientMaster.Values.GroupBy(c => ClientName(c.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => Range(g.First()), StringComparer.OrdinalIgnoreCase);

        var trips = tripRows.Select(t => Trip(t, dispatch, bookings, clientMaster, people, ranges))
            .Where(t => t.Date >= from && t.Date <= to)
            .ToList();
        var drops = trips.SelectMany(t => t.Drops).ToList();
        var pay = Pay(dispatch.Values, trips, people, from, to);

        return new CclOperationsReportDto
        {
            ReadAt = readAt,
            From = from,
            To = to,
            Summary = Summary(trips, drops, pay),
            Days = trips.GroupBy(t => t.Date).OrderBy(g => g.Key)
                .Select(g => new CclOpsDayDto(g.Key, g.Count(), g.Sum(t => t.Drops.Count), g.Sum(t => t.Kilos ?? 0),
                    OnTime(g.SelectMany(t => t.Drops))))
                .ToList(),
            Clients = trips.GroupBy(t => t.Client ?? "(no client)")
                .Select(g =>
                {
                    var ds = g.SelectMany(t => t.Drops).ToList();
                    return new CclOpsClientDto(g.Key, g.Count(), ds.Count, g.Sum(t => t.Kilos ?? 0), OnTime(ds),
                        ds.Count(d => d.Late == true), TempOk(ds), ds.Count(d => d.TempIssue is not null));
                })
                .OrderByDescending(c => c.Kilos).ThenByDescending(c => c.Trips)
                .ToList(),
            People = People(trips, pay),
            Units = UnitsDay(dispatch.Values, to) is { } day
                ? dispatch.Values.Where(d => DispatchDay(d) == day)
                    .GroupBy(d => d.Text(col.UnitStatus) ?? "(blank)")
                    .Select(g => new CclOpsCountDto(g.Key, g.Count()))
                    .OrderByDescending(c => c.Count)
                    .ToList()
                : [],
            UnitsDay = UnitsDay(dispatch.Values, to),
            Exceptions = drops.Where(d => d.Late == true || d.TempIssue is not null)
                .OrderByDescending(d => d.Trip.Date)
                .Select(d => new CclOpsExceptionDto(d.Trip.Date, d.Trip.Client, d.Trip.Plate, d.Outlet,
                    d.Cutoff?.ToString("hh:mm tt"), d.Arrival?.ToString("hh:mm tt"), d.Temp,
                    d.Trip.Range is { } r ? $"{r.Min} to {r.Max} °C" : null,
                    string.Join(", ", new[] { d.Late == true ? "Late" : null, d.TempIssue }.Where(x => x is not null)),
                    Url(cfg.Deliveries, d.Trip.Id)))
                .ToList(),
            LoadingChecks = trips.Where(t => t.QtyLoaded is not null || t.KilosLoaded is not null)
                .OrderByDescending(t => t.Date)
                .Select(t => new CclOpsLoadingDto(t.Date, t.Plate, t.Client, t.QtyOnDr, t.QtyLoaded,
                    t.QtyOnDr - t.QtyLoaded, t.KilosLoaded, t.KilosDelivered, t.KilosLoaded - t.KilosDelivered,
                    t.MissingNote, Url(cfg.Deliveries, t.Id)))
                .ToList(),
            Boards = Boards(reads),
            Problems = problems
        };
    }

    private TripRow Trip(MondayRow t, Dictionary<long, MondayRow> dispatch, Dictionary<long, MondayRow> bookings,
        Dictionary<long, MondayRow> clientMaster, Dictionary<long, MondayRow> people,
        Dictionary<string, (decimal Min, decimal Max)?> ranges)
    {
        var disp = Links(t, col.TripDispatchLink).Select(id => dispatch.GetValueOrDefault(id)).FirstOrDefault(d => d is not null);
        var booking = disp is null ? null
            : Links(disp, col.DispatchBookingLink).Select(id => bookings.GetValueOrDefault(id)).FirstOrDefault(b => b is not null);
        var client = booking is null ? null
            : Links(booking, col.BookingClientLink).Select(id => clientMaster.GetValueOrDefault(id)?.Name).Where(n => n is not null).Select(n => ClientName(n!)).FirstOrDefault()
              ?? ClientName(booking.Name);
        var range = client is not null && ranges.TryGetValue(client, out var r) ? r : null;
        var date = CclOpsValues.GroupDay(t.GroupTitle, Local(t.CreatedAt)) ?? Local(t.CreatedAt);

        var trip = new TripRow
        {
            Id = t.Id,
            Date = date,
            Plate = t.Name,
            Client = client,
            Range = range,
            Driver = Person(disp, col.DispatchDriverLink, col.DispatchDriver, people),
            Helper = Person(disp, col.DispatchHelperLink, col.DispatchHelper, people),
            QtyOnDr = Num(t, col.TripQtyOnDr),
            QtyLoaded = Num(t, col.TripQtyLoaded),
            KilosLoaded = Num(t, col.TripKgLoaded),
            MissingNote = t.Text(col.TripMissingNote)
        };
        if (CclOpsValues.Time(t.Text(col.TripGarageDeparture)) is { } gd && CclOpsValues.Time(t.Text(col.TripGarageArrival)) is { } ga)
            trip.TripMinutes = CclOpsValues.Minutes(gd, ga);

        foreach (var s in t.Subitems)
        {
            var arrival = CclOpsValues.Time(Text(s, col.DropArrival));
            var cutoff = CclOpsValues.Time(Text(s, col.DropCutoff));
            var departure = CclOpsValues.Time(Text(s, col.DropDeparture));
            var temp = CclOpsValues.Number(Text(s, col.DropTempArrival));
            var kg = Sum(CclOpsValues.Number(Text(s, col.DropKgBoxes)), CclOpsValues.Number(Text(s, col.DropKgSpecial)));
            trip.Drops.Add(new DropRow
            {
                Trip = trip,
                Outlet = Text(s, col.DropOutlet) ?? s.Name,
                Arrival = arrival,
                Cutoff = cutoff,
                Temp = temp,
                Kilos = kg,
                Late = arrival is { } a && cutoff is { } c ? a > c : null,
                DwellMinutes = arrival is { } a2 && departure is { } d2 ? CclOpsValues.Minutes(a2, d2) : null,
                TempIssue = temp is { } tv && range is { } rg ? tv > rg.Max ? "Too warm" : tv < rg.Min ? "Too cold" : null : null,
                TempChecked = temp is not null && range is not null
            });
        }

        trip.KilosDelivered = trip.Drops.Any(d => d.Kilos is not null) ? trip.Drops.Sum(d => d.Kilos ?? 0) : null;
        trip.Kilos = Num(t, col.TripActualKg) ?? trip.KilosDelivered;
        trip.DispatchId = disp?.Id;
        trip.Size = CclOpsValues.TruckSize(disp?.Name) ?? CclOpsValues.TruckSize(t.Name);
        return trip;
    }

    /// <summary>
    /// Pay per dispatch row that ran in the period: base pay for the day plus the 2T or 4T allowance for
    /// each trip. Trips come from the "Trips today" column, or else from the trips linked to the row.
    /// </summary>
    private List<PayRow> Pay(IEnumerable<MondayRow> dispatch, List<TripRow> trips, Dictionary<long, MondayRow> people,
        DateOnly from, DateOnly to)
    {
        var tripsByDispatch = trips.Where(t => t.DispatchId is not null).GroupBy(t => t.DispatchId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var rows = new List<PayRow>();
        foreach (var d in dispatch)
        {
            var day = DispatchDay(d);
            if (day < from || day > to) continue;
            var count = (int?)Num(d, col.DispatchTrips) ?? tripsByDispatch.GetValueOrDefault(d.Id);
            if (count <= 0) continue;
            var size = CclOpsValues.TruckSize(d.Name);
            foreach (var (link, text, role) in new[] { (col.DispatchDriverLink, col.DispatchDriver, "Driver"), (col.DispatchHelperLink, col.DispatchHelper, "Helper") })
            {
                var person = Person(d, link, text, people);
                if (person is null) continue;
                decimal? rate = person.Row is { } p ? Num(p, size == "4T" ? col.PersonRate4T : col.PersonRate2T) : null;
                decimal? basePay = person.Row is { } p2 ? Num(p2, col.PersonBasePay) : null;
                rows.Add(new PayRow(person.Name, role, day, count, rate * count, rate is null ? null : (basePay ?? 0) + rate * count));
            }
        }

        return rows;
    }

    private static CclOpsSummaryDto Summary(List<TripRow> trips, List<DropRow> drops, List<PayRow> pay)
    {
        var losses = trips.Where(t => t.KilosLoaded is not null && t.KilosDelivered is not null && t.KilosLoaded > t.KilosDelivered).ToList();
        var dwell = drops.Where(d => d.DwellMinutes is not null).Select(d => (decimal)d.DwellMinutes!.Value).ToList();
        var tripMins = trips.Where(t => t.TripMinutes is not null).Select(t => (decimal)t.TripMinutes!.Value).ToList();
        return new CclOpsSummaryDto
        {
            Trips = trips.Count,
            Drops = drops.Count,
            Kilos = trips.Sum(t => t.Kilos ?? 0),
            OnTimePercent = OnTime(drops),
            LateDrops = drops.Count(d => d.Late == true),
            TempOkPercent = TempOk(drops),
            TempOutOfRange = drops.Count(d => d.TempIssue is not null),
            TempChecked = drops.Count(d => d.TempChecked),
            TripsWithWeightLoss = losses.Count,
            WeightLossKilos = losses.Sum(t => t.KilosLoaded!.Value - t.KilosDelivered!.Value),
            MissingQty = trips.Where(t => t.QtyOnDr is not null && t.QtyLoaded is not null && t.QtyOnDr > t.QtyLoaded)
                .Sum(t => t.QtyOnDr!.Value - t.QtyLoaded!.Value),
            AvgDwellMinutes = dwell.Count > 0 ? Math.Round(dwell.Average(), 0) : null,
            AvgTripHours = tripMins.Count > 0 ? Math.Round(tripMins.Average() / 60, 1) : null,
            DriverPay = pay.Where(p => p.Role == "Driver").Sum(p => p.Pay ?? 0),
            HelperPay = pay.Where(p => p.Role == "Helper").Sum(p => p.Pay ?? 0)
        };
    }

    private static List<CclOpsPersonDto> People(List<TripRow> trips, List<PayRow> pay)
    {
        var keys = trips.SelectMany(t => new[] { (t.Driver?.Name, Role: "Driver"), (t.Helper?.Name, Role: "Helper") })
            .Where(k => k.Name is not null).Select(k => (Name: k.Name!, k.Role))
            .Concat(pay.Select(p => (p.Name, p.Role)))
            .Distinct();
        return keys.Select(k =>
            {
                var mine = trips.Where(t => (k.Role == "Driver" ? t.Driver : t.Helper)?.Name == k.Name).ToList();
                var ds = mine.SelectMany(t => t.Drops).ToList();
                var p = pay.Where(x => x.Name == k.Name && x.Role == k.Role).ToList();
                return new CclOpsPersonDto(k.Name, k.Role, p.Select(x => x.Day).Distinct().Count(), mine.Count, ds.Count,
                    OnTime(ds), TempOk(ds),
                    p.Any(x => x.Allowance is not null) ? p.Sum(x => x.Allowance ?? 0) : null,
                    p.Any(x => x.Pay is not null) ? p.Sum(x => x.Pay ?? 0) : null);
            })
            .OrderBy(x => x.Role).ThenByDescending(x => x.Trips)
            .ToList();
    }

    private PersonRef? Person(MondayRow? dispatchRow, string linkCol, string textCol, Dictionary<long, MondayRow> people)
    {
        if (dispatchRow is null) return null;
        var linked = Links(dispatchRow, linkCol).Select(id => people.GetValueOrDefault(id)).FirstOrDefault(p => p is not null);
        if (linked is not null) return new PersonRef(linked.Name.Trim().ToUpperInvariant(), linked);
        var typed = dispatchRow.Text(textCol)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        if (typed is null) return null;
        var match = people.Values.FirstOrDefault(p => string.Equals(p.Name.Trim(), typed, StringComparison.OrdinalIgnoreCase));
        return new PersonRef(typed.ToUpperInvariant(), match);
    }

    private DateOnly? UnitsDay(IEnumerable<MondayRow> dispatch, DateOnly to) =>
        dispatch.Select(DispatchDay).Where(d => d <= to).DefaultIfEmpty().Max() is { } d && d != default ? d : null;

    private static DateOnly DispatchDay(MondayRow d) => CclOpsValues.GroupDay(d.GroupTitle, Local(d.CreatedAt)) ?? Local(d.CreatedAt);

    private string ClientName(string name)
    {
        var n = string.Join(' ', name.ToUpperInvariant().Replace(".", "", StringComparison.Ordinal).Replace(",", "", StringComparison.Ordinal)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return aliases.TryGetValue(n, out var a) ? a.ToUpperInvariant() : n;
    }

    private (decimal Min, decimal Max)? Range(MondayRow client) =>
        Num(client, col.ClientTempMin) is { } min && Num(client, col.ClientTempMax) is { } max ? (min, max) : null;

    private static decimal? OnTime(IEnumerable<DropRow> drops)
    {
        var checkedDrops = drops.Where(d => d.Late is not null).ToList();
        return checkedDrops.Count == 0 ? null : Math.Round(100m * checkedDrops.Count(d => d.Late == false) / checkedDrops.Count, 1);
    }

    private static decimal? TempOk(IEnumerable<DropRow> drops)
    {
        var checkedDrops = drops.Where(d => d.TempChecked).ToList();
        return checkedDrops.Count == 0 ? null : Math.Round(100m * checkedDrops.Count(d => d.TempIssue is null) / checkedDrops.Count, 1);
    }

    private static IReadOnlyList<long> Links(MondayRow row, string column) =>
        row.Columns.TryGetValue(column, out var v) ? v.LinkedItemIds : [];

    private static decimal? Num(MondayRow row, string column) => CclOpsValues.Number(row.Text(column));

    private static string? Text(MondaySubitem s, string column) =>
        s.Columns.TryGetValue(column, out var v) && !string.IsNullOrWhiteSpace(v.Text) ? v.Text.Trim() : null;

    private static decimal? Sum(decimal? a, decimal? b) => a is null && b is null ? null : (a ?? 0) + (b ?? 0);

    private static DateOnly Local(DateTime utc) => DateOnly.FromDateTime(utc + Manila);

    /// <summary>The rows of one board; a board that isn't set up or couldn't be read gives none.</summary>
    private IReadOnlyList<MondayRow> Rows(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads,
        long boardId, string label, params string[] needed)
    {
        if (boardId == 0 || !reads.TryGetValue(boardId, out var read) || read.Board is null) return [];
        if (read.Board.Rows.Count > 0)
        {
            var present = read.Board.Rows.SelectMany(r => r.Columns.Keys).ToHashSet();
            foreach (var missing in needed.Where(c => !present.Contains(c)))
                problems.Add($"{label} board: column '{missing}' not found - check MondaySync Operations:Columns.");
        }

        return read.Board.Rows;
    }

    private List<CclSalesBoardDto> Boards(IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> reads) =>
        new (string Label, long Id)[]
            {
                ("Booking", cfg.Bookings), ("Dispatch", cfg.Dispatch), ("Delivery monitoring", cfg.Deliveries),
                ("Client master", cfg.Clients), ("Drivers & helpers master", cfg.People)
            }
            .Where(b => b.Id != 0)
            .Select(b => reads.TryGetValue(b.Id, out var r)
                ? new CclSalesBoardDto(b.Label, b.Id, r.Board?.Name, r.Board?.Rows.Count ?? 0, r.Board?.UpdatedAt, r.Error)
                : new CclSalesBoardDto(b.Label, b.Id, null, 0, null, "Not read"))
            .ToList();

    private string? Url(long boardId, long itemId) =>
        string.IsNullOrWhiteSpace(cfg.AccountUrl) ? null : $"{cfg.AccountUrl.TrimEnd('/')}/boards/{boardId}/pulses/{itemId}";

    private sealed record PersonRef(string Name, MondayRow? Row);

    private sealed record PayRow(string Name, string Role, DateOnly Day, int Trips, decimal? Allowance, decimal? Pay);

    private sealed class TripRow
    {
        public long Id { get; init; }
        public DateOnly Date { get; init; }
        public string Plate { get; init; } = "";
        public string? Client { get; init; }
        public (decimal Min, decimal Max)? Range { get; init; }
        public PersonRef? Driver { get; init; }
        public PersonRef? Helper { get; init; }
        public decimal? QtyOnDr { get; init; }
        public decimal? QtyLoaded { get; init; }
        public decimal? KilosLoaded { get; init; }
        public decimal? KilosDelivered { get; set; }
        public decimal? Kilos { get; set; }
        public string? MissingNote { get; init; }
        public int? TripMinutes { get; set; }
        public long? DispatchId { get; set; }
        public string? Size { get; set; }
        public List<DropRow> Drops { get; } = [];
    }

    private sealed class DropRow
    {
        public required TripRow Trip { get; init; }
        public required string Outlet { get; init; }
        public TimeOnly? Arrival { get; init; }
        public TimeOnly? Cutoff { get; init; }
        public decimal? Temp { get; init; }
        public decimal? Kilos { get; init; }
        public bool? Late { get; init; }
        public int? DwellMinutes { get; init; }
        public string? TempIssue { get; init; }
        public bool TempChecked { get; init; }
    }
}
