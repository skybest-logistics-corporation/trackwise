// ─────────────────────────────────────────────
// CreateCarrierCommand.cs
// ─────────────────────────────────────────────
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.CreateCarrier;

public class CreateCarrierCommand : ICommand<Result<Guid>>
{
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public CarrierType Type { get; set; }
    public string? ScacCode { get; set; }
    public string? IataCode { get; set; }
    public string? AccountNumber { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
}
