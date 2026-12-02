using FluentValidation;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.CopyTariff;

internal sealed class CopyTariffValidator : AbstractValidator<CopyTariffCommand>
{
    public CopyTariffValidator()
    {
        RuleFor(i => i.Id).NotEmpty();

        RuleFor(i => i.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(i => i.TargetDirection)
            .IsInEnum()
            .When(i => i.TargetDirection.HasValue);

        RuleFor(i => i.Currency)
            .Length(3)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code.")
            .When(i => i.Currency is not null);

        RuleFor(i => i.ContractRef)
            .MaximumLength(100)
            .When(i => i.ContractRef is not null);

        RuleFor(i => i.EffectiveTo)
            .GreaterThanOrEqualTo(i => i.EffectiveFrom!.Value)
            .When(i => i.EffectiveFrom.HasValue && i.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");

        RuleFor(i => i.DefaultMarkupType).IsInEnum();

        When(i => i.DefaultMarkupType != MarkupType.None, () =>
        {
            RuleFor(i => i.DefaultMarkupValue)
                .NotNull()
                .WithMessage("DefaultMarkupValue is required when DefaultMarkupType is FixedAmount or Percentage.")
                .GreaterThanOrEqualTo(0)
                .WithMessage("DefaultMarkupValue cannot be negative.");
        });

        RuleFor(i => i.FxRate)
            .GreaterThan(0)
            .When(i => i.FxRate.HasValue)
            .WithMessage("FxRate must be greater than zero.");

        When(i => i.TargetDirection == TariffDirection.Buy, () =>
        {
            RuleFor(i => i.CustomerId)
                .Empty()
                .WithMessage("Buying tariffs cannot be assigned to a Customer.");

            RuleFor(i => i.AutoSyncWithSource)
                .Must(v => v is null or false)
                .WithMessage("AutoSyncWithSource is only valid for Selling tariffs.");
        });
    }
}
