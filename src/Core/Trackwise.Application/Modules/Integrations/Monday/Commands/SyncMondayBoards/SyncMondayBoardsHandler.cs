using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Integrations.Monday.Services;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

internal sealed class SyncMondayBoardsHandler(
    ITenantUnitOfWork tenantUow,
    IOptions<MondaySyncOptions> options,
    IMondaySyncService sync) : IAppRequestHandler<SyncMondayBoardsCommand, Result<MondaySyncResultDto>>
{
    public async Task<Result<MondaySyncResultDto>> Handle(SyncMondayBoardsCommand req, CancellationToken ct)
    {
        var boards = options.Value.ForTenant(tenantUow.GetCurrentTenant().Id);
        if (boards is null || string.IsNullOrWhiteSpace(options.Value.ApiToken))
        {
            return Result<MondaySyncResultDto>.Fail("Monday sync isn't set up for this company.");
        }

        var summary = await sync.CatchUpAsync(boards, ct);
        return Result<MondaySyncResultDto>.Ok(new MondaySyncResultDto
        {
            RowsRead = summary.RowsRead,
            StatusChanges = summary.StatusChanges,
            WriteBacks = summary.WriteBacks,
            Errors = summary.Errors.ToList()
        });
    }
}
