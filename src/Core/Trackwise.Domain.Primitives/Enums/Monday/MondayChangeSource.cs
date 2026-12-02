namespace Trackwise.Domain.Primitives.Enums;

/// <summary>How TrackWise learned of a Monday status change.</summary>
public enum MondayChangeSource
{
    /// <summary>The row's status when TrackWise first saw it, dated when the row was created.</summary>
    FirstSeen,

    /// <summary>A webhook triggered a re-read that found a new status; dated when TrackWise read it.</summary>
    Webhook,

    /// <summary>The board's activity log, which carries the exact time and who made the change.</summary>
    ActivityLog
}
