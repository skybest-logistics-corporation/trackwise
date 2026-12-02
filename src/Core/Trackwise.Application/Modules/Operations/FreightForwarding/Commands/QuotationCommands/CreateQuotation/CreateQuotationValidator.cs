using FluentValidation;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.CreateQuotation;

public class CreateQuotationValidator : AbstractValidator<CreateQuotationCommand>
{
    /// <summary>Road is routed by lane; every other mode is POL/POD (+ optional doors).</summary>
    private static bool IsRoad(TransportMode mode) => mode == TransportMode.Road;

    public CreateQuotationValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotEmpty()
            .WithMessage("Customer is required.");

        RuleFor(x => x.BranchId)
            .NotEmpty()
            .WithMessage("Branch is required.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3)
            .WithMessage("Currency must be a valid 3-letter ISO code.");

        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.FreightMode).IsInEnum();
        RuleFor(x => x.ShipmentType).IsInEnum();
        RuleFor(x => x.Incoterm).IsInEnum();
        RuleFor(x => x.ServiceScope).IsInEnum();

        // ── Road: lane only ──────────────────────────────────────────────────
        When(x => IsRoad(x.Mode), () =>
        {
            RuleFor(x => x.Lane)
                .NotNull()
                .WithMessage("Lane routing information is required for Road transport.")
                .SetValidator(new LaneTransitDtoValidator()!);

            RuleFor(x => x.PolId)
                .Null()
                .WithMessage("POL is not applicable to Road transport.");
            RuleFor(x => x.PodId)
                .Null()
                .WithMessage("POD is not applicable to Road transport.");
            RuleFor(x => x.PickupLocationId)
                .Null()
                .WithMessage("Pickup location is not applicable to Road transport; use the route lane.");
            RuleFor(x => x.DeliveryLocationId)
                .Null()
                .WithMessage("Delivery location is not applicable to Road transport; use the route lane.");
        });

        // ── Ocean / Air / Rail / Multimodal: POL/POD + doors per ServiceScope ─
        When(x => !IsRoad(x.Mode), () =>
        {
            RuleFor(x => x.PolId)
                .NotEmpty()
                .WithMessage("POL (Port of Loading) is required for non-road transport.");

            RuleFor(x => x.PodId)
                .NotEmpty()
                .WithMessage("POD (Port of Discharge) is required for non-road transport.");

            RuleFor(x => x.PodId)
                .NotEqual(x => x.PolId)
                .When(x => x.PolId.HasValue && x.PodId.HasValue)
                .WithMessage("Port of Loading and Port of Discharge must be different.");

            RuleFor(x => x.Lane)
                .Null()
                .WithMessage("A route lane applies to Road transport only; use pickup/delivery locations for door legs.");

            // Origin door
            RuleFor(x => x.PickupLocationId)
                .NotEmpty()
                .When(x => x.ServiceScope.HasOriginLeg())
                .WithMessage("Pickup location is required for Door-to-Port and Door-to-Door scope.");
            RuleFor(x => x.PickupLocationId)
                .Null()
                .When(x => !x.ServiceScope.HasOriginLeg())
                .WithMessage("Pickup location is only applicable to Door-to-Port and Door-to-Door scope.");

            // Destination door
            RuleFor(x => x.DeliveryLocationId)
                .NotEmpty()
                .When(x => x.ServiceScope.HasDestinationLeg())
                .WithMessage("Delivery location is required for Port-to-Door and Door-to-Door scope.");
            RuleFor(x => x.DeliveryLocationId)
                .Null()
                .When(x => !x.ServiceScope.HasDestinationLeg())
                .WithMessage("Delivery location is only applicable to Port-to-Door and Door-to-Door scope.");
        });

        When(x => x.Cargo != null && !IsCargoEmpty(x.Cargo), () =>
        {
            RuleFor(x => x.Cargo!)
                .SetValidator(new CargoSpecificationDtoValidator());
        });

        When(x => x.Cargo?.RequiresActiveRefrigeration == true, () =>
        {
            RuleFor(x => x.TemperatureSpec)
                .NotNull()
                .WithMessage("Temperature specifications are required when active refrigeration is selected.");
        });

        // Temperature control is Reefer-only
        When(x => x.FreightMode == FreightMode.Reefer, () =>
        {
            RuleFor(x => x.TemperatureSpec)
                .NotNull()
                .WithMessage("Temperature specifications are required for Reefer freight mode.");
        });

        When(x => x.FreightMode != FreightMode.Reefer, () =>
        {
            RuleFor(x => x.TemperatureSpec)
                .Null()
                .WithMessage("Temperature specifications are only applicable to Reefer freight mode.");
        });
    }

    private static bool IsCargoEmpty(CargoSpecificationDto cargo)
    {
        return string.IsNullOrWhiteSpace(cargo.Commodity)
            && cargo.TotalWeightKg <= 0
            && cargo.PalletCount <= 0
            && cargo.DeclaredCargoValueAmount <= 0;
    }
}
