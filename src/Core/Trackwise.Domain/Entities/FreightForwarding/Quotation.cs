using System.Collections.ObjectModel;
using Trackwise.Domain.Core;
using Trackwise.Domain.Entities.FreightForwarding;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Domain.Primitives.Enums.QuotationEvents;
using Trackwise.Domain.Primitives.ValueObjects;

namespace Trackwise.Domain.Entities;

/// <summary>
/// Represents a customer-facing quotation: selling charges built from live Tariff/ChargeCode rates.
/// </summary>
public class Quotation : AuditableEntity, ITenantEntity
{
    public const decimal HighValueCargoThresholdPhp = 30_000_000m;

    public Guid CustomerId { get; private set; }
    public virtual Customer Customer { get; private set; }
    public Guid BranchId { get; private set; }
    public virtual Branch Branch { get; private set; }
    public string ReferenceNumber { get; private set; } = default!;
    public string Currency { get; private set; } = default!;
    public QuotationStatus Status { get; private set; }
    public Guid RevisionGroupId { get; private set; }
    public int RevisionNumber { get; private set; }
    public Guid? PreviousRevisionId { get; private set; }
    public virtual Quotation? PreviousRevision { get; private set; }
    public DateTimeOffset? ValidUntil { get; private set; }
    public string? Notes { get; private set; }

    // Freight Forwarding Core Logistics Context
    public TransportMode Mode { get; private set; }
    public FreightMode FreightMode { get; private set; }   // Domestic, Import, Export, Triangular, Reefer, Trucking
    public ShipmentType ShipmentType { get; private set; }

    public Incoterm Incoterm { get; private set; }

    // ── Routing ──────────────────────────────────────────────────────────────
    // Route shape is driven by TransportMode + ServiceScope, NOT by FreightMode:
    //   Road                           → Lane (point-to-point or multi-stop); no POL/POD, no door legs.
    //   Ocean/Air/Rail/Multimodal      → POL/POD (main carriage) always required, plus
    //                                    PickupLocation / DeliveryLocation as the ServiceScope demands.

    /// <summary>
    /// Which legs are being sold. Road quotations are always DoorToDoor (normalized);
    /// for other modes it decides whether pickup and/or delivery locations are required.
    /// </summary>
    public ServiceScope ServiceScope { get; private set; }

    /// <summary>Route lane. Only applicable to Road transport.</summary>
    public LaneTransit? Lane { get; private set; }

    /// <summary>Port / airport of loading. Required for non-road transport.</summary>
    public Guid? PolId { get; private set; }
    public virtual Terminal? Pol { get; private set; }

    /// <summary>Port / airport of discharge. Required for non-road transport.</summary>
    public Guid? PodId { get; private set; }
    public virtual Terminal? Pod { get; private set; }

    /// <summary>Origin door (shipper/supplier). Non-road only; required when ServiceScope has an origin leg.</summary>
    public Guid? PickupLocationId { get; private set; }
    public virtual Location? PickupLocation { get; private set; }

    /// <summary>Destination door (consignee warehouse). Non-road only; required when ServiceScope has a destination leg.</summary>
    public Guid? DeliveryLocationId { get; private set; }
    public virtual Location? DeliveryLocation { get; private set; }

    public CargoSpecification? CargoSpec { get; private set; }

    /// <summary>
    /// Declared cargo value in PHP, converted by the application layer (FX lives outside the domain).
    /// The approval rule uses this instead of comparing raw amounts across currencies.
    /// </summary>
    public decimal? DeclaredCargoValuePhp { get; private set; }

    // Optional Specialized Logistics Profiles
    public TemperatureControl? TemperatureSpec { get; private set; }
    public bool IsTemperatureControlled => TemperatureSpec is not null;
    public bool IsHazardous { get; private set; }
    public bool RequiresCustomsBrokerage { get; private set; }

