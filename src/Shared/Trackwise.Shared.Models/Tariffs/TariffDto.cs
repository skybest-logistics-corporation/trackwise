using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Shared.Models;

/// <summary>
/// Read model for a Tariff, including its rates.
/// </summary>
public class TariffDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public TariffDirection Direction { get; set; }
    public FreightMode? Mode { get; set; }
    public ServiceLevel ServiceLevel { get; set; }

    public Guid? CarrierId { get; set; }
    public string? CarrierCode { get; set; }
    public string? CarrierName { get; set; }

    public string? ContractRef { get; set; }
    public Guid? CustomerId { get; set; }
    public string? CustomerName { get; set; }

    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public Guid? ContainerTypeId { get; set; }
    public string? ContainerTypeCode { get; set; }
    public string? ContainerTypeName { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Version { get; set; }
    public Guid? SupersedesTariffId { get; set; }
    public string Currency { get; set; } = default!;
    public bool IsActive { get; set; }
    public bool AutoSyncWithSource { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Summary counts for list view
    public int RateCount { get; set; }
    public int LinkedRateCount { get; set; }
    public int PureSellingRateCount { get; set; }

    public List<TariffRateDto> Rates { get; set; } = [];
    public List<TariffHistoryDto> History { get; set; } = [];
}

/// <summary>
/// Lightweight version of TariffDto for list/table views (no rates/history).
/// </summary>
public class TariffSummaryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public TariffDirection Direction { get; set; }
    public FreightMode Mode { get; set; }
    public ServiceLevel ServiceLevel { get; set; }
    public Guid? CarrierId { get; set; }
    public string? CarrierName { get; set; }
    public Guid? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public string? ContractRef { get; set; }
    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }
    public string Currency { get; set; } = default!;
    public int Version { get; set; }
    public bool IsActive { get; set; }
    public bool AutoSyncWithSource { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public class TariffRateDto
{
    public Guid Id { get; set; }
    public Guid TariffId { get; set; }
    public Guid ChargeCodeId { get; set; }
    public ChargeCodeDto? ChargeCode { get; set; }

    // --- Carrier Origin & Auto-Sync Metadata ---
    public Guid? SourceTariffRateId { get; set; }
    public Guid? SourceTariffId { get; set; }
    public string? SourceTariffName { get; set; }
    public int? SourceTariffVersion { get; set; }
    public string? SourceTariffCurrency { get; set; }
    public bool? SourceTariffIsActive { get; set; }
    public string? SourceContractRef { get; set; }
    public Guid? SourceCarrierId { get; set; }
    public string? SourceCarrierCode { get; set; }
    public string? SourceCarrierName { get; set; }

    public bool IsPureSellingCharge { get; set; }
    public bool AutoSyncWithSource { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
    public MarkupType MarkupType { get; set; }
    public decimal? MarkupValue { get; set; }

    // --- Pricing Metadata ---
    public PricingModel PricingModel { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal? EstimatedBuyingAmount { get; set; }
    public string Unit { get; set; } = default!;
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }
    public int? FreeDays { get; set; }
    public decimal? RateAfterFreeDays { get; set; }
    public decimal? BuyingRateAfterFreeDays { get; set; }
    public decimal? Percentage { get; set; }
    public string? PercentageBase { get; set; }
    public string? BreakpointJson { get; set; }
    public BreakpointMode BreakpointMode { get; set; }
}

public class TariffHistoryDto
{
    public Guid Id { get; set; }
    public Guid TariffId { get; set; }
    public int OldVersion { get; set; }
    public int NewVersion { get; set; }
    public string? ChangedBy { get; set; }
    public string? ChangeReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Request body for creating a new Tariff (maps to Tariff.Create).
/// </summary>
public class CreateTariffRequest
{
    public Guid TenantId { get; set; }
    public TariffDirection Direction { get; set; }
    public FreightMode Mode { get; set; }
    public ServiceLevel ServiceLevel { get; set; }
    public string Name { get; set; } = default!;
    public string Currency { get; set; } = default!;
    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public Guid? ContainerTypeId { get; set; }
    public Guid? CarrierId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? ContractRef { get; set; }
    public Guid? CustomerId { get; set; }
    public bool AutoSyncWithSource { get; set; }
}

/// <summary>
/// Request body for updating an existing Tariff (maps to Tariff.UpdateDetails).
/// All fields optional — only provided values are applied.
/// </summary>
public class UpdateTariffRequest
{
    public FreightMode? Mode { get; set; }
    public ServiceLevel? ServiceLevel { get; set; }
    public string? Name { get; set; }
    public string? Currency { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool? IsActive { get; set; }
    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public Guid? ContainerTypeId { get; set; }
    public Guid? CarrierId { get; set; }
    public Guid? CustomerId { get; set; }
    public string? ContractRef { get; set; }
    public bool? AutoSyncWithSource { get; set; }
}

/// <summary>
/// Request body for adding a rate to a Tariff (standalone or linked to a carrier rate).
/// </summary>
public class AddTariffRateRequest
{
    public Guid ChargeCodeId { get; set; }
    public Guid? SourceTariffRateId { get; set; }
    public MarkupType MarkupType { get; set; } = MarkupType.None;
    public decimal? MarkupValue { get; set; }
    public bool? AutoSyncWithSource { get; set; }
    public decimal? FxRate { get; set; }

    public PricingModel PricingModel { get; set; }
    public decimal BaseAmount { get; set; }
    public string? Unit { get; set; }
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }
    public int? FreeDays { get; set; }
    public decimal? RateAfterFreeDays { get; set; }
    public decimal? Percentage { get; set; }
    public string? PercentageBase { get; set; }
    public string? BreakpointJson { get; set; }
    public BreakpointMode BreakpointMode { get; set; } = BreakpointMode.AllUnits;
}

/// <summary>
/// Request body for updating an existing rate on a Tariff.
/// </summary>
public class UpdateTariffRateRequest
{
    public Guid? SourceTariffRateId { get; set; }
    public bool UnlinkSource { get; set; }
    public MarkupType MarkupType { get; set; } = MarkupType.None;
    public decimal? MarkupValue { get; set; }
    public bool? AutoSyncWithSource { get; set; }
    public decimal? FxRate { get; set; }

    public Guid? ChargeCodeId { get; set; }
    public PricingModel PricingModel { get; set; }
    public decimal BaseAmount { get; set; }
    public string? Unit { get; set; }
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }
    public int? FreeDays { get; set; }
    public decimal? RateAfterFreeDays { get; set; }
    public decimal? Percentage { get; set; }
    public string? PercentageBase { get; set; }
    public string? BreakpointJson { get; set; }
    public BreakpointMode BreakpointMode { get; set; } = BreakpointMode.AllUnits;
}

/// <summary>
/// Request body for superseding a Tariff with a new version.
/// </summary>
public class SupersedeTariffRequest
{
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? ContractRef { get; set; }
    public string? Reason { get; set; }
}

/// <summary>
/// Request body for copying a Tariff (same direction or Buy -> Sell).
/// </summary>
public class CopyTariffRequest
{
    public string Name { get; set; } = default!;
    public TariffDirection? TargetDirection { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? CarrierId { get; set; }
    public string? Currency { get; set; }
    public string? ContractRef { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool? AutoSyncWithSource { get; set; }
    public MarkupType DefaultMarkupType { get; set; } = MarkupType.None;
    public decimal? DefaultMarkupValue { get; set; }
    public decimal? FxRate { get; set; }
}
