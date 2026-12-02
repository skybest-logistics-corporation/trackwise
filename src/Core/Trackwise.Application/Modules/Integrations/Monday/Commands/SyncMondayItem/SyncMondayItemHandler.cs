using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Integrations.Monday.Services;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

internal sealed class SyncMondayItemHandler(
    IMasterUnitOfWork masterUow,
    ITenantUnitOfWork tenantUow,
    IMondaySyncService sync) : IAppRequestHandler<SyncMondayItemCommand, Result>
{
    public async Task<Result> Handle(SyncMondayItemCommand req, CancellationToken ct)
    {
        var tenant = await masterUow.Repository<Tenant>().GetByIdAsync(req.TenantId, ct);
        if (tenant is null)
        {
            return Result.Fail($"Tenant {req.TenantId} not found");
        }

        tenantUow.SetCurrentTenant(tenant);

        // Thrown, not returned: the background runner then retries, and the catch-up covers the rest.
        await sync.SyncItemsAsync(req.Kind, [req.ItemId], ct);
        return Result.Ok();
    }
}