    // Approval / Governance Fields
    public bool RequiresSpecialApproval { get; private set; }
    public string? ApprovalEscalationReason { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? RejectedBy { get; private set; }
    public DateTimeOffset? RejectedAt { get; private set; }
    public string? RejectionReason { get; private set; }

    public DateTimeOffset? IssuedAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    private readonly List<QuotationLine> _lines = [];
    public virtual IReadOnlyCollection<QuotationLine> Lines => new ReadOnlyCollection<QuotationLine>(_lines);

    private readonly List<QuotationEvent> _events = [];
    public virtual IReadOnlyCollection<QuotationEvent> Events => new ReadOnlyCollection<QuotationEvent>(_events);

    protected Quotation() { }

    public static Quotation Create(
        Guid customerId,
        Guid branchId,
        string referenceNumber,
        string currency,
        TransportMode mode,
        FreightMode freightMode,
        ShipmentType shipmentType,
        Incoterm incoterm,
        LaneTransit? lane,
        CargoSpecification? cargoSpec,
        TemperatureControl? tempSpec = null,
        bool isHazardous = false,
        bool requiresCustomsBrokerage = false,
        string? notes = null,
        decimal? declaredCargoValuePhp = null,
        Guid? polId = null,
        Guid? podId = null,
        string? createdBy = null,
        ServiceScope serviceScope = ServiceScope.PortToPort,
        Guid? pickupLocationId = null,
        Guid? deliveryLocationId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        serviceScope = NormalizeScope(mode, serviceScope);
        ValidateRouting(mode, serviceScope, lane, polId, podId, pickupLocationId, deliveryLocationId);
        ValidateTemperatureRequirements(cargoSpec, tempSpec);

        var quotation = new Quotation
        {
            CustomerId = customerId,
            BranchId = branchId,
            ReferenceNumber = referenceNumber.Trim(),
            Currency = currency.Trim().ToUpperInvariant(),
            Status = QuotationStatus.Draft,
            RevisionGroupId = Guid.Empty,
            RevisionNumber = 1,
            Mode = mode,
            FreightMode = freightMode,
            ShipmentType = shipmentType,
            Incoterm = incoterm,
            ServiceScope = serviceScope,
            Lane = lane,
            PolId = polId,
            PodId = podId,
            PickupLocationId = pickupLocationId,
            DeliveryLocationId = deliveryLocationId,
            CargoSpec = cargoSpec,
            DeclaredCargoValuePhp = declaredCargoValuePhp,
            TemperatureSpec = tempSpec,
            IsHazardous = isHazardous,
            RequiresCustomsBrokerage = requiresCustomsBrokerage,
            Notes = notes
        };

        quotation.RevisionGroupId = quotation.Id;
        quotation.EvaluateApprovalRequirements();
        quotation.Record(QuotationEventType.Created, createdBy);
        quotation.DomainEvents.Add(new QuotationCreated(quotation.Id, customerId));
        return quotation;
    }

    public Quotation CreateRevision(string referenceNumber, int revisionNumber, string createdBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceNumber);

        if (Status == QuotationStatus.Draft)
            throw new InvalidOperationException("A draft quotation can be edited directly and cannot be revised.");

        if (revisionNumber <= RevisionNumber)
            throw new ArgumentOutOfRangeException(nameof(revisionNumber), "A revision number must be greater than the current revision.");

        // The source already passed Create/UpdateDetails, so routing and temperature rules
        // are copied as-is rather than re-validated. Lane is null for non-road modes;
        // POL/POD/pickup/delivery are null for road; each is copied only when present.
        var revision = new Quotation
        {
            CustomerId = CustomerId,
            BranchId = BranchId,
            ReferenceNumber = referenceNumber.Trim(),
            Currency = Currency,
            Status = QuotationStatus.Draft,
            RevisionGroupId = RevisionGroupId,
            RevisionNumber = revisionNumber,
            PreviousRevisionId = Id,
            Mode = Mode,
            FreightMode = FreightMode,
            ShipmentType = ShipmentType,
            Incoterm = Incoterm,
            ServiceScope = ServiceScope,
            Lane = CloneLane(Lane),
            PolId = PolId,
            PodId = PodId,
            PickupLocationId = PickupLocationId,
            DeliveryLocationId = DeliveryLocationId,
            CargoSpec = CloneCargoSpec(CargoSpec),
            DeclaredCargoValuePhp = DeclaredCargoValuePhp,
            TemperatureSpec = CloneTemperatureSpec(TemperatureSpec),
            IsHazardous = IsHazardous,
            RequiresCustomsBrokerage = RequiresCustomsBrokerage,
            Notes = Notes
        };

        foreach (var line in _lines)
            revision._lines.Add(line.CopyTo(revision.Id, revision.Currency));

        revision.EvaluateApprovalRequirements();
        revision.DomainEvents.Add(new QuotationCreated(revision.Id, CustomerId));
        revision.Record(QuotationEventType.RevisionCreated, createdBy,
            details: $"Revised from {ReferenceNumber}");

        return revision;
    }

