using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;
using Trackwise.Shared.Models.Quotations;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.CreateQuotation;

public class CreateQuotationCommand : ICommand<Result<Guid>>
{
    public Guid CustomerId { get; set; }
    public Guid BranchId { get; set; }
    public string Currency { get; set; } = default!;
    public TransportMode Mode { get; set; }
    public FreightMode FreightMode { get; set; } = FreightMode.Domestic;
    public ShipmentType ShipmentType { get; set; }
    public Incoterm Incoterm { get; set; }

    /// <summary>
    /// Which legs are being sold. Ignored for Road (always door-to-door by lane);
    /// for every other transport mode it decides whether pickup and/or delivery are required.
    /// </summary>
    public ServiceScope ServiceScope { get; set; } = ServiceScope.PortToPort;

    /// <summary>Route lane - Road transport only (point-to-point or multi-stop).</summary>
    public LaneTransitDto? Lane { get; set; }

    /// <summary>Port / airport of loading - required for every non-road transport mode.</summary>
    public Guid? PolId { get; init; }

    /// <summary>Port / airport of discharge - required for every non-road transport mode.</summary>
    public Guid? PodId { get; init; }

    /// <summary>Origin door - non-road only; required when ServiceScope is DoorToPort or DoorToDoor.</summary>
    public Guid? PickupLocationId { get; set; }

    /// <summary>Destination door - non-road only; required when ServiceScope is PortToDoor or DoorToDoor.</summary>
    public Guid? DeliveryLocationId { get; set; }

    public CargoSpecificationDto? Cargo { get; set; } = default!;

    public TemperatureControlDto? TemperatureSpec { get; set; }
    public bool IsHazardous { get; set; }
    public bool RequiresCustomsBrokerage { get; set; }
    public string? Notes { get; set; }
}
