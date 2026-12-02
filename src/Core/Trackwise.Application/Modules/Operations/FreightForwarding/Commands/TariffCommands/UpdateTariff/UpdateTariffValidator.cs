using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.UpdateTariff;

internal sealed class UpdateTariffValidator : AbstractValidator<UpdateTariffCommand>
{
    public UpdateTariffValidator()
    {
        RuleFor(i => i.Id).NotEmpty();

        RuleFor(i => i.Mode)
            .IsInEnum()
            .When(i => i.Mode.HasValue);

        RuleFor(i => i.ServiceLevel)
            .IsInEnum()
            .When(i => i.ServiceLevel.HasValue);

        RuleFor(i => i.TruckType)
            .IsInEnum()
            .When(i => i.TruckType.HasValue);

        RuleFor(i => i.TonnageClass)
            .IsInEnum()
            .When(i => i.TonnageClass.HasValue);

        RuleFor(i => i.Name)
            .NotEmpty()
            .MaximumLength(200)
            .When(i => i.Name is not null);

        RuleFor(i => i.Currency)
            .Length(3)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code.")
            .When(i => i.Currency is not null);

        RuleFor(i => i.OriginLane)
            .MaximumLength(50)
            .When(i => i.OriginLane is not null);

        RuleFor(i => i.DestinationLane)
            .MaximumLength(50)
            .When(i => i.DestinationLane is not null);

        RuleFor(i => i.ContractRef)
            .MaximumLength(100)
            .When(i => i.ContractRef is not null);

        RuleFor(i => i.EffectiveTo)
            .GreaterThanOrEqualTo(i => i.EffectiveFrom!.Value)
            .When(i => i.EffectiveFrom.HasValue && i.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");
    }
}
