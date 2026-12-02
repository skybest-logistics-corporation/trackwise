using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Domain.Entities;

/// <summary>
/// TrackWise's copy of one row on a CCL Sales &amp; Booking board on Monday. Staff keep working on
/// Monday; the sync re-reads a row whenever it changes and overwrites this copy, so Monday owns
/// every field here except <see cref="ReferenceNumber" />, <see cref="CustomerId" /> and a
/// booking's <see cref="Amount" />, which TrackWise works out and writes back to the row.
/// </summary>
public class MondayItem : Entity, ITenantEntity
{
    public required MondayBoardKind Kind { get; set; }
    public long BoardId { get; set; }

    /// <summary>Monday's item id; unique, and the key every sync upserts on.</summary>
    public long ItemId { get; set; }

    public required string Name { get; set; }
    public string? GroupTitle { get; set; }

    /// <summary>The status label as Monday shows it; null when the cell is blank.</summary>
    public string? Status { get; set; }

    /// <summary>When the row entered <see cref="Status" />, from the status log.</summary>
    public DateTime? StatusSince { get; set; }

    /// <summary>Every column as Monday displays it (column id to text), for anything not lifted into a field.</summary>
    public string ValuesJson { get; set; } = "{}";

    public long? AccountItemId { get; set; }
    public long? InquiryItemId { get; set; }
    public long? QuotationItemId { get; set; }
    public long? TariffItemId { get; set; }

    /// <summary>
    /// The row's own date: when an inquiry came in, a quotation was prepared, a tariff takes effect
    /// or a booking is served.
    /// </summary>
    public DateOnly? Date { get; set; }

    /// <summary>Service or truck size, e.g. "4 Tonner" or "Cold storage".</summary>
    public string? Service { get; set; }

    /// <summary>A quotation's offered rate, a tariff line's rate, or the price TrackWise set on a booking.</summary>
    public decimal? Amount { get; set; }

    /// <summary>A quotation's costing per trip.</summary>
    public decimal? Cost { get; set; }

    /// <summary>Why an inquiry was lost, a quotation declined or a booking cancelled or lost.</summary>
    public string? Reason { get; set; }

    /// <summary>Subitems on the row; on a quotation, each is one proposal round.</summary>
    public int SubitemCount { get; set; }

    /// <summary>The number TrackWise issued (CCL-INQ, SLC-RFVQ, BKN-RFV) and wrote back to Monday.</summary>
    public string? ReferenceNumber { get; set; }

    /// <summary>The TrackWise customer an account row was matched to by name.</summary>
    public Guid? CustomerId { get; set; }

    public DateTime MondayCreatedAt { get; set; }
    public DateTime? MondayUpdatedAt { get; set; }

    /// <summary>Deleted or archived on Monday. Kept, so history and the report still count it.</summary>
    public bool IsRemoved { get; set; }

    public DateTime LastSyncedAt { get; set; }

    /// <summary>What's wrong with the row (a missing link, an unknown status), also shown on Monday; null when fine.</summary>
    public string? SyncProblem { get; set; }
}
