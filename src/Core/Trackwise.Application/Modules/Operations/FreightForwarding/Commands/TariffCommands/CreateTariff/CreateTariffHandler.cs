using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CreateTariff;

internal sealed class CreateTariffHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<CreateTariffCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateTariffCommand req, CancellationToken ct)
    {
        if (req.Direction == TariffDirection.Buy && !req.CarrierId.HasValue)
        {
            return Result<Guid>.Fail("A Buying tariff must specify a Carrier.");
        }

        if (req.CarrierId.HasValue)
        {
            var carrier = await tenantUow.Repository<Carrier>().GetByIdAsync(req.CarrierId.Value, ct);
            if (carrier is null)
                return Result<Guid>.Fail($"Carrier with ID '{req.CarrierId}' not found.");
            if (!carrier.IsActive)
                return Result<Guid>.Fail($"Carrier '{carrier.Name}' is inactive.");
        }

        var effectiveCustomerId = req.Direction == TariffDirection.Sell ? req.CustomerId : null;

        if (effectiveCustomerId.HasValue &&
            await tenantUow.Repository<Customer>().GetByIdAsync(effectiveCustomerId.Value, ct) is null)
        {
            return Result<Guid>.Fail($"Customer with ID '{effectiveCustomerId}' not found.");
        }

        if (req.ContainerTypeId.HasValue &&
            await tenantUow.Repository<ContainerType>().GetByIdAsync(req.ContainerTypeId.Value, ct) is null)
        {
            return Result<Guid>.Fail($"Container type with ID '{req.ContainerTypeId}' not found.");
        }

        var trimmedName = req.Name.Trim();

        // Matches TariffConfiguration unique index
        var existing = await tenantUow.Repository<Tariff>()
            .GetAsync(i => i.Direction == req.Direction &&
                           i.Name == trimmedName &&
                           i.Mode == req.Mode &&
                           i.ServiceLevel == req.ServiceLevel &&
                           i.CustomerId == effectiveCustomerId &&
                           i.CarrierId == req.CarrierId &&
                           i.IsActive, ct);

        if (existing is not null)
        {
            return Result<Guid>.Fail($"An active {req.Direction} tariff with name '{trimmedName}' already exists for this scope.");
        }

        var tariff = Tariff.Create(
            direction: req.Direction,
            mode: req.Mode,
            serviceLevel: req.ServiceLevel,
            name: trimmedName,
            currency: req.Currency,
            originLane: req.OriginLane?.Trim(),
            destinationLane: req.DestinationLane?.Trim(),
            truckType: req.TruckType,
            tonnageClass: req.TonnageClass,
            containerTypeId: req.ContainerTypeId,
            carrierId: req.CarrierId,
            effectiveFrom: req.EffectiveFrom,
            contractRef: req.ContractRef?.Trim(),
            customerId: effectiveCustomerId,
            autoSyncWithSource: req.Direction == TariffDirection.Sell && req.AutoSyncWithSource);

        if (req.EffectiveTo.HasValue)
        {
            tariff.UpdateDetails(
                mode: null,
                serviceLevel: null,
                name: null,
                currency: null,
                effectiveFrom: null,
                effectiveTo: req.EffectiveTo,
                isActive: null,
                originLane: null,
                destinationLane: null,
                truckType: req.TruckType,
                tonnageClass: req.TonnageClass,
                containerTypeId: null,
                carrierId: null,
                customerId: null,
                contractRef: req.ContractRef ?? string.Empty);
        }

        await tenantUow.Repository<Tariff>().AddAsync(tariff, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result<Guid>.Ok(tariff.Id);
    }
}
