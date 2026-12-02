using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.AddTariffRate;

internal sealed class AddTariffRateHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<AddTariffRateCommand, Result<TariffRateDto>>
{
    public async Task<Result<TariffRateDto>> Handle(AddTariffRateCommand req, CancellationToken ct)
    {
        var tariff = await tenantUow.Repository<Tariff>()
            .Query()
            .Include(t => t.Rates)
            .FirstOrDefaultAsync(i => i.Id == req.TariffId, ct);

        if (tariff is null)
            return Result<TariffRateDto>.Fail($"Tariff with ID '{req.TariffId}' not found.");

        if (!tariff.IsActive)
            return Result<TariffRateDto>.Fail($"Cannot add rates to inactive tariff '{tariff.Name}'.");

        TariffRate rate;
        ChargeCode chargeCode;
        TariffRate? sourceRate = null;

        if (req.SourceTariffRateId.HasValue)
        {
            if (tariff.Direction != TariffDirection.Sell)
            {
                return Result<TariffRateDto>.Fail("Only Selling tariffs can link to a Carrier Buying tariff rate.");
            }

            sourceRate = await tenantUow.Repository<TariffRate>()
                .Query()
                .Include(r => r.ChargeCode)
                .Include(r => r.Tariff)
                    .ThenInclude(t => t!.Carrier)
                .FirstOrDefaultAsync(r => r.Id == req.SourceTariffRateId.Value, ct);

            if (sourceRate is null || sourceRate.Tariff is null)
                return Result<TariffRateDto>.Fail($"Source tariff rate with ID '{req.SourceTariffRateId}' not found.");

            if (sourceRate.Tariff.Direction != TariffDirection.Buy)
                return Result<TariffRateDto>.Fail("Source rate must belong to a Carrier Buying tariff.");

            if (!sourceRate.Tariff.IsActive)
                return Result<TariffRateDto>.Fail($"Source buying tariff '{sourceRate.Tariff.Name}' is inactive.");

            if (sourceRate.ChargeCode is null || !sourceRate.ChargeCode.IsActive)
                return Result<TariffRateDto>.Fail("The charge code on the source rate is inactive or missing.");

            chargeCode = sourceRate.ChargeCode;

            // Validate FX rate when Buying currency differs from Selling currency
            var sourceCurrency = sourceRate.SourceCurrency;
            var targetCurrency = tariff.Currency.Trim().ToUpperInvariant();
            var fxRate = 1m;

            if (!string.Equals(sourceCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase))
            {
                if (req.FxRate is not > 0m)
                {
                    return Result<TariffRateDto>.Fail(
                        $"Source carrier rate is in {sourceCurrency} while selling tariff is in {targetCurrency}. A positive FxRate is required.");
                }
                fxRate = req.FxRate.Value;
            }

            decimal? manualOverride = req.MarkupType == MarkupType.None ? req.BaseAmount : null;

            rate = tariff.AddLinkedRate(
                sourceCarrierRate: sourceRate,
                markupType: req.MarkupType,
                markupValue: req.MarkupValue ?? 0m,
                manualSellingAmount: manualOverride,
                minimum: req.Minimum,
                maximum: req.Maximum,
                autoSyncOverride: req.AutoSyncWithSource,
                fxRateToSellingCurrency: fxRate);
        }
        else
        {
            // Standalone Rate: Carrier Buying Rate OR Pure Selling Charge (no buying cost)
            if (!req.ChargeCodeId.HasValue)
                return Result<TariffRateDto>.Fail("ChargeCodeId is required when SourceTariffRateId is not provided.");

            var foundChargeCode = await tenantUow.Repository<ChargeCode>()
                .Query()
                .FirstOrDefaultAsync(i => i.Id == req.ChargeCodeId.Value && i.IsActive, ct);

            if (foundChargeCode is null)
                return Result<TariffRateDto>.Fail($"Active charge code with ID '{req.ChargeCodeId}' not found.");

            chargeCode = foundChargeCode;

            rate = tariff.AddRate(
                chargeCodeId: chargeCode.Id,
                pricingModel: req.PricingModel,
                baseAmount: req.BaseAmount,
                unit: (req.Unit ?? chargeCode.DefaultUnit).Trim(),
                minimum: req.Minimum,
                maximum: req.Maximum,
                freeDays: req.FreeDays,
                rateAfterFreeDays: req.RateAfterFreeDays,
                percentage: req.Percentage,
                percentageBase: req.PercentageBase?.Trim(),
                breakpointJson: req.BreakpointJson);

            rate.BreakpointMode = req.BreakpointMode;
        }

        await tenantUow.Repository<TariffRate>().AddAsync(rate, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result<TariffRateDto>.Ok(new TariffRateDto
        {
            Id = rate.Id,
            TariffId = rate.TariffId,
            ChargeCodeId = rate.ChargeCodeId,
            ChargeCode = new ChargeCodeDto
            {
                Id = chargeCode.Id,
                Code = chargeCode.Code,
                Name = chargeCode.Name,
                Category = chargeCode.Category,
                DefaultUnit = chargeCode.DefaultUnit,
                IsActive = chargeCode.IsActive
            },
            SourceTariffRateId = rate.SourceTariffRateId,
            SourceTariffId = sourceRate?.TariffId,
            SourceTariffName = sourceRate?.Tariff?.Name,
            SourceCarrierId = sourceRate?.Tariff?.CarrierId,
            SourceCarrierName = sourceRate?.Tariff?.Carrier?.Name,
            IsPureSellingCharge = tariff.Direction == TariffDirection.Sell && rate.SourceTariffRateId is null,
            AutoSyncWithSource = rate.AutoSyncWithSource,
            LastSyncedAt = rate.LastSyncedAt,
            MarkupType = rate.MarkupType,
            MarkupValue = rate.MarkupValue,
            PricingModel = rate.PricingModel,
            EstimatedBuyingAmount = rate.EstimatedBuyingAmount,
            BaseAmount = rate.BaseAmount,
            Unit = rate.Unit,
            Minimum = rate.Minimum,
            Maximum = rate.Maximum,
            FreeDays = rate.FreeDays,
            RateAfterFreeDays = rate.RateAfterFreeDays,
            BuyingRateAfterFreeDays = rate.BuyingRateAfterFreeDays,
            Percentage = rate.Percentage,
            PercentageBase = rate.PercentageBase,
            BreakpointJson = rate.BreakpointJson,
            BreakpointMode = rate.BreakpointMode
        });
    }
}
