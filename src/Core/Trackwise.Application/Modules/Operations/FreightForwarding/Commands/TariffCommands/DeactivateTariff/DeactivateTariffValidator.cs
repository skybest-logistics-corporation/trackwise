using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.DeactivateTariff;

internal sealed class DeactivateTariffValidator : AbstractValidator<DeactivateTariffCommand>
{
    public DeactivateTariffValidator()
    {
        RuleFor(i => i.Id).NotEmpty();

        RuleFor(i => i.Reason)
            .MaximumLength(500)
            .When(i => i.Reason is not null);
    }
}
