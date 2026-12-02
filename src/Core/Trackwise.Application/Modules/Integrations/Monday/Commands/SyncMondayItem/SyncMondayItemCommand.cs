using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

/// <summary>Re-reads one Monday row in the background, after a webhook said it changed.</summary>
public record SyncMondayItemCommand : ICommand
{
    public Guid TenantId { get; init; }
    public MondayBoardKind Kind { get; init; }
    public long ItemId { get; init; }
}