    private static LaneTransit? CloneLane(LaneTransit? lane)
    {
        // A quotation with no lane (non-road modes) can come back from EF as an empty
        // LaneTransit whose Stops is null, so check Stops, not just the lane itself.
        if (lane?.Stops is null || !lane.Stops.Any())
            return null;

        return new LaneTransit(
            lane.Stops.Select(stop => RouteStop.Create(
                stop.Sequence,
                stop.LocationId,
                stop.Type,
                stop.WindowStart,
                stop.WindowEnd,
                stop.Instructions)),
            lane.TotalDistanceKm);
    }

    private static CargoSpecification? CloneCargoSpec(CargoSpecification? spec) =>
        spec is null
            ? null
            : CargoSpecification.Create(
                spec.Commodity,
                spec.TotalWeightKg,
                spec.PalletCount,
                new Money
                {
                    Amount = spec.DeclaredCargoValue.Amount,
                    Currency = spec.DeclaredCargoValue.Currency
                },
                spec.RequiresActiveRefrigeration);

    private static TemperatureControl? CloneTemperatureSpec(TemperatureControl? spec) =>
        spec is null
            ? null
            : TemperatureControl.Create(
                spec.Zone,
                spec.SetpointCelsius,
                spec.AllowableVarianceCelsius,
                spec.Compliance,
                spec.RequiresContinuousTelematics);

    /// <summary>
    /// Replaces the editable details of a Draft quotation. Mirrors Create's invariants.
    /// If lines exist, the currency can't change; call ClearLines() first, then reprice.
    /// </summary>
    public void UpdateDetails(
        Guid customerId,
        Guid branchId,
        string currency,
        TransportMode mode,
        FreightMode freightMode,
        ShipmentType shipmentType,
        Incoterm incoterm,
        LaneTransit? lane,
        string updatedBy,
        CargoSpecification? cargoSpec,
        TemperatureControl? tempSpec = null,
        bool isHazardous = false,
        bool requiresCustomsBrokerage = false,
        string? notes = null,
        decimal? declaredCargoValuePhp = null,
        Guid? polId = null,
        Guid? podId = null,
        ServiceScope serviceScope = ServiceScope.PortToPort,
        Guid? pickupLocationId = null,
        Guid? deliveryLocationId = null)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Details can only be changed while the quotation is in Draft status.");

        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        serviceScope = NormalizeScope(mode, serviceScope);
        ValidateRouting(mode, serviceScope, lane, polId, podId, pickupLocationId, deliveryLocationId);
        ValidateTemperatureRequirements(cargoSpec, tempSpec);

        var newCurrency = currency.Trim().ToUpperInvariant();

