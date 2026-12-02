using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.AddTariffRate;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.UpdateTariffRate;

internal sealed class UpdateTariffRateHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<UpdateTariffRateCommand, Result<TariffRateDto>>
{
    public async Task<Result<TariffRateDto>> Handle(UpdateTariffRateCommand req, CancellationToken ct)
    {
        var rate = await tenantUow.Repository<TariffRate>()
            .Query()
            .Include(r => r.Tariff)
            .Include(r => r.ChargeCode)
            .FirstOrDefaultAsync(r => r.Id == req.RateId && r.TariffId == req.TariffId, ct);

        if (rate is null || rate.Tariff is null)
        {
            return Result<TariffRateDto>.Fail(
                $"Tariff rate '{req.RateId}' on tariff '{req.TariffId}' not found.");
        }

        var tariff = rate.Tariff;

        if (!tariff.IsActive)
        {
            return Result<TariffRateDto>.Fail($"Cannot modify rates on inactive tariff '{tariff.Name}'.");
        }

        // Determine effective SourceTariffRateId after applying Link / Switch / Unlink intent
        Guid? effectiveSourceRateId = req.UnlinkSource
            ? null
            : (req.SourceTariffRateId ?? rate.SourceTariffRateId);

        ChargeCode chargeCode;
        TariffRate? sourceRate = null;

        if (effectiveSourceRateId.HasValue)
        {
            if (tariff.Direction != TariffDirection.Sell)
            {
                return Result<TariffRateDto>.Fail("Only Selling tariffs can link to a Carrier Buying tariff rate.");
            }

            if (effectiveSourceRateId.Value == rate.Id)
            {
                return Result<TariffRateDto>.Fail("A tariff rate cannot reference itself as a source rate.");
            }

            sourceRate = await tenantUow.Repository<TariffRate>()
                .Query()
                .Include(r => r.ChargeCode)
                .Include(r => r.Tariff)
                    .ThenInclude(t => t!.Carrier)
                .FirstOrDefaultAsync(r => r.Id == effectiveSourceRateId.Value, ct);

            if (sourceRate is null || sourceRate.Tariff is null)
            {
                return Result<TariffRateDto>.Fail($"Source tariff rate with ID '{effectiveSourceRateId}' not found.");
            }

            if (sourceRate.Tariff.Direction != TariffDirection.Buy)
            {
                return Result<TariffRateDto>.Fail("Source rate must belong to a Carrier Buying tariff.");
            }

            if (!sourceRate.Tariff.IsActive)
            {
                return Result<TariffRateDto>.Fail($"Source buying tariff '{sourceRate.Tariff.Name}' is inactive.");
            }

            if (sourceRate.ChargeCode is null || !sourceRate.ChargeCode.IsActive)
            {
                return Result<TariffRateDto>.Fail("The charge code on the source rate is inactive or missing.");
            }

            chargeCode = sourceRate.ChargeCode;

            // Validate FX conversion if currencies differ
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
            bool autoSync = req.AutoSyncWithSource ?? rate.AutoSyncWithSource;

            rate.UpdateLinked(
                sourceRate: sourceRate,
                markupType: req.MarkupType,
                markupValue: req.MarkupValue,
                manualSellingOverride: manualOverride,
                minimum: req.Minimum,
                maximum: req.Maximum,
                autoSync: autoSync,
                fxRate: fxRate);
        }
        else
        {
            // Standalone Update (Carrier Buying Rate OR Pure Selling Charge)
            var targetChargeCodeId = req.ChargeCodeId ?? rate.ChargeCodeId;

            if (targetChargeCodeId != rate.ChargeCodeId || rate.ChargeCode is null)
            {
                var foundChargeCode = await tenantUow.Repository<ChargeCode>()
                    .Query()
                    .FirstOrDefaultAsync(c => c.Id == targetChargeCodeId && c.IsActive, ct);

                if (foundChargeCode is null)
                {
                    return Result<TariffRateDto>.Fail($"Active charge code with ID '{targetChargeCodeId}' not found.");
                }
                chargeCode = foundChargeCode;
            }
            else
            {
                if (!rate.ChargeCode.IsActive)
                {
                    return Result<TariffRateDto>.Fail($"Charge code '{rate.ChargeCode.Code}' is inactive.");
                }
                chargeCode = rate.ChargeCode;
            }

            var resolvedUnit = !string.IsNullOrWhiteSpace(req.Unit)
                ? req.Unit
                : (!string.IsNullOrWhiteSpace(rate.Unit) ? rate.Unit : chargeCode.DefaultUnit);

            rate.UpdateStandalone(
                chargeCodeId: chargeCode.Id,
                pricingModel: req.PricingModel,
                baseAmount: req.BaseAmount,
                unit: resolvedUnit,
                minimum: req.Minimum,
                maximum: req.Maximum,
                freeDays: req.FreeDays,
                rateAfterFreeDays: req.RateAfterFreeDays,
                percentage: req.Percentage,
                percentageBase: req.PercentageBase,
                breakpointJson: req.BreakpointJson,
                breakpointMode: req.BreakpointMode);
        }

        tenantUow.Repository<TariffRate>().Update(rate);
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
