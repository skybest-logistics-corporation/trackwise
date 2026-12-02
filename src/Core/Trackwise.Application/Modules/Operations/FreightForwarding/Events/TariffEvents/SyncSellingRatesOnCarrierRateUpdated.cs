using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Events.TariffEvents;

internal sealed class SyncSellingRatesOnCarrierRateUpdated(
    ITenantUnitOfWork tenantUow,
    ILogger<SyncSellingRatesOnCarrierRateUpdated> logger)
    : IDomainEventHandler<CarrierTariffRateUpdated>
{
    public async Task Handle(CarrierTariffRateUpdated @event, CancellationToken ct)
    {
        var sourceRate = await tenantUow.Repository<TariffRate>()
            .Query()
            .Include(r => r.Tariff)
            .Include(r => r.ChargeCode)
            .FirstOrDefaultAsync(r => r.Id == @event.SourceTariffRateId, ct);

        if (sourceRate is null || sourceRate.Tariff is null || !sourceRate.Tariff.IsActive)
            return;

        var rateRepo = tenantUow.Repository<TariffRate>();

        var linkedSellingRates = await rateRepo
            .Query()
            .Include(r => r.Tariff)
            .Where(r => r.SourceTariffRateId == sourceRate.Id &&
                        r.AutoSyncWithSource &&
                        r.Tariff != null &&
                        r.Tariff.IsActive &&
                        r.Tariff.Direction == TariffDirection.Sell)
            .ToListAsync(ct);

        if (linkedSellingRates.Count == 0)
            return;

        var sourceCurrency = sourceRate.SourceCurrency;
        var syncedCount = 0;

        foreach (var sellingRate in linkedSellingRates)
        {
            var targetCurrency = sellingRate.Tariff!.Currency.Trim().ToUpperInvariant();

            if (!string.Equals(sourceCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning(
                    "Skipped auto-sync for Selling TariffRate '{SellingRateId}' on Tariff '{TariffId}': " +
                    "source currency '{SourceCurrency}' differs from target currency '{TargetCurrency}'.",
                    sellingRate.Id,
                    sellingRate.TariffId,
                    sourceCurrency,
                    targetCurrency);
                continue;
            }

            sellingRate.SyncFromSource(sourceRate, fxRate: 1m);
            rateRepo.Update(sellingRate);
            syncedCount++;
        }

        if (syncedCount > 0)
        {
            await tenantUow.SaveChangesAsync(ct);
            logger.LogInformation(
                "Auto-synced {SyncedCount} selling rate(s) from Carrier TariffRate '{SourceRateId}'.",
                syncedCount,
                sourceRate.Id);
        }
    }
}
