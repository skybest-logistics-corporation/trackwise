using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Domain.Entities;

/// <summary>Where the catch-up sync stands on one Monday board, and its health for the report.</summary>
public class MondayBoardSync : Entity, ITenantEntity
{
    public required MondayBoardKind Kind { get; set; }
    public long BoardId { get; set; }

    /// <summary>
    /// The newest activity-log entry already applied. Null until the first full read of the board,
    /// which every later catch-up continues from.
    /// </summary>
    public DateTime? ActivityCursor { get; set; }

    public DateTime? LastSyncedAt { get; set; }
    public string? LastError { get; set; }
}
