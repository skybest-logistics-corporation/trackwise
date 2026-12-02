using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CopyTariff;

internal sealed class CopyTariffHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<CopyTariffCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CopyTariffCommand req, CancellationToken ct)
    {
        var source = await tenantUow.Repository<Tariff>()
            .Query()
            .Include(i => i.Rates)
                .ThenInclude(r => r.SourceTariffRate)
                    .ThenInclude(sr => sr!.Tariff)
            .Include(i => i.Rates)
                .ThenInclude(r => r.ChargeCode)
            .FirstOrDefaultAsync(i => i.Id == req.Id, ct);

        if (source is null)
        {
            return Result<Guid>.Fail($"Tariff with ID '{req.Id}' not found.");
        }

        var targetDirection = req.TargetDirection ?? source.Direction;

        // Disallow converting a Selling Tariff into a Buying Tariff
        if (source.Direction == TariffDirection.Sell && targetDirection == TariffDirection.Buy)
        {
            return Result<Guid>.Fail("Cannot convert a Selling tariff into a Carrier Buying tariff.");
        }

        var isBuyToSellConversion = source.Direction == TariffDirection.Buy && targetDirection == TariffDirection.Sell;

        if (isBuyToSellConversion && !source.IsActive)
        {
            return Result<Guid>.Fail($"Cannot create a linked Selling tariff from inactive Buying tariff '{source.Name}'.");
        }

        // Resolve CarrierId & CustomerId per target direction
        Guid? targetCarrierId = targetDirection == TariffDirection.Buy
            ? (req.CarrierId ?? source.CarrierId)
            : req.CarrierId; // Null on Sell tariffs unless explicitly set

        if (targetDirection == TariffDirection.Buy && !targetCarrierId.HasValue)
        {
            return Result<Guid>.Fail("A Buying tariff must specify a Carrier.");
        }

        if (targetCarrierId.HasValue)
        {
            var carrier = await tenantUow.Repository<Carrier>().GetByIdAsync(targetCarrierId.Value, ct);
            if (carrier is null)
                return Result<Guid>.Fail($"Carrier with ID '{targetCarrierId}' not found.");
            if (!carrier.IsActive)
                return Result<Guid>.Fail($"Carrier '{carrier.Name}' is inactive.");
        }

        Guid? targetCustomerId = targetDirection == TariffDirection.Sell
            ? (req.CustomerId ?? source.CustomerId)
            : null;

        if (targetCustomerId.HasValue &&
            await tenantUow.Repository<Customer>().GetByIdAsync(targetCustomerId.Value, ct) is null)
        {
            return Result<Guid>.Fail($"Customer with ID '{targetCustomerId}' not found.");
        }

        var targetCurrency = (!string.IsNullOrWhiteSpace(req.Currency) ? req.Currency : source.Currency)
            .Trim()
            .ToUpperInvariant();

        var fxRate = 1m;
        if (!string.Equals(source.Currency, targetCurrency, StringComparison.OrdinalIgnoreCase))
        {
            if (req.FxRate is not > 0m)
            {
                return Result<Guid>.Fail(
                    $"Source tariff is in {source.Currency} while target currency is {targetCurrency}. A positive FxRate is required.");
            }
            fxRate = req.FxRate.Value;
        }

        var trimmedName = req.Name.Trim();
        var effectiveFrom = req.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.Date);

        if (req.EffectiveTo.HasValue && req.EffectiveTo.Value < effectiveFrom)
        {
            return Result<Guid>.Fail("EffectiveTo must be on or after EffectiveFrom.");
        }

        // Aligned with TariffConfiguration unique index
        var duplicate = await tenantUow.Repository<Tariff>().Query()
            .AnyAsync(i => i.Direction == targetDirection &&
                           i.Name == trimmedName &&
                           i.Mode == source.Mode &&
                           i.ServiceLevel == source.ServiceLevel &&
                           i.CustomerId == targetCustomerId &&
                           i.CarrierId == targetCarrierId &&
                           i.IsActive, ct);

        if (duplicate)
        {
            return Result<Guid>.Fail(
                $"An active {targetDirection} tariff with name '{trimmedName}' already exists for this scope.");
        }

        var targetAutoSync = targetDirection == TariffDirection.Sell &&
                             (req.AutoSyncWithSource ?? (isBuyToSellConversion || source.AutoSyncWithSource));

        var replacement = Tariff.Create(
            direction: targetDirection,
            mode: source.Mode,
            serviceLevel: source.ServiceLevel,
            name: trimmedName,
            currency: targetCurrency,
            originLane: source.OriginLane,
            destinationLane: source.DestinationLane,
            truckType: source.TruckType,
            tonnageClass: source.TonnageClass,
            containerTypeId: source.ContainerTypeId,
            carrierId: targetCarrierId,
            effectiveFrom: effectiveFrom,
            contractRef: req.ContractRef?.Trim() ?? source.ContractRef,
            customerId: targetCustomerId,
            autoSyncWithSource: targetAutoSync);

        if (req.EffectiveTo.HasValue)
        {
            replacement.UpdateDetails(
                mode: null,
                serviceLevel: null,
                name: null,
                currency: null,
                effectiveFrom: null,
                effectiveTo: req.EffectiveTo,
                isActive: null,
                originLane: null,
                destinationLane: null,
                truckType: null,
                tonnageClass: null,
                containerTypeId: null,
                carrierId: null,
                customerId: null,
                contractRef: null);
        }

        await tenantUow.Repository<Tariff>().AddAsync(replacement, ct);

        var rateRepo = tenantUow.Repository<TariffRate>();

        foreach (var sourceRate in source.Rates)
        {
            TariffRate copiedRate;

            if (isBuyToSellConversion)
            {
                // Buy -> Sell: Link every Selling rate back to the source Carrier Buying rate
                decimal? manualSelling = req.DefaultMarkupType == MarkupType.None
                    ? sourceRate.BaseAmount * fxRate
                    : null;

                copiedRate = replacement.AddLinkedRate(
                    sourceCarrierRate: sourceRate,
                    markupType: req.DefaultMarkupType,
                    markupValue: req.DefaultMarkupValue ?? 0m,
                    manualSellingAmount: manualSelling,
                    minimum: sourceRate.Minimum.HasValue ? sourceRate.Minimum.Value * fxRate : null,
                    maximum: sourceRate.Maximum.HasValue ? sourceRate.Maximum.Value * fxRate : null,
                    autoSyncOverride: targetAutoSync,
                    fxRateToSellingCurrency: fxRate);
            }
            else
            {
                // Same-direction copy (Buy -> Buy or Sell -> Sell)
                copiedRate = replacement.CloneRate(sourceRate);

                // Apply currency conversion if copying into a different currency
                if (fxRate != 1m)
                {
                    copiedRate.BaseAmount = Math.Round(copiedRate.BaseAmount * fxRate, 4);
                    if (copiedRate.EstimatedBuyingAmount.HasValue)
                        copiedRate.EstimatedBuyingAmount = Math.Round(copiedRate.EstimatedBuyingAmount.Value * fxRate, 4);
                    if (copiedRate.Minimum.HasValue)
                        copiedRate.Minimum = Math.Round(copiedRate.Minimum.Value * fxRate, 2);
                    if (copiedRate.Maximum.HasValue)
                        copiedRate.Maximum = Math.Round(copiedRate.Maximum.Value * fxRate, 2);
                    if (copiedRate.RateAfterFreeDays.HasValue)
                        copiedRate.RateAfterFreeDays = Math.Round(copiedRate.RateAfterFreeDays.Value * fxRate, 4);
                    if (copiedRate.BuyingRateAfterFreeDays.HasValue)
                        copiedRate.BuyingRateAfterFreeDays = Math.Round(copiedRate.BuyingRateAfterFreeDays.Value * fxRate, 4);
                }

                // Respect explicit AutoSync override on Sell -> Sell copy, but never sync against an inactive carrier tariff
                if (targetDirection == TariffDirection.Sell && copiedRate.SourceTariffRateId.HasValue)
                {
                    bool carrierSourceStillActive = sourceRate.SourceTariffRate?.Tariff?.IsActive == true;
                    copiedRate.AutoSyncWithSource = carrierSourceStillActive &&
                                                    (req.AutoSyncWithSource ?? copiedRate.AutoSyncWithSource);
                }
            }

            await rateRepo.AddAsync(copiedRate, ct);
        }

        await tenantUow.SaveChangesAsync(ct);

        return Result<Guid>.Ok(replacement.Id);
    }
}
