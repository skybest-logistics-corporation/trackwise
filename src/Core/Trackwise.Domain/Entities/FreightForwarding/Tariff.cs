using System.Collections.ObjectModel;
using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Domain.Entities;

/// <summary>
/// Represents a versioned tariff for freight forwarding.
/// </summary>
public class Tariff : AuditableEntity, ITenantEntity
{
    public string Name { get; private set; } = default!;
    public TariffDirection Direction { get; private set; }        // Buy (Carrier) vs Sell (Customer)
    public FreightMode? Mode { get; private set; }
    public ServiceLevel ServiceLevel { get; private set; }

    // Required when Direction == Buy; null on multi-carrier Sell tariffs
    public Guid? CarrierId { get; private set; }
    public virtual Carrier? Carrier { get; private set; }

    public string? ContractRef { get; private set; }
    public Guid? CustomerId { get; private set; }
    public virtual Customer? Customer { get; private set; }

    public string? OriginLane { get; private set; }
    public string? DestinationLane { get; private set; }
    public Guid? ContainerTypeId { get; private set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public virtual ContainerType? ContainerType { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public int Version { get; private set; }
    public Guid? SupersedesTariffId { get; private set; }
    public string Currency { get; private set; } = default!;
    public bool IsActive { get; private set; }

    /// <summary>
    /// When true on a Sell tariff, linked rates automatically update when their source carrier rate changes.
    /// </summary>
    public bool AutoSyncWithSource { get; private set; }

    private readonly List<TariffRate> _rates = [];
    public virtual IReadOnlyCollection<TariffRate> Rates => new ReadOnlyCollection<TariffRate>(_rates);

    private readonly List<TariffHistory> _history = [];
    public virtual IReadOnlyCollection<TariffHistory> History => new ReadOnlyCollection<TariffHistory>(_history);

    /// <summary>
    /// Creates a new tariff.
    /// </summary>
    public static Tariff Create(
        TariffDirection direction,
        FreightMode? mode,
        ServiceLevel serviceLevel,
        string name,
        string currency,
        string? originLane,
        string? destinationLane,
        TruckType? truckType,
        TruckTonnageClass? tonnageClass,
        Guid? containerTypeId,
        Guid? carrierId,
        DateOnly effectiveFrom,
        string? contractRef,
        Guid? customerId = null,
        bool autoSyncWithSource = false)
    {
        if (direction == TariffDirection.Buy && !carrierId.HasValue)
            throw new InvalidOperationException("A Buying tariff must be associated with a Carrier.");

        var t = new Tariff
        {
            Direction = direction,
            Mode = mode,
            ServiceLevel = serviceLevel,
            Name = name,
            Currency = currency.ToUpperInvariant(),
            OriginLane = originLane,
            DestinationLane = destinationLane,
            TruckType = truckType,
            TonnageClass = tonnageClass,
            ContainerTypeId = containerTypeId,
            CarrierId = carrierId,
            ContractRef = contractRef,
            CustomerId = direction == TariffDirection.Sell ? customerId : null,
            EffectiveFrom = effectiveFrom,
            Version = 1,
            IsActive = true,
            AutoSyncWithSource = direction == TariffDirection.Sell && autoSyncWithSource
        };
        t.DomainEvents.Add(new TariffCreated(t.Id, name, direction, mode, serviceLevel));
        return t;
    }

    public static Tariff CreateSuperseding(Tariff source, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        var replacement = new Tariff
        {
            Name = source.Name,
            Direction = source.Direction,
            Mode = source.Mode,
            ServiceLevel = source.ServiceLevel,
            CarrierId = source.CarrierId,
            ContractRef = source.ContractRef,
            CustomerId = source.CustomerId,
            OriginLane = source.OriginLane,
            DestinationLane = source.DestinationLane,
            TruckType = source.TruckType,
            TonnageClass = source.TonnageClass,
            ContainerTypeId = source.ContainerTypeId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Version = source.Version + 1,
            SupersedesTariffId = source.Id,
            Currency = source.Currency,
            IsActive = true,
            AutoSyncWithSource = source.AutoSyncWithSource
        };

        replacement.DomainEvents.Add(new TariffCreated(replacement.Id, replacement.Name, replacement.Direction, replacement.Mode, replacement.ServiceLevel));
        replacement.DomainEvents.Add(new TariffSuperseded(source.Id, replacement.Id, replacement.Version));
        return replacement;
    }

    /// <summary>
    /// Adds a standalone rate (Buy tariff rate, or pure Sell charge with no carrier source).
    /// </summary>
    public TariffRate AddRate(
        Guid chargeCodeId,
        PricingModel pricingModel,
        decimal baseAmount,
        string unit,
        decimal? minimum = null,
        decimal? maximum = null,
        int? freeDays = null,
        decimal? rateAfterFreeDays = null,
        decimal? percentage = null,
        string? percentageBase = null,
        string? breakpointJson = null)
    {
        var rate = new TariffRate
        {
            TariffId = Id,
            Tariff = this,
            ChargeCodeId = chargeCodeId,
            PricingModel = pricingModel,
            BaseAmount = baseAmount,
            EstimatedBuyingAmount = null, // Pure selling charge or Buy tariff line
            Unit = unit,
            Minimum = minimum,
            Maximum = maximum,
            FreeDays = freeDays,
            RateAfterFreeDays = rateAfterFreeDays,
            Percentage = percentage,
            PercentageBase = percentageBase,
            BreakpointJson = breakpointJson,
            MarkupType = MarkupType.None
        };
        _rates.Add(rate);
        DomainEvents.Add(new TariffRateAdded(Id, chargeCodeId, pricingModel));
        return rate;
    }

    /// <summary>
    /// Adds a rate to a Selling Tariff linked to a Carrier Buying TariffRate.
    /// </summary>
    public TariffRate AddLinkedRate(
        TariffRate sourceCarrierRate,
        MarkupType markupType,
        decimal markupValue,
        decimal? manualSellingAmount = null,
        decimal? minimum = null,
        decimal? maximum = null,
        bool? autoSyncOverride = null,
        decimal fxRateToSellingCurrency = 1m)
    {
        if (Direction != TariffDirection.Sell)
            throw new InvalidOperationException("Linked carrier rates can only be added to Selling tariffs.");

        var rate = TariffRate.CreateFromCarrierSource(
            sellingTariffId: Id,
            sourceRate: sourceCarrierRate,
            markupType: markupType,
            markupValue: markupValue,
            manualSellingAmount: manualSellingAmount,
            minimum: minimum,
            maximum: maximum,
            autoSync: autoSyncOverride ?? AutoSyncWithSource,
            fxRateToSellingCurrency: fxRateToSellingCurrency);
        rate.Tariff = this;

        _rates.Add(rate);
        DomainEvents.Add(new TariffRateAdded(Id, rate.ChargeCodeId, rate.PricingModel));
        return rate;
    }

    public void SetAutoSync(bool enabled)
    {
        if (Direction != TariffDirection.Sell)
            throw new InvalidOperationException("AutoSync is only applicable to Selling tariffs.");

        AutoSyncWithSource = enabled;
        foreach (var rate in _rates.Where(r => r.SourceTariffRateId.HasValue))
        {
            rate.AutoSyncWithSource = enabled;
        }
        DomainEvents.Add(new TariffUpdated(Id, Name));
    }

    public void Deactivate(DateOnly? effectiveTo = null)
    {
        if (effectiveTo.HasValue && effectiveTo.Value < EffectiveFrom)
        {
            throw new InvalidOperationException(
                $"EffectiveTo ({effectiveTo.Value:yyyy-MM-dd}) cannot be earlier than EffectiveFrom ({EffectiveFrom:yyyy-MM-dd}).");
        }

        IsActive = false;
        AutoSyncWithSource = false;

        if (effectiveTo.HasValue)
        {
            EffectiveTo = effectiveTo.Value;
        }

        foreach (var rate in _rates.Where(r => r.AutoSyncWithSource))
        {
            rate.AutoSyncWithSource = false;
        }

        DomainEvents.Add(new TariffDeactivated(Id, EffectiveTo));
    }

    public void UpdateDetails(
    FreightMode? mode,
    ServiceLevel? serviceLevel,
    string? name,
    string? currency,
    DateOnly? effectiveFrom,
    DateOnly? effectiveTo,
    bool? isActive,
    string? originLane,
    string? destinationLane,
    TruckType? truckType,
    TruckTonnageClass? tonnageClass,
    Guid? containerTypeId,
    Guid? carrierId,
    Guid? customerId,
    string? contractRef)
    {
        if (mode.HasValue) Mode = mode.Value;
        if (serviceLevel.HasValue) ServiceLevel = serviceLevel.Value;
        if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
        if (!string.IsNullOrWhiteSpace(currency)) Currency = currency.Trim().ToUpperInvariant();
        if (effectiveFrom.HasValue) EffectiveFrom = effectiveFrom.Value;
        if (effectiveTo.HasValue) EffectiveTo = effectiveTo.Value;

        if (EffectiveTo.HasValue && EffectiveTo.Value < EffectiveFrom)
            throw new InvalidOperationException("EffectiveTo cannot be earlier than EffectiveFrom.");

        if (originLane is not null) OriginLane = string.IsNullOrWhiteSpace(originLane) ? null : originLane.Trim();
        if (destinationLane is not null) DestinationLane = string.IsNullOrWhiteSpace(destinationLane) ? null : destinationLane.Trim();
        if (contractRef is not null) ContractRef = string.IsNullOrWhiteSpace(contractRef) ? null : contractRef.Trim();

        if (truckType.HasValue) TruckType = truckType.Value;
        if (tonnageClass.HasValue) TonnageClass = tonnageClass.Value;
        if (containerTypeId.HasValue) ContainerTypeId = containerTypeId.Value;
        if (carrierId.HasValue) CarrierId = carrierId.Value;

        if (Direction == TariffDirection.Sell && customerId.HasValue)
        {
            CustomerId = customerId.Value;
        }

        if (isActive.HasValue && isActive.Value != IsActive)
        {
            if (!isActive.Value)
            {
                Deactivate(effectiveTo);
            }
            else
            {
                IsActive = true;
            }
        }

        DomainEvents.Add(new TariffUpdated(Id, Name));
    }

    /// <summary>
    /// Clones an existing rate onto a superseding tariff version, preserving carrier origin, markups, and sync settings.
    /// </summary>
    public TariffRate CloneRate(TariffRate sourceRate)
    {
        var cloned = new TariffRate
        {
            TariffId = Id,
            Tariff = this,
            ChargeCodeId = sourceRate.ChargeCodeId,
            SourceTariffRateId = Direction == TariffDirection.Sell ? sourceRate.SourceTariffRateId : null,
            AutoSyncWithSource = Direction == TariffDirection.Sell && sourceRate.AutoSyncWithSource,
            LastSyncedAt = sourceRate.LastSyncedAt,
            MarkupType = Direction == TariffDirection.Sell ? sourceRate.MarkupType : MarkupType.None,
            MarkupValue = Direction == TariffDirection.Sell ? sourceRate.MarkupValue : null,
            PricingModel = sourceRate.PricingModel,
            BaseAmount = sourceRate.BaseAmount,
            EstimatedBuyingAmount = Direction == TariffDirection.Sell ? sourceRate.EstimatedBuyingAmount : null,
            Unit = sourceRate.Unit,
            Minimum = sourceRate.Minimum,
            Maximum = sourceRate.Maximum,
            FreeDays = sourceRate.FreeDays,
            RateAfterFreeDays = sourceRate.RateAfterFreeDays,
            BuyingRateAfterFreeDays = Direction == TariffDirection.Sell ? sourceRate.BuyingRateAfterFreeDays : null,
            Percentage = sourceRate.Percentage,
            PercentageBase = sourceRate.PercentageBase,
            BreakpointJson = sourceRate.BreakpointJson,
            BreakpointMode = sourceRate.BreakpointMode
        };

        _rates.Add(cloned);
        return cloned;
    }

    public void RemoveRate(TariffRate rate)
    {
        if (!IsActive)
            throw new InvalidOperationException($"Cannot remove rates from inactive tariff '{Name}'.");

        _rates.Remove(rate);
        DomainEvents.Add(new TariffRateRemoved(Id, rate.Id, rate.ChargeCodeId));
    }

}

// Domain events
public record TariffCreated(Guid Id, string Name, TariffDirection Direction, FreightMode? Mode, ServiceLevel ServiceLevel) : IDomainEvent;
public record TariffUpdated(Guid Id, string Name) : IDomainEvent;
public record TariffSuperseded(Guid Id, Guid NewTariffId, int NewVersion) : IDomainEvent;
public record TariffDeactivated(Guid Id, DateOnly? EffectiveTo) : IDomainEvent;
public record TariffRateAdded(Guid TariffId, Guid ChargeCodeId, PricingModel PricingModel) : IDomainEvent;
public record TariffHistoryCreated(Guid Id, Guid TariffId, int OldVersion, int NewVersion) : IDomainEvent;

public record TariffRateRemoved(Guid TariffId, Guid RateId, Guid ChargeCodeId) : IDomainEvent;
