using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.RemoveTariffRate;

internal sealed class RemoveTariffRateValidator : AbstractValidator<RemoveTariffRateCommand>
{
    public RemoveTariffRateValidator()
    {
        RuleFor(i => i.RateId).NotEmpty();

        RuleFor(i => i.TariffId)
            .NotEmpty()
            .When(i => i.TariffId.HasValue);
    }
}
