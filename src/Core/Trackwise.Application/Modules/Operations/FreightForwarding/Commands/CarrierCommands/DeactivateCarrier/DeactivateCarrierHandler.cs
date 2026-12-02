using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.DeactivateCarrier;

internal sealed class DeactivateCarrierHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<DeactivateCarrierCommand, Result>
{
    public async Task<Result> Handle(DeactivateCarrierCommand req, CancellationToken ct)
    {
        var carrier = await tenantUow.Repository<Carrier>()
            .Query()
            .FirstOrDefaultAsync(c => c.Id == req.Id, ct);

        if (carrier is null)
        {
            return Result.Fail($"Carrier with ID '{req.Id}' not found.");
        }

        if (!carrier.IsActive)
        {
            return Result.Fail("Carrier is already inactive.");
        }

        var hasActiveBuyingTariffs = await tenantUow.Repository<Tariff>()
            .Query()
            .AnyAsync(t => t.CarrierId == req.Id &&
                           t.Direction == TariffDirection.Buy &&
                           t.IsActive, ct);

        if (hasActiveBuyingTariffs)
        {
            return Result.Fail(
                $"Cannot deactivate carrier '{carrier.Name}' while it has active buying tariffs. Deactivate or supersede those tariffs first.");
        }

        carrier.Deactivate();
        tenantUow.Repository<Carrier>().Update(carrier);
        await tenantUow.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
