using FluentValidation;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.AddTariffRate;

internal sealed class AddTariffRateValidator : AbstractValidator<AddTariffRateCommand>
{
    public AddTariffRateValidator()
    {
        RuleFor(i => i.TariffId).NotEmpty();

        RuleFor(i => i.Minimum)
            .GreaterThanOrEqualTo(0)
            .When(i => i.Minimum.HasValue);

        RuleFor(i => i.Maximum)
            .GreaterThanOrEqualTo(0)
            .When(i => i.Maximum.HasValue);

        RuleFor(i => i.Maximum)
            .GreaterThanOrEqualTo(i => i.Minimum!.Value)
            .When(i => i.Minimum.HasValue && i.Maximum.HasValue)
            .WithMessage("Maximum must be greater than or equal to Minimum.");

        // Path A: Linked to a Carrier Buying TariffRate
        When(i => i.SourceTariffRateId.HasValue, () =>
        {
            RuleFor(i => i.MarkupType).IsInEnum();

            When(i => i.MarkupType != MarkupType.None, () =>
            {
                RuleFor(i => i.MarkupValue)
                    .NotNull()
                    .WithMessage("MarkupValue is required when MarkupType is FixedAmount or Percentage.")
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("MarkupValue cannot be negative.");
            });

            When(i => i.MarkupType == MarkupType.None, () =>
            {
                RuleFor(i => i.BaseAmount)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Manual selling BaseAmount must be zero or positive when MarkupType is None.");
            });

            RuleFor(i => i.FxRate)
                .GreaterThan(0)
                .When(i => i.FxRate.HasValue)
                .WithMessage("FxRate must be greater than zero.");
        });

        // Path B: Standalone Buying Rate or Pure Selling Charge
        When(i => !i.SourceTariffRateId.HasValue, () =>
        {
            RuleFor(i => i.ChargeCodeId)
                .NotEmpty()
                .WithMessage("ChargeCodeId is required for standalone rates.");

            RuleFor(i => i.PricingModel).IsInEnum();
            RuleFor(i => i.BreakpointMode).IsInEnum();
            RuleFor(i => i.BaseAmount).GreaterThanOrEqualTo(0);

            RuleFor(i => i.Unit)
                .NotEmpty()
                .MaximumLength(20);

            RuleFor(i => i.Percentage)
                .InclusiveBetween(0, 100)
                .When(i => i.Percentage.HasValue);

            RuleFor(i => i.Percentage)
                .NotNull()
                .When(i => i.PricingModel == PricingModel.Percentage)
                .WithMessage("Percentage is required when PricingModel is Percentage.");

            RuleFor(i => i.PercentageBase)
                .NotEmpty()
                .MaximumLength(20)
                .When(i => i.PricingModel == PricingModel.Percentage)
                .WithMessage("PercentageBase (e.g., BAS, CIF) is required when PricingModel is Percentage.");

            RuleFor(i => i.BreakpointJson)
                .NotEmpty()
                .When(i => i.PricingModel == PricingModel.Breakpoint)
                .WithMessage("BreakpointJson is required when PricingModel is Breakpoint.");

            RuleFor(i => i.FreeDays)
                .GreaterThanOrEqualTo(0)
                .When(i => i.FreeDays.HasValue);

            RuleFor(i => i.RateAfterFreeDays)
                .GreaterThanOrEqualTo(0)
                .When(i => i.RateAfterFreeDays.HasValue);

            RuleFor(i => i.AutoSyncWithSource)
                .Must(v => v is null or false)
                .WithMessage("AutoSyncWithSource cannot be enabled without a SourceTariffRateId.");
        });
    }
}
