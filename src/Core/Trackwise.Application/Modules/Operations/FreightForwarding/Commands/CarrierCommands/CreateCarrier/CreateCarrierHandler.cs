using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.CreateCarrier;

internal sealed class CreateCarrierHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<CreateCarrierCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCarrierCommand req, CancellationToken ct)
    {
        var normalizedCode = req.Code.Trim().ToUpperInvariant();

        var duplicate = await tenantUow.Repository<Carrier>()
            .Query()
            .AnyAsync(c => c.Code == normalizedCode, ct);

        if (duplicate)
        {
            return Result<Guid>.Fail($"A carrier with code '{normalizedCode}' already exists.");
        }

        var carrier = Carrier.Create(
            code: normalizedCode,
            name: req.Name,
            type: req.Type,
            scacCode: req.ScacCode,
            iataCode: req.IataCode,
            accountNumber: req.AccountNumber,
            contactEmail: req.ContactEmail,
            contactPhone: req.ContactPhone);

        await tenantUow.Repository<Carrier>().AddAsync(carrier, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result<Guid>.Ok(carrier.Id);
    }
}
