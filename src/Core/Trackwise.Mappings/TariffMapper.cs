using Riok.Mapperly.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Mappings;

[Mapper]
public static partial class TariffMapper
{
    /// <summary>
    /// Full read model including rates. History is intentionally excluded here —
    /// pull TariffHistoryDto separately if/when a history endpoint needs it.
    /// </summary>
    [MapperIgnoreSource(nameof(Tariff.DomainEvents))]
    [MapperIgnoreSource(nameof(Tariff.History))]
    [MapperIgnoreSource(nameof(Tariff.ContainerType))]
    [MapperIgnoreSource(nameof(Tariff.Carrier))]
    [MapperIgnoreTarget(nameof(TariffDto.ContainerTypeCode))]
    [MapperIgnoreTarget(nameof(TariffDto.ContainerTypeName))]
    [MapperIgnoreTarget(nameof(TariffDto.CarrierCode))]
    [MapperIgnoreTarget(nameof(TariffDto.CarrierName))]
    [MapperIgnoreTarget(nameof(TariffDto.RateCount))]
    [MapperIgnoreTarget(nameof(TariffDto.LinkedRateCount))]
    [MapperIgnoreTarget(nameof(TariffDto.PureSellingRateCount))]
    [MapperIgnoreTarget(nameof(TariffDto.History))]
    private static partial TariffDto ToDtoCore(this Tariff entity);

    /// <summary>
    /// Container-type display values are passed in rather than read off
    /// <c>entity.ContainerType</c>: lazy loading makes that nav a query per row, and the type is
    /// soft-deletable, so the nav also returns null for one a steward retired - blanking the
    /// equipment on tariffs that were priced for it.
    /// </summary>
    public static TariffDto ToDto(
        this Tariff entity,
        ContainerTypeRef? containerType = null,
        CarrierRef? carrier = null)
    {
        var dto = entity.ToDtoCore();

        if (containerType is { } type)
        {
            dto.ContainerTypeCode = type.Code;
            dto.ContainerTypeName = type.Name;
        }

        if (carrier is { } c)
        {
            dto.CarrierCode = c.Code;
            dto.CarrierName = c.Name;
        }
        else if (entity.Carrier is { } navCarrier)
        {
            dto.CarrierCode = navCarrier.Code;
            dto.CarrierName = navCarrier.Name;
        }

        var isSell = entity.Direction == TariffDirection.Sell;
        dto.RateCount = dto.Rates.Count;
        dto.LinkedRateCount = isSell ? dto.Rates.Count(r => r.SourceTariffRateId.HasValue) : 0;
        dto.PureSellingRateCount = isSell ? dto.Rates.Count(r => !r.SourceTariffRateId.HasValue) : 0;

        return dto;
    }

    /// <summary>
    /// Trimmed projection for list/table views — no rates, no history.
    /// </summary>
    [MapperIgnoreSource(nameof(Tariff.DomainEvents))]
    [MapperIgnoreSource(nameof(Tariff.Rates))]
    [MapperIgnoreSource(nameof(Tariff.History))]
    [MapperIgnoreSource(nameof(Tariff.ContainerType))]
    [MapperIgnoreSource(nameof(Tariff.ContainerTypeId))]
    [MapperIgnoreSource(nameof(Tariff.Carrier))]
    [MapperIgnoreSource(nameof(Tariff.TruckType))]
    [MapperIgnoreSource(nameof(Tariff.TonnageClass))]
    public static partial TariffSummaryDto ToSummaryDto(this Tariff entity);

    public static partial List<TariffSummaryDto> ToSummaryDtoList(this IEnumerable<Tariff> entities);

