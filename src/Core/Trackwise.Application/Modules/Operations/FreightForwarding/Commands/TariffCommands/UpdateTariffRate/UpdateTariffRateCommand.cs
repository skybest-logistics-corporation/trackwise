using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.UpdateTariffRate;

public class UpdateTariffRateCommand : ICommand<Result<TariffRateDto>>
{
    public Guid TariffId { get; set; }
    public Guid RateId { get; set; }

    // --- Carrier Link & Sync Controls (Selling Tariffs Only) ---
    /// <summary>
    /// Set to link or switch to a Carrier Buying TariffRate.
    /// If already linked and omitted (and UnlinkSource is false), keeps the existing SourceTariffRateId.
    /// </summary>
    public Guid? SourceTariffRateId { get; set; }

    /// <summary>
    /// Set to true to detach from the carrier rate and convert this line into a pure selling charge.
    /// </summary>
    public bool UnlinkSource { get; set; }

    public MarkupType MarkupType { get; set; } = MarkupType.None;
    public decimal? MarkupValue { get; set; }
    public bool? AutoSyncWithSource { get; set; }

    /// <summary>
    /// Required when the linked Carrier Buying Tariff currency differs from the Selling Tariff currency.
    /// </summary>
    public decimal? FxRate { get; set; }

    // --- Pricing & Standalone Rate Fields ---
    public Guid? ChargeCodeId { get; set; }
    public PricingModel PricingModel { get; set; }

    /// <summary>
    /// Buy tariff: contracted buying cost.
    /// Pure Sell charge: client selling price.
    /// Linked Sell charge with MarkupType.None: manual override selling price.
    /// </summary>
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
