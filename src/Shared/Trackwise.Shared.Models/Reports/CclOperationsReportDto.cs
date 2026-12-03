namespace Trackwise.Shared.Models;

/// <summary>
/// The CCL Operations report: trips, drops, tonnage, cut-off and temperature checks, loading checks and
/// crew pay, read from the CCL booking, dispatch and delivery monitoring boards on Monday as they are
/// (TrackWise never writes to them).
/// </summary>
public record CclOperationsReportDto
{
    /// <summary>When the boards were read from Monday. Reads are reused for a few minutes.</summary>
    public DateTime ReadAt { get; set; }

    /// <summary>First and last delivery day covered (Manila dates).</summary>
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }

    public CclOpsSummaryDto Summary { get; set; } = new();
    public IReadOnlyList<CclOpsDayDto> Days { get; set; } = [];
    public IReadOnlyList<CclOpsClientDto> Clients { get; set; } = [];
    public IReadOnlyList<CclOpsPersonDto> People { get; set; } = [];

    /// <summary>Units on the latest dispatch day, by unit status (Available, For Repair, Buffer unit...).</summary>
    public IReadOnlyList<CclOpsCountDto> Units { get; set; } = [];

    /// <summary>The day <see cref="Units" /> is for.</summary>
    public DateOnly? UnitsDay { get; set; }

    /// <summary>Drops that arrived after cut-off or outside the client's temperature range.</summary>
    public IReadOnlyList<CclOpsExceptionDto> Exceptions { get; set; } = [];

    /// <summary>Trips where loading was checked: quantity on DR vs loaded, kilos loaded vs delivered.</summary>
    public IReadOnlyList<CclOpsLoadingDto> LoadingChecks { get; set; } = [];

    public IReadOnlyList<CclSalesBoardDto> Boards { get; set; } = [];

    /// <summary>Things on the boards the report could not read as expected (missing columns, unreadable values).</summary>
    public IReadOnlyList<string> Problems { get; set; } = [];
}

/// <param name="OnTimePercent">Drops that arrived by their cut-off, out of drops with both times filled; null when none.</param>
/// <param name="TempOkPercent">Drops inside the client's temperature range, out of drops that could be checked; null when none.</param>
/// <param name="AvgDwellMinutes">Average minutes from arrival to departure at an outlet.</param>
/// <param name="AvgTripHours">Average hours from leaving the garage to coming back.</param>
public record CclOpsSummaryDto
{
    public int Trips { get; set; }
    public int Drops { get; set; }
    public decimal Kilos { get; set; }
    public decimal? OnTimePercent { get; set; }
    public int LateDrops { get; set; }
    public decimal? TempOkPercent { get; set; }
    public int TempOutOfRange { get; set; }
    public int TempChecked { get; set; }
    public int TripsWithWeightLoss { get; set; }
    public decimal WeightLossKilos { get; set; }
    public decimal MissingQty { get; set; }
    public decimal? AvgDwellMinutes { get; set; }
    public decimal? AvgTripHours { get; set; }
    public decimal DriverPay { get; set; }
    public decimal HelperPay { get; set; }
}

public record CclOpsDayDto(DateOnly Date, int Trips, int Drops, decimal Kilos, decimal? OnTimePercent);

public record CclOpsClientDto(
    string Client,
    int Trips,
    int Drops,
    decimal Kilos,
    decimal? OnTimePercent,
    int LateDrops,
    decimal? TempOkPercent,
    int TempOutOfRange);

/// <param name="Role">Driver or Helper.</param>
/// <param name="Allowance">Trip allowance for the period: the 2T or 4T rate per trip.</param>
/// <param name="Pay">Base pay for each day worked plus the allowance; null when the person has no rates on the master list.</param>
public record CclOpsPersonDto(
    string Name,
    string Role,
    int Days,
    int Trips,
    int Drops,
    decimal? OnTimePercent,
    decimal? TempOkPercent,
    decimal? Allowance,
    decimal? Pay);

public record CclOpsCountDto(string Label, int Count);

/// <param name="Issue">"Late", "Too warm", "Too cold", or two of them joined.</param>
public record CclOpsExceptionDto(
    DateOnly Date,
    string? Client,
    string Plate,
    string Outlet,
    string? Cutoff,
    string? Arrival,
    decimal? Temp,
    string? Range,
    string Issue,
    string? Url);

public record CclOpsLoadingDto(
    DateOnly Date,
    string Plate,
    string? Client,
    decimal? QtyOnDr,
    decimal? QtyLoaded,
    decimal? Missing,
    decimal? KilosLoaded,
    decimal? KilosDelivered,
    decimal? WeightLoss,
    string? Note,
    string? Url);
