using FluentValidation;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.UpdateTariffRate;

internal sealed class UpdateTariffRateValidator : AbstractValidator<UpdateTariffRateCommand>
{
    public UpdateTariffRateValidator()
    {
        RuleFor(i => i.TariffId).NotEmpty();
        RuleFor(i => i.RateId).NotEmpty();

        // Cannot pass both UnlinkSource = true and a new SourceTariffRateId
        RuleFor(i => i.SourceTariffRateId)
            .Empty()
            .When(i => i.UnlinkSource)
            .WithMessage("Cannot specify SourceTariffRateId when UnlinkSource is true.");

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

        RuleFor(i => i.BaseAmount)
            .GreaterThanOrEqualTo(0);

        RuleFor(i => i.MarkupType).IsInEnum();

        // Markup validation whenever FixedAmount or Percentage is requested
        When(i => !i.UnlinkSource && i.MarkupType != MarkupType.None, () =>
        {
            RuleFor(i => i.MarkupValue)
                .NotNull()
                .WithMessage("MarkupValue is required when MarkupType is FixedAmount or Percentage.")
                .GreaterThanOrEqualTo(0)
                .WithMessage("MarkupValue cannot be negative.");
        });

        RuleFor(i => i.FxRate)
            .GreaterThan(0)
            .When(i => i.FxRate.HasValue)
            .WithMessage("FxRate must be greater than zero.");

        // Standalone / Unlinked field validations
        When(i => i.UnlinkSource || !i.SourceTariffRateId.HasValue, () =>
        {
            RuleFor(i => i.PricingModel).IsInEnum();
            RuleFor(i => i.BreakpointMode).IsInEnum();

            RuleFor(i => i.Unit)
                .MaximumLength(20)
                .When(i => i.Unit is not null);

            RuleFor(i => i.Percentage)
                .InclusiveBetween(0, 100)
                .When(i => i.Percentage.HasValue);

            RuleFor(i => i.FreeDays)
                .GreaterThanOrEqualTo(0)
                .When(i => i.FreeDays.HasValue);

            RuleFor(i => i.RateAfterFreeDays)
                .GreaterThanOrEqualTo(0)
                .When(i => i.RateAfterFreeDays.HasValue);

            RuleFor(i => i.PercentageBase)
                .MaximumLength(20)
                .When(i => i.PercentageBase is not null);
        });

        When(i => i.UnlinkSource, () =>
        {
            RuleFor(i => i.AutoSyncWithSource)
                .Must(v => v is null or false)
                .WithMessage("AutoSyncWithSource cannot be enabled when unlinking the carrier source.");
        });
    }
}
