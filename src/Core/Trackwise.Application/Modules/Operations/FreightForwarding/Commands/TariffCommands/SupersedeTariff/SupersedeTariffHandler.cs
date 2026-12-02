using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.SupersedeTariff;

internal sealed class SupersedeTariffHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<SupersedeTariffCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SupersedeTariffCommand req, CancellationToken ct)
    {
        var source = await tenantUow.Repository<Tariff>()
            .Query()
            .Include(i => i.Rates)
            .FirstOrDefaultAsync(i => i.Id == req.Id, ct);

        if (source is null)
        {
            return Result<Guid>.Fail($"Tariff with ID '{req.Id}' not found.");
        }

        if (!source.IsActive)
        {
            return Result<Guid>.Fail("Only an active tariff can be superseded.");
        }

        if (req.EffectiveFrom <= source.EffectiveFrom)
        {
            return Result<Guid>.Fail(
                $"New EffectiveFrom ({req.EffectiveFrom:yyyy-MM-dd}) must be after the current version's EffectiveFrom ({source.EffectiveFrom:yyyy-MM-dd}).");
        }

        // 1. Deactivate old version first so the filtered unique index ("IsActive" = true) never collides
        source.Deactivate(req.EffectiveFrom.AddDays(-1));
        tenantUow.Repository<Tariff>().Update(source);

        // 2. Create superseding version
        var replacement = Tariff.CreateSuperseding(source, req.EffectiveFrom, req.EffectiveTo);

        if (!string.IsNullOrWhiteSpace(req.ContractRef))
        {
            replacement.UpdateDetails(
                mode: null,
                serviceLevel: null,
                name: null,
                currency: null,
                effectiveFrom: null,
                effectiveTo: null,
                isActive: null,
                originLane: null,
                destinationLane: null,
                truckType: null,
                tonnageClass: null,
                containerTypeId: null,
                carrierId: null,
                customerId: null,
                contractRef: req.ContractRef);
        }

        await tenantUow.Repository<Tariff>().AddAsync(replacement, ct);

        // 3. Clone all rates (preserving carrier links & markups) and map OldRateId -> NewRate
        var oldToNewRateMap = new Dictionary<Guid, TariffRate>(source.Rates.Count);

        foreach (var sourceRate in source.Rates)
        {
            var clonedRate = replacement.CloneRate(sourceRate);
            oldToNewRateMap[sourceRate.Id] = clonedRate;
            await tenantUow.Repository<TariffRate>().AddAsync(clonedRate, ct);
        }

        // 4. If superseding a Carrier Buying Tariff, re-point AutoSync Selling TariffRates to the new version's rates
        if (source.Direction == TariffDirection.Buy && oldToNewRateMap.Count > 0)
        {
            var oldRateIds = oldToNewRateMap.Keys.ToList();

            var dependentSellingRates = await tenantUow.Repository<TariffRate>()
                .Query()
                .Include(r => r.Tariff)
                .Where(r => r.SourceTariffRateId.HasValue &&
                            oldRateIds.Contains(r.SourceTariffRateId.Value) &&
                            r.AutoSyncWithSource &&
                            r.Tariff != null &&
                            r.Tariff.IsActive &&
                            r.Tariff.Direction == TariffDirection.Sell)
                .ToListAsync(ct);

            foreach (var sellingRate in dependentSellingRates)
            {
                if (oldToNewRateMap.TryGetValue(sellingRate.SourceTariffRateId!.Value, out var newCarrierRate))
                {
                    sellingRate.SourceTariffRateId = newCarrierRate.Id;
                    sellingRate.LastSyncedAt = DateTimeOffset.UtcNow;
                    tenantUow.Repository<TariffRate>().Update(sellingRate);
                }
            }
        }

        // 5. Record audit history on both old and new versions
        var reason = !string.IsNullOrWhiteSpace(req.Reason)
            ? req.Reason.Trim()
            : $"Superseded by version {replacement.Version} ({replacement.Id})";

        var history = TariffHistory.Create(
            tariffId: source.Id,
            oldVersion: source.Version,
            newVersion: replacement.Version,
            changedBy: null,
            changeReason: reason);

        await tenantUow.Repository<TariffHistory>().AddAsync(history, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result<Guid>.Ok(replacement.Id);
    }
}
