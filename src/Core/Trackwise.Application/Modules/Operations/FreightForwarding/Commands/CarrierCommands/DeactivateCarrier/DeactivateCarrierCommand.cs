using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.DeactivateCarrier;

public class DeactivateCarrierCommand : ICommand<Result>
{
    public Guid Id { get; set; }
}
