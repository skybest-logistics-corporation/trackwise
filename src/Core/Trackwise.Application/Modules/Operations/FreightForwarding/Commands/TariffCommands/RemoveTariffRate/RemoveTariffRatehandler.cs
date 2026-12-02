using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.RemoveTariffRate;

internal sealed class RemoveTariffRateHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<RemoveTariffRateCommand, Result>
{
    public async Task<Result> Handle(RemoveTariffRateCommand req, CancellationToken ct)
    {
        var tariffRateRepo = tenantUow.Repository<TariffRate>();

        // 1. Load the rate with its parent Tariff
        var query = tariffRateRepo
            .Query()
            .Include(tr => tr.Tariff)
            .Where(tr => tr.Id == req.RateId);

        if (req.TariffId.HasValue)
        {
            query = query.Where(tr => tr.TariffId == req.TariffId.Value);
        }

        var tariffRate = await query.FirstOrDefaultAsync(ct);

        if (tariffRate is null || tariffRate.Tariff is null)
        {
            return Result.Fail($"Tariff rate with ID '{req.RateId}' was not found.");
        }

        if (!tariffRate.Tariff.IsActive)
        {
            return Result.Fail($"Cannot remove rates from inactive or superseded tariff '{tariffRate.Tariff.Name}'.");
        }

        // 2. Guard against QuotationLine references
        var isUsedInQuotationLines = await tenantUow.Repository<QuotationLine>()
            .Query()
            .AnyAsync(ql => ql.TariffRateId == req.RateId, ct);

        if (isUsedInQuotationLines)
        {
            return Result.Fail("Cannot delete this tariff rate because it is referenced by one or more quotation lines.");
        }

        // 3. If removing a Carrier Buying Rate, check linked Selling TariffRates
        if (tariffRate.Tariff.Direction == TariffDirection.Buy)
        {
            var dependentSellingRates = await tariffRateRepo
                .Query()
                .Include(r => r.Tariff)
                .Where(r => r.SourceTariffRateId == req.RateId)
                .ToListAsync(ct);

            if (dependentSellingRates.Count > 0)
            {
                var activeSellingTariffNames = dependentSellingRates
                    .Where(r => r.Tariff is { IsActive: true })
                    .Select(r => r.Tariff!.Name)
                    .Distinct()
                    .ToList();

                if (activeSellingTariffNames.Count > 0 && !req.ForceUnlinkDependents)
                {
                    var names = string.Join(", ", activeSellingTariffNames);
                    return Result.Fail(
                        $"Cannot delete this carrier rate because it is linked to active selling tariff(s): {names}. " +
                        "Unlink those selling rates first or set ForceUnlinkDependents to true.");
                }

                // Cleanly detach dependent selling rates so AutoSync/Markup metadata isn't left dangling
                foreach (var dependent in dependentSellingRates)
                {
                    dependent.DetachCarrierSource();
                    tariffRateRepo.Update(dependent);
                }
            }
        }

        // 4. Emit domain event on parent Tariff and delete rate
        tariffRate.Tariff.RemoveRate(tariffRate);
        tariffRateRepo.Delete(tariffRate);

        await tenantUow.SaveChangesAsync(ct);

        return Result.Ok();
    }
}
