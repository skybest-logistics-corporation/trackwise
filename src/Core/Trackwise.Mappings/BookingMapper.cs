using Riok.Mapperly.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Entities.FreightForwarding;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Domain.Primitives.Enums.FreightForwarding.BookingEnums;
using Trackwise.Domain.Primitives.ValueObjects;
using Trackwise.Shared.Models;

namespace Trackwise.Mappings;

/// <summary>
/// Entity -> DTO mapping for Booking. Mapperly generates only the large flat header mapping
/// (ToDtoCore); the small mappings are hand-written so a mismatch shows up as a plain compiler error.
/// </summary>
[Mapper]
[UseStaticMapper(typeof(TerminalMapper))]
[UseStaticMapper(typeof(LocationMapper))]
public static partial class BookingMapper
{
    // ── Detail ───────────────────────────────────────────────────────────────

    // Target-strict: every BookingDto member must be mapped or ignored. The routing members
    // (ServiceScope, PolId/PodId, Pol/Pod, PickupLocationId/DeliveryLocationId, PickupLocation/DeliveryLocation)
    // map by name. RequestedPickupStart / RequestedDeliveryEnd map from the entity's computed properties,
    // which fall back to the door-leg dates for non-road bookings.
    [MapperRequiredMapping(RequiredMappingStrategy.Target)]
    [MapperIgnoreTarget(nameof(BookingDto.CustomerName))]
    [MapperIgnoreTarget(nameof(BookingDto.TotalDistanceKm))]
    [MapperIgnoreTarget(nameof(BookingDto.Stops))]
    [MapperIgnoreTarget(nameof(BookingDto.Cargo))]
    [MapperIgnoreTarget(nameof(BookingDto.Temperature))]
    [MapperIgnoreTarget(nameof(BookingDto.TotalSelling))]
    [MapperIgnoreTarget(nameof(BookingDto.TotalBuying))]
    [MapperIgnoreTarget(nameof(BookingDto.Charges))]
    [MapperIgnoreTarget(nameof(BookingDto.BillingInvoices))]
    [MapperIgnoreTarget(nameof(BookingDto.Documents))]
    [MapperIgnoreTarget(nameof(BookingDto.Events))]
    [MapperIgnoreTarget(nameof(BookingDto.ConfirmationBlockers))]
    private static partial BookingDto ToDtoCore(this Booking entity);

    /// <summary>
    /// Full detail DTO. Requires Charges, Documents, Pol, Pod, PickupLocation and DeliveryLocation to be loaded
    /// on the entity. Everything that is not on the aggregate is passed in, batch-loaded by the caller,
    /// never read per row.
    /// </summary>
    /// <param name="locationNames">LocationId -> name for the lane's stops (Road only; one batched lookup).</param>
    public static BookingDto ToDto(
        this Booking entity,
        string customerName,
        IReadOnlyDictionary<Guid, string>? locationNames = null,
        List<BookingTripDto>? trips = null,
        List<BookingInvoiceSummaryDto>? billingInvoices = null)
    {
        var dto = entity.ToDtoCore();

        dto.CustomerName = customerName;

        // truck details
        dto.TruckType = entity.TruckType;
        dto.TonnageClass = entity.TonnageClass;
        dto.ContainerType = entity.ContainerType;
        dto.ServiceScope = entity.ServiceScope;
        dto.DeliveryLocation = entity.DeliveryLocation is null ? null : new LocationDto
        {
            Id = entity.DeliveryLocation.Id,
            Code = entity.DeliveryLocation.Code,
            Name = entity.DeliveryLocation.Name
        };
        dto.PickupLocation = entity.PickupLocation is null ? null : new LocationDto
        {
            Id = entity.PickupLocation.Id,
            Code = entity.PickupLocation.Code,
            Name = entity.PickupLocation.Name
        };

        // Money comes from the locked charge lines.
        var totals = entity.GetTotals();
        dto.TotalSelling = totals.Selling;
        dto.TotalBuying = totals.Buying;

        // Children
        dto.Charges = entity.Charges.Select(c => c.ToChargeDto()).ToList();
        dto.BillingInvoices = billingInvoices ?? [];
        dto.Documents = entity.Documents.Select(d => d.ToDocumentDto()).ToList();
        dto.Events = entity.Events
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => e.ToEventDto())
            .ToList();

