using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.SupersedeTariff;

internal sealed class SupersedeTariffValidator : AbstractValidator<SupersedeTariffCommand>
{
    public SupersedeTariffValidator()
    {
        RuleFor(i => i.Id).NotEmpty();

        RuleFor(i => i.EffectiveFrom)
            .NotEmpty();

        RuleFor(i => i.EffectiveTo)
            .GreaterThanOrEqualTo(i => i.EffectiveFrom)
            .When(i => i.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");

        RuleFor(i => i.ContractRef)
            .MaximumLength(100)
            .When(i => i.ContractRef is not null);

        RuleFor(i => i.Reason)
            .MaximumLength(500)
            .When(i => i.Reason is not null);
    }
}
