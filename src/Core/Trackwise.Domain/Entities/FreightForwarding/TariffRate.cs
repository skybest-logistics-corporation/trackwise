using System.Text.Json;
using System.Text.Json.Serialization;
using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Domain.Primitives.ValueObjects;

namespace Trackwise.Domain.Entities;

/// <summary>
/// Represents an individual rate definition within a tariff.
/// </summary>
public class TariffRate : AuditableEntity, ITenantEntity
{
    public Guid TariffId { get; set; }
    public virtual Tariff? Tariff { get; set; }
    public Guid ChargeCodeId { get; set; }
    public virtual ChargeCode? ChargeCode { get; set; }

    // --- Carrier Origin & Auto-Sync Fields ---
    /// <summary>
    /// Null = pure selling charge (no buying cost) or this rate IS a buying rate.
    /// Populated = links this selling rate to a specific carrier buying rate.
    /// </summary>
    public Guid? SourceTariffRateId { get; set; }
    public virtual TariffRate? SourceTariffRate { get; set; }

    public bool AutoSyncWithSource { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
    public MarkupType MarkupType { get; set; } = MarkupType.None;
    public decimal? MarkupValue { get; set; }

    public PricingModel PricingModel { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal? EstimatedBuyingAmount { get; set; }

    public string Unit { get; set; } = string.Empty;
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }

    // Demurrage / Detention / Storage dwell rules
    public int? FreeDays { get; set; }
    public decimal? RateAfterFreeDays { get; set; }
    public decimal? BuyingRateAfterFreeDays { get; set; }

    public decimal? Percentage { get; set; }
    public string? PercentageBase { get; set; }
    public string? BreakpointJson { get; set; }
    public BreakpointMode BreakpointMode { get; set; } = BreakpointMode.AllUnits;

    public bool IsPureSellingCharge => Tariff?.Direction == TariffDirection.Sell && SourceTariffRateId == null;

    public string SourceCurrency =>
        (Tariff?.Currency ?? "PHP").Trim().ToUpperInvariant();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Factory method to construct a Selling TariffRate from a Carrier Buying TariffRate.
    /// </summary>
    public static TariffRate CreateFromCarrierSource(
        Guid sellingTariffId,
        TariffRate sourceRate,
        MarkupType markupType,
        decimal markupValue,
        decimal? manualSellingAmount = null,
        decimal? minimum = null,
        decimal? maximum = null,
        bool autoSync = true,
        decimal fxRateToSellingCurrency = 1m)
    {
        var rate = new TariffRate
        {
            TariffId = sellingTariffId,
            ChargeCodeId = sourceRate.ChargeCodeId,
            SourceTariffRateId = sourceRate.Id,
            AutoSyncWithSource = autoSync,
            MarkupType = markupType,
            MarkupValue = markupValue,
            PricingModel = sourceRate.PricingModel,
            Unit = sourceRate.Unit,
            Minimum = minimum ?? sourceRate.Minimum,
            Maximum = maximum ?? sourceRate.Maximum,
            FreeDays = sourceRate.FreeDays,
            Percentage = sourceRate.Percentage,
            PercentageBase = sourceRate.PercentageBase,
            BreakpointMode = sourceRate.BreakpointMode
        };

        rate.SyncFromSource(sourceRate, fxRateToSellingCurrency, manualSellingAmount);
        return rate;
    }

    /// <summary>
    /// Updates buying cost snapshot and recalculates selling price using the configured Markup rule.
    /// </summary>
    public void SyncFromSource(TariffRate sourceRate, decimal fxRate = 1m, decimal? manualSellingOverride = null)
    {
        SourceTariffRateId = sourceRate.Id;
        var convertedBuyBase = sourceRate.BaseAmount * fxRate;
        EstimatedBuyingAmount = convertedBuyBase;

        BaseAmount = manualSellingOverride ?? ApplyMarkup(convertedBuyBase);

        if (sourceRate.FreeDays.HasValue)
        {
            FreeDays = sourceRate.FreeDays;
            var convertedDwellBuy = (sourceRate.RateAfterFreeDays ?? sourceRate.BaseAmount) * fxRate;
            BuyingRateAfterFreeDays = convertedDwellBuy;
            RateAfterFreeDays = manualSellingOverride ?? ApplyMarkup(convertedDwellBuy);
        }

        if (!string.IsNullOrWhiteSpace(sourceRate.BreakpointJson))
        {
            var sourceTiers = ParseBreakpointTiers(sourceRate.BreakpointJson) ?? [];
            var syncedTiers = sourceTiers.Select(t =>
            {
                var buy = t.Rate * fxRate;
                return new BreakpointTier
                {
                    Min = t.Min,
                    Max = t.Max,
                    BuyingRate = buy,
                    Rate = MarkupType == MarkupType.None ? t.Rate : ApplyMarkup(buy)
                };
            }).ToList();

            BreakpointJson = JsonSerializer.Serialize(syncedTiers, JsonOptions);
        }

        LastSyncedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Detaches this selling rate from its deleted carrier source while keeping the last known selling price.
    /// </summary>
    public void DetachCarrierSource()
    {
        SourceTariffRateId = null;
        SourceTariffRate = null;
        AutoSyncWithSource = false;
        MarkupType = MarkupType.None;
        MarkupValue = null;
        EstimatedBuyingAmount = null;
        BuyingRateAfterFreeDays = null;
    }

    private decimal ApplyMarkup(decimal buyingCost)
    {
        var val = MarkupValue ?? 0m;
        return MarkupType switch
        {
            MarkupType.FixedAmount => buyingCost + val,
            MarkupType.Percentage => Math.Round(buyingCost * (1m + (val / 100m)), 4),
            MarkupType.None => BaseAmount, // Keep existing manual selling price
            _ => buyingCost
        };
    }

    /// <summary>
    /// Calculates the Selling Money amount (existing signature preserved for backward compatibility).
    /// </summary>
    public Money Apply(
        decimal quantity,
        decimal? fxRate = null,
        decimal? valuationBase = null,
        string? targetCurrency = null)
    {
        return CalculateSide(
            isBuying: false,
            quantity: quantity,
            fxRate: fxRate,
            valuationBase: valuationBase,
            targetCurrency: targetCurrency);
    }

    /// <summary>
    /// Calculates the Estimated Buying Money amount using the same currency, dwell, and breakpoint rules.
    /// </summary>
    /// <summary>
    /// Calculates the Estimated Buying Money amount directly from EstimatedBuyingAmount (or Breakpoint buying tiers).
    /// </summary>
    public Money ApplyBuying(
        decimal quantity,
        decimal? fxRate = null,
        string? targetCurrency = null)
    {
        return CalculateSide(
            isBuying: true,
            quantity: quantity,
            fxRate: fxRate,
            valuationBase: null,
            targetCurrency: targetCurrency);
    }

    /// <summary>
    /// Evaluates both Selling and Estimated Buying amounts in one call for Quotation line generation.
    /// </summary>
    public (Money Selling, Money EstimatedBuying) ApplyBoth(
        decimal quantity,
        decimal? fxRate = null,
        decimal? valuationBase = null,
        string? targetCurrency = null)
    {
        var selling = Apply(quantity, fxRate, valuationBase, targetCurrency);
        var buying = ApplyBuying(quantity, fxRate, targetCurrency);
        return (selling, buying);
    }

    private Money CalculateSide(
        bool isBuying,
        decimal quantity,
        decimal? fxRate,
        decimal? valuationBase,
        string? targetCurrency)
    {
        var sourceCurrency = SourceCurrency;
        var currency = string.IsNullOrWhiteSpace(targetCurrency)
            ? sourceCurrency
            : targetCurrency.Trim().ToUpperInvariant();

        decimal factor;
        if (!string.Equals(sourceCurrency, currency, StringComparison.Ordinal))
        {
            if (fxRate is not > 0m)
                throw new InvalidOperationException(
                    $"Rate '{ChargeCode?.Code ?? Id.ToString()}' is in {sourceCurrency} but the target is {currency}; a positive fxRate is required.");
            factor = fxRate.Value;
        }
        else
        {
            factor = 1m;
        }

        var rawBase = isBuying ? (EstimatedBuyingAmount ?? 0m) : BaseAmount;

        // If calculating Buying and no buying rate/tiers are configured, return 0 without applying Selling Min/Max clamps.
        if (isBuying && EstimatedBuyingAmount is null && string.IsNullOrWhiteSpace(BreakpointJson))
        {
            return new Money { Amount = 0m, Currency = currency };
        }

        var unitRate = isBuying ? rawBase : (valuationBase ?? rawBase);

        decimal amount = PricingModel switch
        {
            PricingModel.Flat => unitRate * factor,
            PricingModel.PerUnit => CalculatePerUnit(isBuying, quantity, unitRate, rawBase) * factor,
            PricingModel.Breakpoint => CalculateBreakpoint(isBuying, quantity, unitRate, rawBase) * factor,
            PricingModel.Percentage => CalculatePercentage(valuationBase * quantity),
            _ => rawBase * factor
        };

        // Min/Max clamps apply to Selling; for Buying, only clamp if a non-zero buying cost exists.
        if (!isBuying || amount > 0m)
        {
            if (Minimum.HasValue && !isBuying) amount = Math.Max(amount, Minimum.Value * factor);
            if (Maximum.HasValue && !isBuying) amount = Math.Min(amount, Maximum.Value * factor);
        }

        return new Money { Amount = amount, Currency = currency };
    }

    private decimal CalculatePerUnit(bool isBuying, decimal quantity, decimal unitRate, decimal fallbackBase)
    {
        if (FreeDays.HasValue)
        {
            var billable = Math.Max(0m, quantity - FreeDays.Value);
            var dwellRate = isBuying
                ? (BuyingRateAfterFreeDays ?? fallbackBase)
                : (RateAfterFreeDays ?? fallbackBase);

            return billable * dwellRate;
        }

        return unitRate * quantity;
    }

    private decimal CalculateBreakpoint(bool isBuying, decimal quantity, decimal unitRate, decimal fallbackBase)
    {
        if (string.IsNullOrWhiteSpace(BreakpointJson))
            return unitRate * quantity;

        List<BreakpointTier>? parsed;
        try
        {
            parsed = ParseBreakpointTiers(BreakpointJson);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Rate '{ChargeCode?.Code ?? Id.ToString()}' has invalid BreakpointJson.", ex);
        }

        if (parsed is null || parsed.Count == 0)
            return unitRate * quantity;

        var tiers = parsed.OrderBy(t => t.Min).ToList();

        return BreakpointMode == BreakpointMode.Incremental
            ? PriceIncremental(isBuying, tiers, quantity)
            : PriceAllUnits(isBuying, tiers, quantity, fallbackBase);
    }

    private static decimal PriceAllUnits(bool isBuying, List<BreakpointTier> tiers, decimal quantity, decimal fallbackBase)
    {
        var matched = tiers.LastOrDefault(t => t.Min <= quantity);
        if (matched is null)
            return fallbackBase * quantity;

        var tierRate = isBuying ? (matched.BuyingRate ?? 0m) : matched.Rate;
        return tierRate * quantity;
    }

    private static decimal PriceIncremental(bool isBuying, List<BreakpointTier> tiers, decimal quantity)
    {
        decimal total = 0m;

        for (var i = 0; i < tiers.Count; i++)
        {
            var lower = i == 0 ? 0m : tiers[i].Min;
            var upper = i + 1 < tiers.Count ? tiers[i + 1].Min : decimal.MaxValue;

            var units = Math.Max(0m, Math.Min(quantity, upper) - lower);
            var tierRate = isBuying ? (tiers[i].BuyingRate ?? 0m) : tiers[i].Rate;
            total += units * tierRate;
        }

        return total;
    }

    /// <summary>
    /// Updates a standalone Buying rate or a pure Selling charge.
    /// </summary>
    public void UpdateStandalone(
        Guid? chargeCodeId,
        PricingModel pricingModel,
        decimal baseAmount,
        string unit,
        decimal? minimum,
        decimal? maximum,
        int? freeDays,
        decimal? rateAfterFreeDays,
        decimal? percentage,
        string? percentageBase,
        string? breakpointJson,
        BreakpointMode breakpointMode)
    {
        if (chargeCodeId.HasValue) ChargeCodeId = chargeCodeId.Value;

        SourceTariffRateId = null;
        SourceTariffRate = null;
        EstimatedBuyingAmount = null;
        BuyingRateAfterFreeDays = null;
        AutoSyncWithSource = false;
        LastSyncedAt = null;
        MarkupType = MarkupType.None;
        MarkupValue = null;

        PricingModel = pricingModel;
        BaseAmount = baseAmount;
        Unit = unit.Trim();
        Minimum = minimum;
        Maximum = maximum;
        FreeDays = freeDays;
        RateAfterFreeDays = rateAfterFreeDays;
        Percentage = percentage;
        PercentageBase = string.IsNullOrWhiteSpace(percentageBase) ? null : percentageBase.Trim();
        BreakpointJson = string.IsNullOrWhiteSpace(breakpointJson) ? null : breakpointJson;
        BreakpointMode = breakpointMode;

        if (Tariff?.Direction == TariffDirection.Buy)
        {
            DomainEvents.Add(new CarrierTariffRateUpdated(Id, TariffId, ChargeCodeId));
        }
    }

    /// <summary>
    /// Updates markup, caps, auto-sync, or switches the linked Carrier Buying rate on a Selling rate.
    /// </summary>
    public void UpdateLinked(
        TariffRate sourceRate,
        MarkupType markupType,
        decimal? markupValue,
        decimal? manualSellingOverride,
        decimal? minimum,
        decimal? maximum,
        bool autoSync,
        decimal fxRate = 1m)
    {
        ChargeCodeId = sourceRate.ChargeCodeId;
        PricingModel = sourceRate.PricingModel;
        Unit = sourceRate.Unit;
        Minimum = minimum;
        Maximum = maximum;
        Percentage = sourceRate.Percentage;
        PercentageBase = sourceRate.PercentageBase;
        BreakpointMode = sourceRate.BreakpointMode;

        AutoSyncWithSource = autoSync;
        MarkupType = markupType;
        MarkupValue = markupType == MarkupType.None ? null : markupValue;

        SyncFromSource(sourceRate, fxRate, manualSellingOverride);
    }

    private decimal CalculatePercentage(decimal? valuationBase)
    {
        if (valuationBase is null)
            return 0m;

        return valuationBase.Value * ((Percentage ?? 0m) / 100m);
    }

    private static List<BreakpointTier>? ParseBreakpointTiers(string json)
    {
        var trimmed = json.Trim();

        if (trimmed.StartsWith('['))
            return JsonSerializer.Deserialize<List<BreakpointTier>>(trimmed, JsonOptions);

        return JsonSerializer.Deserialize<BreakpointPayload>(trimmed, JsonOptions)?.Tiers;
    }
}

public record CarrierTariffRateUpdated(Guid SourceTariffRateId, Guid CarrierTariffId, Guid ChargeCodeId) : IDomainEvent;

public class BreakpointPayload
{
    [JsonPropertyName("tiers")]
    public List<BreakpointTier> Tiers { get; set; } = new();
}

public class BreakpointTier
{
    [JsonPropertyName("min")]
    public decimal Min { get; set; }

    /// <summary>Informational. Pricing uses Min boundaries only.</summary>
    [JsonPropertyName("max")]
    public decimal? Max { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    /// <summary>Optional estimated buying rate for this weight/volume bracket.</summary>
    [JsonPropertyName("buyingRate")]
    public decimal? BuyingRate { get; set; }
}
