using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Integrations.Monday.Services;

/// <summary>
/// Copies the CCL Sales &amp; Booking boards into TrackWise for the current tenant (set it on the
/// tenant unit of work first). Shared by the webhook, the catch-up job and the Sync now button.
/// </summary>
public interface IMondaySyncService : IApplicationService
{
    /// <summary>
    /// Every board: the first run reads all rows; later runs read only the rows the activity log
    /// says changed, and log each status change with its exact time.
    /// </summary>
    Task<MondaySyncSummary> CatchUpAsync(MondayTenantBoards boards, CancellationToken ct = default);

    /// <summary>Re-reads these rows now, as a webhook asks.</summary>
    Task SyncItemsAsync(MondayBoardKind kind, IReadOnlyCollection<long> itemIds, CancellationToken ct = default);
}

public sealed record MondaySyncSummary(int RowsRead, int StatusChanges, int WriteBacks, IReadOnlyList<string> Errors);
