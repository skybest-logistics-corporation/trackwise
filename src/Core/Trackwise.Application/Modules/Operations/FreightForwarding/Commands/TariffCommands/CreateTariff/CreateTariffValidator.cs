using FluentValidation;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CreateTariff;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands;

internal sealed class CreateTariffValidator : AbstractValidator<CreateTariffCommand>
{
    public CreateTariffValidator()
    {
        RuleFor(i => i.Direction).IsInEnum();
        RuleFor(i => i.Mode).IsInEnum();
        RuleFor(i => i.ServiceLevel).IsInEnum();

        RuleFor(i => i.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(i => i.Currency)
            .NotEmpty()
            .Length(3)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code.");

        RuleFor(i => i.OriginLane).MaximumLength(50);
        RuleFor(i => i.DestinationLane).MaximumLength(50);
        RuleFor(i => i.ContractRef).MaximumLength(100);

        RuleFor(i => i.EffectiveFrom).NotEmpty();

        RuleFor(i => i.EffectiveTo)
            .GreaterThanOrEqualTo(i => i.EffectiveFrom)
            .When(i => i.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");

        // Buying Tariff rules
        When(i => i.Direction == TariffDirection.Buy, () =>
        {
            RuleFor(i => i.CarrierId)
                .NotEmpty()
                .WithMessage("CarrierId is required when creating a Buying tariff.");

            RuleFor(i => i.CustomerId)
                .Empty()
                .WithMessage("Buying tariffs cannot be assigned to a Customer.");

            RuleFor(i => i.AutoSyncWithSource)
                .Equal(false)
                .WithMessage("AutoSyncWithSource is only valid for Selling tariffs.");
        });
    }
}