        // Existing lines are priced in the old currency; they must be cleared first.
        if (_lines.Count > 0 && !string.Equals(newCurrency, Currency, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Currency cannot be changed while priced lines exist. Clear the lines first.");

        // Pickup/delivery doors are intentionally NOT part of this guard: a customer moving
        // their delivery warehouse is a normal revision.
        if (RevisionNumber > 1 &&
            (customerId != CustomerId ||
             freightMode != FreightMode ||
             !HasSameRoute(Lane, lane) ||
             polId != PolId ||
             podId != PodId))
        {
            throw new InvalidOperationException(
                "A quotation revision must keep the same customer, freight mode, and route. Create a new quotation to change them.");
        }

        CustomerId = customerId;
        BranchId = branchId;
        Currency = newCurrency;
        Mode = mode;
        FreightMode = freightMode;
        ShipmentType = shipmentType;
        Incoterm = incoterm;
        ServiceScope = serviceScope;
        Lane = lane;
        PolId = polId;
        PodId = podId;
        PickupLocationId = pickupLocationId;
        DeliveryLocationId = deliveryLocationId;
        CargoSpec = cargoSpec;
        DeclaredCargoValuePhp = declaredCargoValuePhp;
        TemperatureSpec = tempSpec;
        IsHazardous = isHazardous;
        RequiresCustomsBrokerage = requiresCustomsBrokerage;
        Notes = notes;

        EvaluateApprovalRequirements();
        DomainEvents.Add(new QuotationUpdated(Id));

        Record(QuotationEventType.Edited, updatedBy);
    }

    /// <summary>Removes every line (Draft only) so the quotation can be repriced from scratch.</summary>
    public void ClearLines()
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Lines can only be cleared while the quotation is in Draft status.");

        _lines.Clear();
        EvaluateApprovalRequirements();
    }

    private static void ValidateTemperatureRequirements(
        CargoSpecification? cargoSpec,
        TemperatureControl? temperatureSpec)
    {
        if (cargoSpec?.RequiresActiveRefrigeration == true && temperatureSpec is null)
        {
            throw new InvalidOperationException(
                "Temperature specifications are required when active refrigeration is selected.");
        }
    }

    /// <summary>Road is routed door-to-door by lane, so its scope is fixed.</summary>
    private static ServiceScope NormalizeScope(TransportMode mode, ServiceScope scope) =>
        mode == TransportMode.Road ? ServiceScope.DoorToDoor : scope;

    /// <summary>
    /// Route shape follows TransportMode + ServiceScope (not FreightMode):
    ///   Road     → lane only.
    ///   Non-road → POL/POD always, plus pickup/delivery exactly as the scope demands.
    /// </summary>
    private static void ValidateRouting(
        TransportMode mode,
        ServiceScope scope,
        LaneTransit? lane,
        Guid? pol,
        Guid? pod,
        Guid? pickup,
        Guid? delivery)
    {
        if (mode == TransportMode.Road)
        {
            if (lane is null)
                throw new ArgumentNullException(nameof(lane), "Road transport requires a route lane.");
            if (pol.HasValue || pod.HasValue || pickup.HasValue || delivery.HasValue)
                throw new ArgumentException(
                    "Road transport is routed by lane; POL/POD and pickup/delivery locations do not apply.", nameof(pol));
            return;
        }

        // Ocean / Air / Rail / Multimodal: the main carriage is always port-to-port.
        if (lane is not null)
            throw new ArgumentException(
                "A route lane applies to Road transport only; use pickup/delivery locations for door legs.", nameof(lane));

        if (!pol.HasValue || !pod.HasValue)
            throw new ArgumentException(
                "POL and POD are required for non-road transport.", nameof(pol));

        if (scope.HasOriginLeg() != pickup.HasValue)
            throw new ArgumentException(
                scope.HasOriginLeg()
                    ? $"{scope} requires a pickup location."
                    : $"{scope} has no origin leg; remove the pickup location.",
                nameof(pickup));

        if (scope.HasDestinationLeg() != delivery.HasValue)
            throw new ArgumentException(
                scope.HasDestinationLeg()
                    ? $"{scope} requires a delivery location."
                    : $"{scope} has no destination leg; remove the delivery location.",
                nameof(delivery));
    }

    private static bool HasSameRoute(LaneTransit? current, LaneTransit? updated)
    {
        var currentStops = NormalizedStops(current);
        var updatedStops = NormalizedStops(updated);

        return currentStops.SequenceEqual(updatedStops);
    }

    private static IEnumerable<(int Sequence, Guid LocationId, StopType Type)> NormalizedStops(LaneTransit? lane) =>
    (lane?.Stops ?? [])
        .OrderBy(stop => stop.Sequence)
        .Select(stop => (stop.Sequence, stop.LocationId, stop.Type));


