using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.UpdateTariff;

internal sealed class UpdateTariffHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<UpdateTariffCommand, Result>
{
    public async Task<Result> Handle(UpdateTariffCommand req, CancellationToken ct)
    {
        var query = tenantUow.Repository<Tariff>().Query();

        if (req.AutoSyncWithSource.HasValue)
        {
            query = query.Include(i => i.Rates);
        }

        var tariff = await query.FirstOrDefaultAsync(i => i.Id == req.Id, ct);

        if (tariff is null)
        {
            return Result.Fail($"Tariff with ID '{req.Id}' not found.");
        }

        // Direction-specific guardrails
        if (tariff.Direction == TariffDirection.Buy)
        {
            if (req.CustomerId.HasValue)
                return Result.Fail("Buying tariffs cannot be assigned to a Customer.");

            if (req.AutoSyncWithSource == true)
                return Result.Fail("AutoSyncWithSource is only applicable to Selling tariffs.");
        }

        // Validate referenced entities if changed
        if (req.CarrierId.HasValue && req.CarrierId != tariff.CarrierId)
        {
            var carrier = await tenantUow.Repository<Carrier>().GetByIdAsync(req.CarrierId.Value, ct);
            if (carrier is null)
                return Result.Fail($"Carrier with ID '{req.CarrierId}' not found.");
            if (!carrier.IsActive)
                return Result.Fail($"Carrier '{carrier.Name}' is inactive.");
        }

        if (req.CustomerId.HasValue && req.CustomerId != tariff.CustomerId)
        {
            if (await tenantUow.Repository<Customer>().GetByIdAsync(req.CustomerId.Value, ct) is null)
                return Result.Fail($"Customer with ID '{req.CustomerId}' not found.");
        }

        if (req.ContainerTypeId.HasValue && req.ContainerTypeId != tariff.ContainerTypeId)
        {
            if (await tenantUow.Repository<ContainerType>().GetByIdAsync(req.ContainerTypeId.Value, ct) is null)
                return Result.Fail($"Container type with ID '{req.ContainerTypeId}' not found.");
        }

        // Validate date range against effective values
        var targetFrom = req.EffectiveFrom ?? tariff.EffectiveFrom;
        var targetTo = req.EffectiveTo ?? tariff.EffectiveTo;
        if (targetTo.HasValue && targetTo.Value < targetFrom)
        {
            return Result.Fail("EffectiveTo must be on or after EffectiveFrom.");
        }

        // Check unique constraint when the resulting tariff will be Active
        var targetIsActive = req.IsActive ?? tariff.IsActive;
        if (targetIsActive)
        {
            var targetName = !string.IsNullOrWhiteSpace(req.Name) ? req.Name.Trim() : tariff.Name;
            var targetMode = req.Mode ?? tariff.Mode;
            var targetServiceLevel = req.ServiceLevel ?? tariff.ServiceLevel;
            var targetCustomerId = tariff.Direction == TariffDirection.Sell
                ? (req.CustomerId ?? tariff.CustomerId)
                : null;
            var targetCarrierId = req.CarrierId ?? tariff.CarrierId;

            var duplicate = await tenantUow.Repository<Tariff>().Query()
                .AnyAsync(i => i.Id != req.Id &&
                               i.Direction == tariff.Direction &&
                               i.Name == targetName &&
                               i.Mode == targetMode &&
                               i.ServiceLevel == targetServiceLevel &&
                               i.CustomerId == targetCustomerId &&
                               i.CarrierId == targetCarrierId &&
                               i.IsActive, ct);

            if (duplicate)
            {
                return Result.Fail($"An active {tariff.Direction} tariff with name '{targetName}' already exists for this scope.");
            }
        }

        tariff.UpdateDetails(
            mode: req.Mode,
            serviceLevel: req.ServiceLevel,
            name: req.Name,
            currency: req.Currency,
            effectiveFrom: req.EffectiveFrom,
            effectiveTo: req.EffectiveTo,
            isActive: req.IsActive,
            originLane: req.OriginLane,
            destinationLane: req.DestinationLane,
            truckType: req.TruckType,
            tonnageClass: req.TonnageClass,
            containerTypeId: req.ContainerTypeId,
            carrierId: req.CarrierId,
            customerId: req.CustomerId,
            contractRef: req.ContractRef);

        if (req.AutoSyncWithSource.HasValue && tariff.Direction == TariffDirection.Sell)
        {
            tariff.SetAutoSync(req.AutoSyncWithSource.Value);
        }

        tenantUow.Repository<Tariff>().Update(tariff);
        await tenantUow.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