        // Logistics. Only Road bookings carry a lane; for everything else Lane is null,
        // so Stops stays empty and the route is described by Pol/Pod + the door locations.
        dto.TotalDistanceKm = entity.Lane?.TotalDistanceKm ?? 0m;
        dto.Stops = (entity.Lane?.Stops ?? [])
            .OrderBy(s => s.Sequence)
            .Select(s => s.ToStopDto(locationNames?.GetValueOrDefault(s.LocationId)))
            .ToList();

        if (entity.CargoSpec is { } cargo)
        {
            dto.Cargo = new BookingCargoDto
            {
                Commodity = cargo.Commodity,
                TotalWeightKg = cargo.TotalWeightKg,
                PalletCount = cargo.PalletCount,
                DeclaredValueAmount = cargo.DeclaredCargoValue.Amount,
                DeclaredValueCurrency = cargo.DeclaredCargoValue.Currency,
                RequiresActiveRefrigeration = cargo.RequiresActiveRefrigeration
            };
        }

        if (entity.TemperatureSpec is { } temp)
        {
            dto.Temperature = new BookingTemperatureDto
            {
                Zone = temp.Zone,
                SetpointCelsius = temp.SetpointCelsius,
                AllowableVarianceCelsius = temp.AllowableVarianceCelsius,
                Compliance = temp.Compliance,
                RequiresContinuousTelematics = temp.RequiresContinuousTelematics
            };
        }

        // Readiness for Confirm() so the UI can show what is still missing
        dto.ConfirmationBlockers = entity.GetConfirmationBlockers().ToList();