    /// <summary>
    /// Refresh the PHP equivalent of the declared cargo value (e.g. after an FX update)
    /// and re-run approval rules. (Method name kept for existing callers.)
    /// </summary>
    public void SetDeclaredCargoValueUsd(decimal phpValue)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Cargo value can only be changed while the quotation is in Draft status.");

        if (phpValue < 0m)
            throw new ArgumentOutOfRangeException(nameof(phpValue), "Cargo value cannot be negative.");

        DeclaredCargoValuePhp = phpValue;
        EvaluateApprovalRequirements();
    }

    // ── Lines ────────────────────────────────────────────────────────────────

    public QuotationLine AddLine(
        TariffRate tariffRate,
        ChargeCategory category,
        OperationalServiceType serviceType,
        decimal quantity,
        MarkupType markupType,
        decimal markupValue,
        decimal? fxRate,
        string? notes,
        decimal? baseAmount = null)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Lines can only be added while the quotation is in Draft status.");

        ArgumentNullException.ThrowIfNull(tariffRate);

        var effectiveBaseAmount = baseAmount ?? tariffRate.BaseAmount;

        // NOTE: lines may come from several tariffs (e.g. SELL-01 + SELL-08 for a door-to-door import),
        // so the tariff's FreightMode is deliberately NOT enforced here. Filter in the line-picker query.
        var chargeCode = tariffRate.ChargeCode;
        if (chargeCode is not null)
        {
            // The category must agree with the charge code instead of being silently ignored.
            if (chargeCode.Category != category)
                throw new ArgumentException(
                    $"Category '{category}' does not match charge code '{chargeCode.Code}' ({chargeCode.Category}).",
                    nameof(category));

            // Fail fast on a missing FX rate rather than at pricing time.
            var rateCurrency = tariffRate.SourceCurrency;
            if (!string.Equals(rateCurrency, Currency, StringComparison.OrdinalIgnoreCase) && fxRate is not > 0m)
            {
                throw new InvalidOperationException(
                    $"Charge '{chargeCode.Code}' is in {rateCurrency} but the quotation is in {Currency}; an fxRate is required.");
            }
        }

        if (string.Equals(tariffRate.SourceCurrency, Currency, StringComparison.OrdinalIgnoreCase))
            fxRate = null;

        var line = QuotationLine.Create(
            Id, Currency, tariffRate, category, serviceType, quantity,
            markupType, markupValue, fxRate, notes, effectiveBaseAmount);

        _lines.Add(line);
        EvaluateApprovalRequirements();
        return line;
    }

    public QuotationLine AddLine(
        Guid tariffRateId,
        ChargeCategory category,
        OperationalServiceType serviceType,
        decimal quantity,
        MarkupType markupType,
        decimal markupValue,
        decimal? fxRate,
        string? notes,
        decimal? baseAmount = null)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Lines can only be added while the quotation is in Draft status.");

        var line = QuotationLine.Create(
            Id, Currency, tariffRateId, category, serviceType, quantity,
            markupType, markupValue, fxRate, notes, baseAmount);

        _lines.Add(line);
        EvaluateApprovalRequirements();
        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Lines can only be removed while the quotation is in Draft status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null) return;

        _lines.Remove(line);
        EvaluateApprovalRequirements();
    }

    public void UpdateLine(
        Guid lineId,
        decimal quantity,
        decimal? baseAmount,
        MarkupType markupType,
        decimal markupValue,
        decimal? fxRate,
        string? notes)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Lines can only be edited on a Draft quotation.");

        var line = Lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Quotation line '{lineId}' not found.");

        line.Update(quantity, baseAmount, markupType, markupValue, fxRate, notes);
    }

    // ── Pricing ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Prices a line, resolving the valuation base for Percentage rates from the quotation.
    /// Requires TariffRate (and ChargeCode) to be loaded on every line.
    /// </summary>
    public (Money Buying, Money Selling) PriceLine(QuotationLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Price(ResolveValuationBase(line));
    }

    public QuotationTotals GetTotals()
    {
        decimal buying = 0m, selling = 0m;

        foreach (var line in _lines)
        {
            var (buy, sell) = PriceLine(line);
            buying += buy.Amount;
            selling += sell.Amount;
        }

        return new QuotationTotals(Currency, buying, selling);
    }

    /// <summary>
    /// Resolves the monetary base (in quotation currency) for Percentage lines:
    ///   explicit line.BaseAmount  → wins
    ///   "BAS"                     → sum of buying amounts of non-percentage Base-category lines
    ///   "CIF" / "FOB"             → declared cargo value (must be in the quotation currency)
    ///   anything else (CUSTOM...) → must be provided explicitly on the line
    /// Non-percentage lines return null.
    /// </summary>
    private decimal? ResolveValuationBase(QuotationLine line)
    {
        var rate = line.TariffRate
            ?? throw new InvalidOperationException(
                $"TariffRate must be Include()'d before pricing quotation line '{line.Id}'.");

        if (rate.PricingModel != PricingModel.Percentage) return null;
        if (line.BaseAmount.HasValue) return line.BaseAmount;

        return rate.PercentageBase?.Trim().ToUpperInvariant() switch
        {
            "BAS" => BaseFreightBuying(),
            "CIF" or "FOB" => CargoValueInQuotationCurrency(line),
            _ => throw new InvalidOperationException(
                $"Line '{line.Id}' uses percentage base '{rate.PercentageBase ?? "(none)"}', which cannot be derived automatically. Set BaseAmount on the line.")
        };
    }

    private decimal BaseFreightBuying() =>
        _lines
            .Where(l => l.Category == ChargeCategory.Base &&
                        l.TariffRate is { PricingModel: not PricingModel.Percentage })
            .Sum(l => l.Price().Buying.Amount);

    private decimal CargoValueInQuotationCurrency(QuotationLine line)
    {
        var value = CargoSpec?.DeclaredCargoValue
            ?? throw new InvalidOperationException(
                $"Line '{line.Id}' uses a CIF/FOB base but the quotation has no declared cargo value.");

        if (!string.Equals(value.Currency, Currency, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Line '{line.Id}' uses a CIF/FOB base, but cargo is declared in {value.Currency} and the quotation is in {Currency}. Set BaseAmount on the line.");

        return value.Amount;
    }

    // ── Approval & lifecycle ─────────────────────────────────────────────────

    public void EvaluateApprovalRequirements()
    {
        // 1. High-Value Cargo rule across all modes (PHP threshold, currency-safe)
        //if (DeclaredCargoValuePhp > HighValueCargoThresholdPhp)
        //{
        //    RequiresSpecialApproval = true;
        //    ApprovalEscalationReason = "Cargo value exceeds standard automated insurance limit (30,000,000).";
        //    return;
        //}

        //// 2. Dangerous Goods / Hazmat approval rule
        //if (IsHazardous)
        //{
        //    RequiresSpecialApproval = true;
        //    ApprovalEscalationReason = "Dangerous goods require Hazmat Compliance team sign-off.";
        //    return;
        //}

        //// 3. Cold Chain Ultra-Low threshold rule
        //if (TemperatureSpec?.Zone == TemperatureZone.Cryogenic)
        //{
        //    RequiresSpecialApproval = true;
        //    ApprovalEscalationReason = "Cryogenic temperature handling mandates Quality Team sign-off.";
        //    return;
        //}

        // 4. Air Charter or Large Project Cargo threshold rule
        if (ShipmentType == ShipmentType.AirCharter)
        {
            RequiresSpecialApproval = true;
            ApprovalEscalationReason = "Air Charter services require executive management approval.";
            return;
        }

        RequiresSpecialApproval = false;
        ApprovalEscalationReason = null;
    }

    /// <summary>
    /// Submits draft quote for processing. Validates operational integrity and routes to PendingApproval.
    /// </summary>
    public void Submit(string submittedBy)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException("Only Draft quotations can be submitted.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot submit a quotation with no priced lines.");

        ValidateOperationalIntegrity();
        EvaluateApprovalRequirements();

        var from = Status;
        Status = QuotationStatus.PendingApproval;

        DomainEvents.Add(new QuotationSubmittedForApproval(
            Id, ApprovalEscalationReason ?? "Submitted for manual review"));
        Record(QuotationEventType.Submitted, submittedBy, from);

        //if (RequiresSpecialApproval)
        //{
        //    Status = QuotationStatus.PendingApproval;
        //    DomainEvents.Add(new QuotationSubmittedForApproval(Id, ApprovalEscalationReason!));
        //}
        //else
        //{
        //    Status = QuotationStatus.Approved;
        //    ApprovedBy = "SYSTEM_AUTO_APPROVER";
        //    ApprovedAt = DateTimeOffset.UtcNow;
        //    DomainEvents.Add(new QuotationApproved(Id, ApprovedBy));
        //}
    }

    /// <summary>
    /// Executed by a Commercial/Pricing Manager to clear an escalated quote.
    /// </summary>
    public void Approve(string approvedBy)
    {
        if (Status != QuotationStatus.PendingApproval && Status != QuotationStatus.Draft)
        {
            throw new InvalidOperationException(
                $"Quotation in '{Status}' status cannot be approved. Expected Draft or PendingApproval.");
        }

        //ValidateOperationalIntegrity();

        var from = Status;
        Status = QuotationStatus.Approved;
        ApprovedBy = approvedBy;
        ApprovedAt = DateTimeOffset.UtcNow;
        RejectedBy = null;
        RejectedAt = null;
        RejectionReason = null;

        DomainEvents.Add(new QuotationApproved(Id, approvedBy));
        Record(QuotationEventType.Approved, approvedBy, from);
    }

    /// <summary>
    /// Issues the approved quote to the customer and locks pricing.
    /// </summary>
    public void Issue(TimeSpan validityDuration, string issuedBy)
    {
        if (Status != QuotationStatus.Approved)
            throw new InvalidOperationException("Only approved quotations can be issued to customers.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot issue a quotation without priced lines.");

        // Snapshot with the resolved valuation base so Percentage lines lock the correct amount.
        // Resolve ALL bases first, then snapshot, so no line's base depends on a half-snapshotted state.
        var bases = _lines.ToDictionary(l => l.Id, ResolveValuationBase);
        foreach (var line in _lines)
        {
            line.SnapshotPrices(bases[line.Id]);
        }

        var from = Status;
        Status = QuotationStatus.Issued;
        IssuedAt = DateTimeOffset.UtcNow;
        ValidUntil = DateTimeOffset.UtcNow.Add(validityDuration);
        DomainEvents.Add(new QuotationIssued(Id, ValidUntil.Value));

        Record(QuotationEventType.Issued, issuedBy, from, $"Valid until {ValidUntil:d MMM yyyy}");
    }

    /// <summary>Call after the status change, so ToStatus is the new status.</summary>
    private void Record(QuotationEventType type, string? actor, QuotationStatus? from = null,
        string? details = null, Guid? relatedId = null) =>
        _events.Add(QuotationEvent.Create(Id, type, from, Status, actor, details, relatedId));

    /// <summary>
    /// Customer accepts the quotation, enabling downstream booking conversion.
    /// </summary>
    public void Accept(string acceptedBy, string? message)
    {
        if (Status != QuotationStatus.Issued)
            throw new InvalidOperationException("Only issued quotations can be accepted.");

        if (ValidUntil.HasValue && DateTimeOffset.UtcNow > ValidUntil.Value)
        {
            Status = QuotationStatus.Expired;
            DomainEvents.Add(new QuotationExpired(Id));
            throw new InvalidOperationException("Quotation has expired.");
        }

        var from = Status;
        Status = QuotationStatus.Accepted;
        AcceptedAt = DateTimeOffset.UtcNow;
        DomainEvents.Add(new QuotationAccepted(Id, CustomerId));
        Record(QuotationEventType.Accepted, acceptedBy, from, message?.Trim());
    }

    /// <summary>
    /// Marks an issued quotation as expired when the customer acceptance window has elapsed.
    /// </summary>
    public void Expire(string? expiredBy = null)
    {
        if (Status != QuotationStatus.Issued)
            throw new InvalidOperationException($"Cannot expire quotation in status '{Status}'. Must be Issued.");

        var from = Status;
        Status = QuotationStatus.Expired;
        DomainEvents.Add(new QuotationExpired(Id));
        Record(QuotationEventType.Expired, expiredBy, from);
    }

    public void RecordConvertedToBooking(Guid bookingId, string bookingNumber, string convertedBy)
    {
        if (Status != QuotationStatus.Accepted)
            throw new InvalidOperationException("Only accepted quotations can be converted to a booking.");

        Record(QuotationEventType.ConvertedToBooking, convertedBy, Status,
            $"Booking {bookingNumber}", bookingId);
    }

    public void Reject(string rejectedBy, string reason)
    {
        if (Status is QuotationStatus.Accepted or QuotationStatus.Expired or QuotationStatus.Rejected)
        {
            throw new InvalidOperationException($"Quotation in status '{Status}' cannot be rejected.");
        }

        var from = Status;
        Status = QuotationStatus.Rejected;
        RejectedBy = rejectedBy;
        RejectedAt = DateTimeOffset.UtcNow;
        RejectionReason = reason;
        DomainEvents.Add(new QuotationRejected(Id, rejectedBy, reason));
        Record(QuotationEventType.Rejected, rejectedBy, from, reason);
    }

    /// <summary>
    /// Validates business and operational rules across both standard and specialized freight.
    /// </summary>
    private void ValidateOperationalIntegrity()
    {
        // 1. Must always have at least one Base charge (Linehaul / Ocean / Air freight).
        //    Uses the persisted line Category, so it doesn't depend on navigation properties being loaded.
        if (!_lines.Any(l => l.Category == ChargeCategory.Base))
            throw new InvalidOperationException("Quote must include at least one Base linehaul/freight charge.");

        // 2. Cold Chain operational integrity
        if (IsTemperatureControlled)
        {
            if (TemperatureSpec!.RequiresContinuousTelematics &&
                !_lines.Any(l => l.ServiceType == OperationalServiceType.ContinuousTelematics))
            {
                throw new InvalidOperationException(
                    "Shipment requires continuous telematics, but no telemetry fee is quoted.");
            }

            //if (TemperatureSpec.Zone != TemperatureZone.Ambient &&
            //    !_lines.Any(l => l.ServiceType == OperationalServiceType.PreCoolingAndPTI))
            //{
            //    throw new InvalidOperationException(
            //        "Refrigerated load requires a Pre-Cooling & PTI service line.");
            //}
        }

        // 3. International customs brokerage integrity
        if (RequiresCustomsBrokerage &&
            !_lines.Any(l => l.ServiceType is OperationalServiceType.CustomsClearanceImport or OperationalServiceType.CustomsClearanceExport))
        {
            throw new InvalidOperationException(
                "Shipment requires customs brokerage, but no customs clearance line is present.");
        }
    }
}

public record QuotationTotals(string Currency, decimal Buying, decimal Selling)
{
    public decimal Margin => Selling - Buying;
    public decimal MarginPercent => Selling == 0m ? 0m : Math.Round(Margin / Selling * 100m, 2);
}

// Domain events
public record QuotationCreated(Guid Id, Guid CustomerId) : IDomainEvent;
public record QuotationSubmittedForApproval(Guid Id, string Reason) : IDomainEvent;
public record QuotationApproved(Guid Id, string ApprovedBy) : IDomainEvent;
public record QuotationIssued(Guid Id, DateTimeOffset ValidUntil) : IDomainEvent;
public record QuotationExpired(Guid Id) : IDomainEvent;
public record QuotationAccepted(Guid Id, Guid CustomerId) : IDomainEvent;
public record QuotationRejected(Guid Id, string RejectedBy, string Reason) : IDomainEvent;
public record QuotationUpdated(Guid Id) : IDomainEvent;
