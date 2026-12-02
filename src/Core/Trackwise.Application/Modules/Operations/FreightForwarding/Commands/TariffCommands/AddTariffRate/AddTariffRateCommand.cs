using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.AddTariffRate;

public class AddTariffRateCommand : ICommand<Result<TariffRateDto>>
{
    public Guid TariffId { get; set; }

    // --- Linked Carrier Rate Options (Selling Tariffs Only) ---
    /// <summary>
    /// Optional. When set on a Selling Tariff, links this line to a Carrier Buying TariffRate.
    /// When null on a Selling Tariff, this charge is treated as a pure selling charge (no buying cost).
    /// </summary>
    public Guid? SourceTariffRateId { get; set; }
    public MarkupType MarkupType { get; set; } = MarkupType.None;
    public decimal? MarkupValue { get; set; }
    public bool? AutoSyncWithSource { get; set; }

    /// <summary>
    /// Required if SourceTariffRate currency differs from the target Selling Tariff currency. Defaults to 1.
    /// </summary>
    public decimal? FxRate { get; set; }

    // --- Standalone Rate Fields (Required when SourceTariffRateId is null) ---
    public Guid? ChargeCodeId { get; set; }
    public PricingModel PricingModel { get; set; }

    /// <summary>
    /// For Buy tariffs: contracted buying rate.
    /// For pure Sell charges: client selling rate.
    /// For linked Sell charges with MarkupType.None: manual override selling rate.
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
