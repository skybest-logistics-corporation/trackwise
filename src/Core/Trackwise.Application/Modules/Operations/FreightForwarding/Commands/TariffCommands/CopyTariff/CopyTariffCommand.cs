using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CopyTariff;

public class CopyTariffCommand : ICommand<Result<Guid>>
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;

    /// <summary>
    /// Optional. Defaults to the source tariff's Direction.
    /// Set to TariffDirection.Sell when copying a Carrier Buying Tariff into a new Selling Tariff.
    /// </summary>
    public TariffDirection? TargetDirection { get; set; }

    public Guid? CustomerId { get; set; }
    public Guid? CarrierId { get; set; }
    public string? Currency { get; set; }
    public string? ContractRef { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool? AutoSyncWithSource { get; set; }

    // --- Used when converting a Carrier Buying Tariff -> Selling Tariff ---
    public MarkupType DefaultMarkupType { get; set; } = MarkupType.None;
    public decimal? DefaultMarkupValue { get; set; }
    public decimal? FxRate { get; set; }
}
