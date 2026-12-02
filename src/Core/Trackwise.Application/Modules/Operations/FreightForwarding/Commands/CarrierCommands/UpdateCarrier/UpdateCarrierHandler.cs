using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.UpdateCarrier;

internal sealed class UpdateCarrierHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<UpdateCarrierCommand, Result>
{
    public async Task<Result> Handle(UpdateCarrierCommand req, CancellationToken ct)
    {
        var carrier = await tenantUow.Repository<Carrier>()
            .Query()
            .FirstOrDefaultAsync(c => c.Id == req.Id, ct);

        if (carrier is null)
        {
            return Result.Fail($"Carrier with ID '{req.Id}' not found.");
        }

        carrier.UpdateDetails(
            name: req.Name,
            type: req.Type,
            scacCode: req.ScacCode ?? carrier.ScacCode,
            iataCode: req.IataCode ?? carrier.IataCode,
            accountNumber: req.AccountNumber ?? carrier.AccountNumber,
            contactEmail: req.ContactEmail ?? carrier.ContactEmail,
            contactPhone: req.ContactPhone ?? carrier.ContactPhone);

        tenantUow.Repository<Carrier>().Update(carrier);
        await tenantUow.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