    [MapperIgnoreSource(nameof(TariffRate.DomainEvents))]
    [MapperIgnoreSource(nameof(TariffRate.Tariff))]
    [MapperIgnoreSource(nameof(TariffRate.SourceTariffRate))]
    [MapperIgnoreSource(nameof(TariffRate.IsPureSellingCharge))]
    [MapperIgnoreSource(nameof(TariffRate.SourceCurrency))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceTariffId))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceTariffName))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceTariffVersion))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceTariffCurrency))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceTariffIsActive))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceContractRef))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceCarrierId))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceCarrierCode))]
    [MapperIgnoreTarget(nameof(TariffRateDto.SourceCarrierName))]
    [MapperIgnoreTarget(nameof(TariffRateDto.IsPureSellingCharge))]
    public static partial TariffRateDto ToDto(this TariffRate entity);

    public static partial List<TariffRateDto> ToDtoList(this IEnumerable<TariffRate> entities);

    [MapperIgnoreSource(nameof(TariffHistory.DomainEvents))]
    public static partial TariffHistoryDto ToDto(this TariffHistory entity);

    public static partial List<TariffHistoryDto> ToDtoList(this IEnumerable<TariffHistory> entities);

    /// <summary>
    /// Creates a new Tariff via the domain factory.
    /// CreatedById comes from the auth context, not the request body.
    /// </summary>
    public static Tariff ToEntity(this CreateTariffRequest request, Guid createdById)
    {
        return Tariff.Create(
            direction: request.Direction,
            mode: request.Mode,
            serviceLevel: request.ServiceLevel,
            name: request.Name,
            currency: request.Currency,
            originLane: request.OriginLane,
            destinationLane: request.DestinationLane,
            truckType: request.TruckType,
            tonnageClass: request.TonnageClass,
            containerTypeId: request.ContainerTypeId,
            carrierId: request.CarrierId,
            effectiveFrom: request.EffectiveFrom,
            contractRef: request.ContractRef,
            customerId: request.CustomerId,
            autoSyncWithSource: request.AutoSyncWithSource);
    }

    /// <summary>
    /// Applies an update request onto an existing Tariff via its domain method.
    /// </summary>
    public static void ApplyUpdate(this Tariff entity, UpdateTariffRequest request)
    {
        entity.UpdateDetails(
            mode: request.Mode,
            serviceLevel: request.ServiceLevel,
            name: request.Name,
            currency: request.Currency,
            effectiveFrom: request.EffectiveFrom,
            effectiveTo: request.EffectiveTo,
            isActive: request.IsActive,
            originLane: request.OriginLane,
            destinationLane: request.DestinationLane,
            truckType: request.TruckType,
            tonnageClass: request.TonnageClass,
            containerTypeId: request.ContainerTypeId,
            carrierId: request.CarrierId,
            customerId: request.CustomerId,
            contractRef: request.ContractRef);

        if (request.AutoSyncWithSource.HasValue && entity.Direction == TariffDirection.Sell)
        {
            entity.SetAutoSync(request.AutoSyncWithSource.Value);
        }
    }

    /// <summary>
    /// Adds a standalone rate or a carrier-linked rate onto an existing Tariff and returns the new rate's DTO.
    /// </summary>
    public static TariffRateDto AddRate(
        this Tariff entity,
        AddTariffRateRequest request,
        TariffRate? sourceCarrierRate = null,
        decimal fxRateToSellingCurrency = 1m)
    {
        TariffRate rate;

        if (sourceCarrierRate is not null)
        {
            decimal? manualOverride = request.MarkupType == MarkupType.None
                ? request.BaseAmount
                : null;

            rate = entity.AddLinkedRate(
                sourceCarrierRate: sourceCarrierRate,
                markupType: request.MarkupType,
                markupValue: request.MarkupValue ?? 0m,
                manualSellingAmount: manualOverride,
                minimum: request.Minimum,
                maximum: request.Maximum,
                autoSyncOverride: request.AutoSyncWithSource,
                fxRateToSellingCurrency: fxRateToSellingCurrency);
        }
        else
        {
            rate = entity.AddRate(
                chargeCodeId: request.ChargeCodeId,
                pricingModel: request.PricingModel,
                baseAmount: request.BaseAmount,
                unit: request.Unit,
                minimum: request.Minimum,
                maximum: request.Maximum,
                freeDays: request.FreeDays,
                rateAfterFreeDays: request.RateAfterFreeDays,
                percentage: request.Percentage,
                percentageBase: request.PercentageBase,
                breakpointJson: request.BreakpointJson);

            rate.BreakpointMode = request.BreakpointMode;
        }

        var dto = rate.ToDto();
        dto.IsPureSellingCharge = entity.Direction == TariffDirection.Sell && rate.SourceTariffRateId is null;
        return dto;
    }
}

public readonly record struct CarrierRef(string Code, string Name);
