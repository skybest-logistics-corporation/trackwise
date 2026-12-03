namespace Trackwise.Shared.Models;

/// <summary>
/// The CCL Sales report: the sales boards in the MARKETING folder of the Cold Chain workspace on
/// Monday, read as they are (TrackWise never writes to them), for management to follow deals,
/// quotations and follow-ups.
/// </summary>
public record CclSalesReportDto
{
    /// <summary>When the boards were read from Monday. Reads are reused for a few minutes.</summary>
    public DateTime ReadAt { get; set; }

    /// <summary>An open deal or quote with no update for this many days counts as stale.</summary>
    public int StaleDays { get; set; }

    /// <summary>Deals not yet closed or booked.</summary>
    public int OpenDeals { get; set; }

    /// <summary>Open deals with no update in <see cref="StaleDays" /> days.</summary>
    public int StaleDeals { get; set; }

    /// <summary>Deals that reached Closed Deal or Booking this calendar month.</summary>
    public int WonThisMonth { get; set; }

    /// <summary>Quotations still open on the Rate Offer list (status not Done).</summary>
    public int OpenQuotes { get; set; }

    /// <summary>Booth-form leads not marked Done.</summary>
    public int OpenBoothLeads { get; set; }

    public IReadOnlyList<CclSalesCountDto> Stages { get; set; } = [];
    public IReadOnlyList<CclSalesOwnerDto> Owners { get; set; } = [];
    public IReadOnlyList<CclSalesCountDto> Sources { get; set; } = [];
    public IReadOnlyList<CclSalesDealDto> Deals { get; set; } = [];
    public IReadOnlyList<CclSalesQuoteDto> Quotes { get; set; } = [];
    public IReadOnlyList<CclSalesCountDto> ClientStatuses { get; set; } = [];
    public IReadOnlyList<CclSalesClientDto> Clients { get; set; } = [];
    public IReadOnlyList<CclSalesLeadDto> BoothLeads { get; set; } = [];
    public IReadOnlyList<CclSalesBoardDto> Boards { get; set; } = [];

    /// <summary>Things on the boards the report could not read as expected (unknown labels, missing columns).</summary>
    public IReadOnlyList<string> Problems { get; set; } = [];
}

/// <param name="Open">For a stage or source: how many of the rows are still open.</param>
public record CclSalesCountDto(string Label, int Count, int Open);

/// <param name="Won">Deals that reached Closed Deal or Booking.</param>
public record CclSalesOwnerDto(string Owner, int OpenDeals, int StaleDeals, int Won, int OpenQuotes);

/// <param name="Stage">The furthest stage reached: Not started, Telemarketing, Costing, Quotation, Negotiation, Closed deal, Booking.</param>
/// <param name="LastUpdate">The latest of the row's and its subitems' changes and follow-up dates.</param>
/// <param name="Url">The row on Monday; null when the account address isn't set.</param>
public record CclSalesDealDto(
    long ItemId,
    string Name,
    string? Client,
    string? Source,
    string Owners,
    string Stage,
    string? StageStatus,
    DateOnly? StageDate,
    bool IsOpen,
    bool IsStale,
    bool OnHold,
    DateTime? LastUpdate,
    int? DaysSinceUpdate,
    string? Service,
    string? Note,
    string? Url);

/// <param name="Round">Proposal round: 1, or 2-3 when a later proposal is noted.</param>
public record CclSalesQuoteDto(
    long ItemId,
    string Reference,
    string? Client,
    string? Service,
    DateOnly? InquiryDate,
    DateOnly? SentDate,
    string? Status,
    int Round,
    string? Remarks,
    bool IsOpen,
    bool IsStale,
    int? DaysWaiting,
    string Owners,
    string? Url);

public record CclSalesClientDto(
    long ItemId,
    string Name,
    string? Status,
    string Owners,
    string? Service,
    string? Frequency,
    bool HasContract,
    bool RatesUpdated,
    int OpenDeals,
    int Quotes,
    DateTime? LastUpdate,
    string? Url);

public record CclSalesLeadDto(
    long ItemId,
    string Name,
    string? Company,
    string? Services,
    string? Status,
    DateOnly? Date,
    string? Url);

/// <param name="UpdatedAt">When anything on the board last changed.</param>
public record CclSalesBoardDto(string Board, long BoardId, string? Name, int Rows, DateTime? UpdatedAt, string? Error);
