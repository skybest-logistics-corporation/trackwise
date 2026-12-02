using Trackwise.Domain.Entities;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Integrations.Monday;

/// <summary>
/// The column ids and status labels of the CCL Sales &amp; Booking boards. This is the contract with
/// the board build script (<c>monday-export/ccl-sync/build_boards.py</c>): change both or neither.
/// </summary>
internal sealed record MondayBoardSchema(
    MondayBoardKind Kind,
    string StatusColumn,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<string> OpenStatuses,
    string? DateColumn = null,
    string? AccountColumn = null,
    string? InquiryColumn = null,
    string? QuotationColumn = null,
    string? TariffColumn = null,
    string? ServiceColumn = null,
    string? AmountColumn = null,
    string? CostColumn = null,
    string? ReasonColumn = null,
    string? ReferenceSeries = null)
{
    /// <summary>Columns only TrackWise writes. Changes to them are TrackWise's own and never trigger a sync.</summary>
    public const string RefColumn = "tw_ref";
    public const string SyncColumn = "tw_sync";
    public const string NoteColumn = "tw_note";
    public const string BookingPriceColumn = "b_price";

    public const string Synced = "Synced";
    public const string Error = "Error";

    public static readonly IReadOnlySet<string> TrackWiseColumns =
        new HashSet<string> { RefColumn, SyncColumn, NoteColumn, BookingPriceColumn };

    /// <summary>Inquiry numbers have no nSFS equivalent, so they run on their own series.</summary>
    public const string InquirySeries = "CCL-INQ";

    public static readonly MondayBoardSchema Account = new(MondayBoardKind.Account, "a_status",
        ["Prospect", "Active", "Inactive"], []);

    public static readonly MondayBoardSchema Inquiry = new(MondayBoardKind.Inquiry, "i_status",
        ["New", "Costing", "Quoted", "Won", "Lost", "On hold"], ["New", "Costing", "Quoted", "On hold"],
        DateColumn: "i_date", AccountColumn: "i_account", ServiceColumn: "i_service", ReasonColumn: "i_reason",
        ReferenceSeries: InquirySeries);

    public static readonly MondayBoardSchema Quotation = new(MondayBoardKind.Quotation, "q_status",
        ["Draft", "For approval", "Sent", "Negotiating", "Accepted", "Declined", "Expired"],
        ["Draft", "For approval", "Sent", "Negotiating"],
        DateColumn: "q_date", AccountColumn: "q_account", InquiryColumn: "q_inquiry", ServiceColumn: "q_service",
        AmountColumn: "q_offer", CostColumn: "q_cost", ReasonColumn: "q_reason",
        ReferenceSeries: WorkfileSeries.ReeferQuotation);

    public static readonly MondayBoardSchema Tariff = new(MondayBoardKind.Tariff, "t_status",
        ["Active", "Superseded"], [],
        DateColumn: "t_effective", AccountColumn: "t_account", QuotationColumn: "t_quote", ServiceColumn: "t_size",
        AmountColumn: "t_rate");

    public static readonly MondayBoardSchema Booking = new(MondayBoardKind.Booking, "b_status",
        ["Pending", "Confirmed", "Dispatched", "Delivered", "Cancelled", "Lost"], ["Pending", "Confirmed", "Dispatched"],
        DateColumn: "b_date", AccountColumn: "b_account", QuotationColumn: "b_quote", TariffColumn: "b_tariff",
        ServiceColumn: "b_size", ReasonColumn: "b_reason", ReferenceSeries: WorkfileSeries.Reefer);

    public static MondayBoardSchema For(MondayBoardKind kind) => kind switch
    {
        MondayBoardKind.Account => Account,
        MondayBoardKind.Inquiry => Inquiry,
        MondayBoardKind.Quotation => Quotation,
        MondayBoardKind.Tariff => Tariff,
        _ => Booking
    };
}
