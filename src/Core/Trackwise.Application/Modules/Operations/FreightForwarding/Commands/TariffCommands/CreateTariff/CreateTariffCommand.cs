using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CreateTariff;

public class CreateTariffCommand : ICommand<Result<Guid>>
{
    public TariffDirection Direction { get; set; }
    public FreightMode? Mode { get; set; }
    public ServiceLevel ServiceLevel { get; set; }
    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public Guid? ContainerTypeId { get; set; }
    public string Name { get; set; } = default!;
    public string Currency { get; set; } = default!;
    public Guid? CarrierId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? ContractRef { get; set; }
    public Guid? CustomerId { get; set; }
    public bool AutoSyncWithSource { get; set; }
}
