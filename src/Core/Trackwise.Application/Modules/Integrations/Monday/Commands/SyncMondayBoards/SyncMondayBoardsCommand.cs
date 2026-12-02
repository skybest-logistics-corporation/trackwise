using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

/// <summary>Sync now: runs the catch-up for the current tenant's boards straight away.</summary>
public class SyncMondayBoardsCommand : ICommand<Result<MondaySyncResultDto>>;