        dto.Trips = trips ?? [];
        return dto;
    }

    public static BookingEventDto ToEventDto(this BookingEvent entity) => new()
    {
        Id = entity.Id,
        Type = entity.Type,
        FromStatus = entity.FromStatus,
        ToStatus = entity.ToStatus,
        Actor = entity.Actor,
        OccurredAt = entity.OccurredAt,
        Details = entity.Details,
        RelatedId = entity.RelatedId
    };

    // ── Summary (for places that already hold a loaded entity) ───────────────
    // The list endpoint projects BookingSummaryDto straight from SQL (see GetBookingsHandler);
    // use this only after loading a Booking, e.g. to return the result of a command.
    // Requires Charges and Documents to be loaded on the entity.

    public static BookingSummaryDto ToSummaryDto(this Booking entity, string customerName) => new()
    {
        Id = entity.Id,
        BookingNumber = entity.BookingNumber,
        Status = entity.Status,
        CustomerId = entity.CustomerId,
        CustomerName = customerName,
        CustomerReference = entity.CustomerReference,
        QuotationId = entity.QuotationId,
        QuotationReference = entity.QuotationReference,
        TruckType = entity.TruckType,
        TonnageClass = entity.TonnageClass,
        ContainerType = entity.ContainerType,
        Currency = entity.Currency,

        Mode = entity.Mode,
        FreightMode = entity.FreightMode,
        ServiceScope = entity.ServiceScope,
        ShipmentType = entity.ShipmentType,
        PolId = entity.PolId,
        PodId = entity.PodId,
        RequestedPickupStart = entity.RequestedPickupStart,
        RequestedDeliveryEnd = entity.RequestedDeliveryEnd,

        TotalSelling = entity.Charges.Sum(c => c.SellingAmount),
        UnbilledSelling = entity.GetUnbilledCharges().Sum(c => c.SellingAmount),
        ChargeCount = entity.Charges.Count,

        CreditCheckStatus = entity.CreditCheckStatus,

        // Same rule as the SQL projection in GetBookingsHandler
        OpenDocumentCount = entity.Documents.Count(d =>
            d.Status != BookingDocumentStatus.Verified && d.Status != BookingDocumentStatus.Waived),

        CreatedAt = entity.CreatedAt
    };

    // ── Children ─────────────────────────────────────────────────────────────

    public static BookingChargeDto ToChargeDto(this BookingChargeLine entity) => new()
    {
        Id = entity.Id,
        Source = entity.Source,
        Category = entity.Category,
        ServiceType = entity.ServiceType,
        Description = entity.Description,
        Quantity = entity.Quantity,
        Currency = entity.Currency,
        SellingAmount = entity.SellingAmount,
        BuyingAmount = entity.BuyingAmount,
        EstimatedBuyingAmount = entity.EstimatedBuyingAmount,
        IsBillable = entity.IsBillable,
        Reason = entity.Reason,
        BillingStatus = entity.BillingStatus,
        InvoiceId = entity.InvoiceId
    };

    public static BookingDocumentDto ToDocumentDto(this BookingDocument entity) => new()
    {
        Id = entity.Id,
        Type = entity.Type,
        Status = entity.Status,
        Reference = entity.Reference,
        ExpiresAt = entity.ExpiresAt,
        IsSatisfied = entity.IsSatisfied,
        ReviewedBy = entity.ReviewedBy,
        ReviewedAt = entity.ReviewedAt,
        ReviewNotes = entity.ReviewNotes
    };

    public static BookingStopDto ToStopDto(this RouteStop stop, string? locationName = null) => new()
    {
        Sequence = stop.Sequence,
        LocationId = stop.LocationId,
        LocationName = locationName,
        Type = stop.Type,
        WindowStart = stop.WindowStart,
        WindowEnd = stop.WindowEnd,
        Instructions = stop.Instructions
    };

    /// <summary>
    /// A planning-board row. Location names are batch-loaded by the caller (LocationId -> name),
    /// never read per row. For non-road bookings the caller must include PickupLocationId and
    /// DeliveryLocationId in that lookup, and load the Pol / Pod navigations.
    /// </summary>
    public static UnAssignedBookingDto ToUnassignedDto(
        this Booking entity,
        string customerName,
        IReadOnlyDictionary<Guid, string> locationNames)
    {
        string NameOf(Guid locationId) => locationNames.GetValueOrDefault(locationId, "Unknown location");

        var isRoad = entity.Mode == TransportMode.Road;
        var stops = (entity.Lane?.Stops ?? []).OrderBy(s => s.Sequence).ToList();

        string originName;
        string destinationName;
        int stopCount;
        List<string> dropNames;

        if (isRoad)
        {
            originName = entity.Lane?.FirstPickup is { } firstPickup ? NameOf(firstPickup.LocationId) : string.Empty;
            destinationName = entity.Lane?.FinalDrop is { } finalDrop ? NameOf(finalDrop.LocationId) : string.Empty;
            stopCount = stops.Count;
            dropNames = stops.Where(s => s.Type == StopType.Dropoff).Select(s => NameOf(s.LocationId)).ToList();
        }
        else
        {
            // Origin/destination fall back to the port when that leg isn't a door.
            // (Assumes Terminal exposes Name; adjust if your property is different.)
            originName = entity.ServiceScope.HasOriginLeg() && entity.PickupLocationId is { } pickupId
                ? NameOf(pickupId)
                : entity.Pol?.Name ?? string.Empty;
            destinationName = entity.ServiceScope.HasDestinationLeg() && entity.DeliveryLocationId is { } deliveryId
                ? NameOf(deliveryId)
                : entity.Pod?.Name ?? string.Empty;

            // StopCount = number of door legs to be trucked (0-2); DropNames = the delivery door, if any.
            stopCount = (entity.ServiceScope.HasOriginLeg() ? 1 : 0) + (entity.ServiceScope.HasDestinationLeg() ? 1 : 0);
            dropNames = entity.ServiceScope.HasDestinationLeg() && entity.DeliveryLocationId is { } dropId
                ? [NameOf(dropId)]
                : [];
        }

        return new UnAssignedBookingDto
        {
            Id = entity.Id,
            BookingNumber = entity.BookingNumber,
            QuotationReference = entity.QuotationReference,
            CustomerId = entity.CustomerId,
            CustomerName = customerName,

            Mode = entity.Mode,
            FreightMode = entity.FreightMode,
            ServiceScope = entity.ServiceScope,
            ShipmentType = entity.ShipmentType,

            RequestedPickupStart = entity.RequestedPickupStart,
            RequestedDeliveryEnd = entity.RequestedDeliveryEnd,

            OriginName = originName,
            DestinationName = destinationName,
            StopCount = stopCount,
            DropNames = dropNames,

            Commodity = entity.CargoSpec?.Commodity,
            TotalWeightKg = entity.CargoSpec?.TotalWeightKg,
            PalletCount = entity.CargoSpec?.PalletCount,

            IsTemperatureControlled = entity.IsTemperatureControlled,
            TemperatureZone = entity.TemperatureSpec?.Zone,
            SetpointCelsius = entity.TemperatureSpec?.SetpointCelsius,
            IsHazardous = entity.IsHazardous
        };
    }
}
