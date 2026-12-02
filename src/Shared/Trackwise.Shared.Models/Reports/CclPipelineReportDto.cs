namespace Trackwise.Shared.Models;

/// <summary>
/// The CCL Sales &amp; Bookings report: inquiries to quotations to bookings as synced from the
/// Monday boards, with how long rows sit in each status.
/// </summary>
public record CclPipelineReportDto
{
    public int Inquiries { get; set; }
    public int InquiriesQuoted { get; set; }
    public int InquiriesWon { get; set; }
    public int InquiriesLost { get; set; }
    public int Quotations { get; set; }
    public int QuotationsSent { get; set; }
    public int QuotationsAccepted { get; set; }
    public int QuotationsDeclined { get; set; }
    public int Bookings { get; set; }
    public int BookingsDelivered { get; set; }
    public int BookingsCancelled { get; set; }
    public int BookingsWithoutQuotation { get; set; }

    /// <summary>Inquiries that reached a quotation, of all inquiries.</summary>
    public double InquiryToQuotePercent { get; set; }

    /// <summary>Accepted quotations, of quotations sent to the client.</summary>
    public double QuoteAcceptPercent { get; set; }

    /// <summary>Won inquiries, of inquiries that are decided (won or lost).</summary>
    public double InquiryWinPercent { get; set; }

    /// <summary>Delivered bookings, of bookings that are finished (delivered, cancelled or lost).</summary>
    public double BookingCompletionPercent { get; set; }

    public double AverageProposalRounds { get; set; }
    public decimal DeliveredRevenue { get; set; }

    public IReadOnlyList<CclStatusCountDto> StatusCounts { get; set; } = [];
    public IReadOnlyList<CclStageTimeDto> StageTimes { get; set; } = [];
    public IReadOnlyList<CclReasonCountDto> Reasons { get; set; } = [];
    public IReadOnlyList<CclClientRowDto> Clients { get; set; } = [];
    public IReadOnlyList<CclItemDto> Stuck { get; set; } = [];
    public IReadOnlyList<CclItemDto> Problems { get; set; } = [];
    public IReadOnlyList<CclBoardSyncDto> Boards { get; set; } = [];
}

/// <param name="Board">"Inquiries", "Quotations", "Bookings" ...</param>
public record CclStatusCountDto(string Board, string Status, int Count);

/// <summary>How long rows stayed in a status before moving on; rows still in it are not counted.</summary>
public record CclStageTimeDto(string Board, string Status, int Moves, double AverageHours, double MedianHours);

public record CclReasonCountDto(string Board, string Reason, int Count);

public record CclClientRowDto(string Client, int Inquiries, int Quotations, int Bookings, int Delivered, decimal Revenue);

public record CclItemDto(string Board, string Name, string? ReferenceNumber, string? Status, DateTime? Since,
    double Days, string? Note);

public record CclBoardSyncDto(string Board, long BoardId, int Rows, DateTime? LastSyncedAt, string? LastError);

/// <summary>What a Sync now run did.</summary>
public record MondaySyncResultDto
{
    public int RowsRead { get; set; }
    public int StatusChanges { get; set; }
    public int WriteBacks { get; set; }
    public List<string> Errors { get; set; } = [];
}
