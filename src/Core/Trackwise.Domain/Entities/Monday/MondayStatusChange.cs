using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Domain.Entities;

/// <summary>
/// One status change on a synced Monday row: the log the report times each stage from (inquiry to
/// quote, sent to accepted, pending to confirmed).
/// </summary>
public class MondayStatusChange : Entity, ITenantEntity
{
    public Guid MondayItemId { get; set; }
    public long ItemId { get; set; }
    public required MondayBoardKind Kind { get; set; }
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public DateTime ChangedAt { get; set; }

    /// <summary>Monday's user id of whoever changed it, when the activity log says.</summary>
    public long? ChangedBy { get; set; }

    public MondayChangeSource Source { get; set; }

    /// <summary>
    /// A webhook re-read and the activity log report the same change at slightly different times;
    /// within this window they count as one.
    /// </summary>
    public static readonly TimeSpan SameChangeWindow = TimeSpan.FromMinutes(10);
}
