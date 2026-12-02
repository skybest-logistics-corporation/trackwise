using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.DeactivateCarrier;

internal sealed class DeactivateCarrierValidator : AbstractValidator<DeactivateCarrierCommand>
{
    public DeactivateCarrierValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();
    }
}
