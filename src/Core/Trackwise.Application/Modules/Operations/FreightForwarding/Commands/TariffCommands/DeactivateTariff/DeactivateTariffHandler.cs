using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.DeactivateTariff;

internal sealed class DeactivateTariffHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<DeactivateTariffCommand, Result>
{
    public async Task<Result> Handle(DeactivateTariffCommand req, CancellationToken ct)
    {
        var tariff = await tenantUow.Repository<Tariff>()
            .Query()
            .Include(i => i.Rates)
            .FirstOrDefaultAsync(i => i.Id == req.Id, ct);

        if (tariff is null)
        {
            return Result.Fail($"Tariff with ID '{req.Id}' not found.");
        }

        if (!tariff.IsActive)
        {
            return Result.Fail("Tariff is already inactive.");
        }

        if (req.EffectiveTo.HasValue && req.EffectiveTo.Value < tariff.EffectiveFrom)
        {
            return Result.Fail(
                $"EffectiveTo ({req.EffectiveTo.Value:yyyy-MM-dd}) cannot be earlier than EffectiveFrom ({tariff.EffectiveFrom:yyyy-MM-dd}).");
        }

        // Guard: check if active Selling Tariffs depend on rates from this Carrier Buying Tariff
        if (tariff.Direction == TariffDirection.Buy && tariff.Rates.Count > 0)
        {
            var buyRateIds = tariff.Rates.Select(r => r.Id).ToList();
            var rateRepo = tenantUow.Repository<TariffRate>();

            var dependentSellingRates = await rateRepo
                .Query()
                .Include(r => r.Tariff)
                .Where(r => r.SourceTariffRateId.HasValue &&
                            buyRateIds.Contains(r.SourceTariffRateId.Value) &&
                            r.Tariff != null &&
                            r.Tariff.IsActive &&
                            r.Tariff.Direction == TariffDirection.Sell)
                .ToListAsync(ct);

            if (dependentSellingRates.Count > 0)
            {
                if (!req.ForceDeactivate)
                {
                    var affectedNames = string.Join(", ", dependentSellingRates
                        .Select(r => r.Tariff!.Name)
                        .Distinct());

                    return Result.Fail(
                        $"Cannot deactivate buying tariff '{tariff.Name}' because its rates are linked to active selling tariff(s): {affectedNames}. " +
                        "Supersede this tariff instead, re-link those selling rates, or set ForceDeactivate to true.");
                }

                // Preserve SourceTariffRateId & EstimatedBuyingAmount for origin visibility, but stop future auto-sync
                foreach (var dependentRate in dependentSellingRates.Where(r => r.AutoSyncWithSource))
                {
                    dependentRate.AutoSyncWithSource = false;
                    rateRepo.Update(dependentRate);
                }
            }
        }

        var version = tariff.Version;
        tariff.Deactivate(req.EffectiveTo);
        tenantUow.Repository<Tariff>().Update(tariff);

        var reason = !string.IsNullOrWhiteSpace(req.Reason)
            ? req.Reason.Trim()
            : "Tariff deactivated";

        var history = TariffHistory.Create(
            tariffId: tariff.Id,
            oldVersion: version,
            newVersion: version,
            changedBy: null,
            changeReason: reason);

        await tenantUow.Repository<TariffHistory>().AddAsync(history, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
