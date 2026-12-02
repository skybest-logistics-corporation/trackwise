using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.UpdateCarrier;

public class UpdateCarrierCommand : ICommand<Result>
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public CarrierType? Type { get; set; }
    public string? ScacCode { get; set; }
    public string? IataCode { get; set; }
    public string? AccountNumber { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
}
