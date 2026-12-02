using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.CurrentUser;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.CreateQuotation;
using Trackwise.Application.Modules.Operations.FreightForwarding.Services;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Domain.Primitives.ValueObjects;
using Trackwise.Mappings;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.UpdateQuotation;

internal sealed class UpdateQuotationHandler(
    ITenantUnitOfWork tenantUow,
    IQuotationRatingEngine ratingEngine,
    IFxRateService fxRateService,
    ICurrentUserService currentUserService)
    : IAppRequestHandler<UpdateQuotationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(UpdateQuotationCommand request, CancellationToken ct)
    {
        var req = request.Data;

        var customerRepo = tenantUow.Repository<Customer>();
        var branchRepo = tenantUow.Repository<Branch>();
        var locationRepo = tenantUow.Repository<Location>();
        var quotationRepo = tenantUow.Repository<Quotation>();
        var terminalRepo = tenantUow.Repository<Terminal>();

        // 1. Load the existing quotation (with lines, since we reprice)
        var quotation = await quotationRepo.Query()
            //.Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, ct);

        if (quotation is null)
            return Result<Guid>.Fail($"Quotation '{request.Id}' not found.", ErrorCodes.NotFound);

        // 2. Only drafts are editable
        if (quotation.Status != QuotationStatus.Draft)
            return Result<Guid>.Fail($"Only draft quotations can be edited (current status: {quotation.Status}).", ErrorCodes.QuotationNotDraft);

        // 3. Customer
        if (await customerRepo.GetByIdAsync(req.CustomerId, ct) is null)
            return Result<Guid>.Fail($"Customer with ID '{req.CustomerId}' not found.", ErrorCodes.NotFound);

        // 4. Branch
        if (await branchRepo.GetByIdAsync(req.BranchId, ct) is null)
            return Result<Guid>.Fail($"Branch with ID '{req.BranchId}' not found.", ErrorCodes.NotFound);

        // 5. Route shape follows TransportMode + ServiceScope (NOT FreightMode):
        //      Road     → stop-by-stop lane.
        //      Non-road → POL/POD main carriage, plus pickup/delivery doors per ServiceScope.
        var isRoad = req.Mode == TransportMode.Road;
        var serviceScope = isRoad ? ServiceScope.DoorToDoor : req.ServiceScope;

        List<RouteStopDto> stopDtos = [];
        decimal totalDistanceKm = 0m;
        Guid? pol = null;
        Guid? pod = null;
        Guid? pickupLocationId = null;
        Guid? deliveryLocationId = null;

        if (isRoad)
        {
            if (req.Lane is null)
                return Result<Guid>.Fail("Lane routing information is required for Road transport.", ErrorCodes.RouteTooFewStops);

            stopDtos = QuotationRouteResolver.ResolveStops(req.Lane);
            if (stopDtos.Count < 2)
                return Result<Guid>.Fail("A quote transit route must contain at least two stops (Origin and Destination).", ErrorCodes.RouteTooFewStops);

            var locationIds = stopDtos.Select(s => s.LocationId).Distinct().ToList();
            var locations = await locationRepo.Query()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, ct);

            var locationError = QuotationRouteResolver.ValidateLocations(locationIds, locations, req.CustomerId);
            if (locationError is not null)
                return Result<Guid>.Fail(locationError);

            foreach (var locId in locationIds)
            {
                var usableError = QuotationLocationRules.ValidateUsable(locations[locId], req.CustomerId);
                if (usableError is not null)
                    return Result<Guid>.Fail(usableError);
            }

            decimal laneDistanceKm = req.Lane.TotalDistanceKm ?? 0m;
            if (laneDistanceKm <= 0m)
            {
                var calculated = QuotationRouteResolver.CalculateRouteDistance(stopDtos, locations);
                if (calculated is null)
                    return Result<Guid>.Fail(
                        "Distance could not be auto-calculated because one or more stop locations lack surveyed GPS coordinates. Please specify TotalDistanceKm explicitly.", ErrorCodes.DistanceNotCalculable);
                laneDistanceKm = calculated.Value;
            }

            totalDistanceKm = laneDistanceKm;
        }
        else
        {
            if (req.Lane is not null)
                return Result<Guid>.Fail("A route lane applies to Road transport only; use pickup/delivery locations for door legs.", ErrorCodes.RouteTooFewStops);

            if (!req.PolId.HasValue || !req.PodId.HasValue)
                return Result<Guid>.Fail("POL and POD are required for non-road transport.", ErrorCodes.RouteTooFewStops);

            pol = req.PolId;
            pod = req.PodId;

            // Main carriage terminals
            var terminalIds = new[] { pol.Value, pod.Value }.Distinct().ToList();
            var terminals = await terminalRepo.Query()
                .Where(t => terminalIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, ct);

            var portError = QuotationRouteResolver.ValidateTerminals(pol, pod, terminals);
            if (portError is not null)
                return Result<Guid>.Fail(portError);

            // Door legs, as demanded by the service scope
            if (serviceScope.HasOriginLeg() && !req.PickupLocationId.HasValue)
                return Result<Guid>.Fail($"{serviceScope} requires a pickup location.", ErrorCodes.RouteTooFewStops);
            if (!serviceScope.HasOriginLeg() && req.PickupLocationId.HasValue)
                return Result<Guid>.Fail($"{serviceScope} has no origin leg; remove the pickup location.", ErrorCodes.RouteTooFewStops);

            if (serviceScope.HasDestinationLeg() && !req.DeliveryLocationId.HasValue)
                return Result<Guid>.Fail($"{serviceScope} requires a delivery location.", ErrorCodes.RouteTooFewStops);
            if (!serviceScope.HasDestinationLeg() && req.DeliveryLocationId.HasValue)
                return Result<Guid>.Fail($"{serviceScope} has no destination leg; remove the delivery location.", ErrorCodes.RouteTooFewStops);

            var doorIds = new[] { req.PickupLocationId, req.DeliveryLocationId }
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            if (doorIds.Count > 0)
            {
                var doors = await locationRepo.Query()
                    .Where(l => doorIds.Contains(l.Id))
                    .ToDictionaryAsync(l => l.Id, ct);

                var doorError = QuotationRouteResolver.ValidateLocations(doorIds, doors, req.CustomerId);
                if (doorError is not null)
                    return Result<Guid>.Fail(doorError);

                foreach (var doorId in doorIds)
                {
                    var usableError = QuotationLocationRules.ValidateUsable(doors[doorId], req.CustomerId);
                    if (usableError is not null)
                        return Result<Guid>.Fail(usableError);
                }
            }

            pickupLocationId = req.PickupLocationId;
            deliveryLocationId = req.DeliveryLocationId;
        }

        // 6. Apply changes through the aggregate, then reprice
        try
        {
            // Only road quotations carry a real stop-by-stop LaneTransit.
            LaneTransit? lane = null;
            if (isRoad)
            {
                var routeStops = stopDtos
                    .OrderBy(s => s.Sequence)
                    .Select(s => RouteStop.Create(s.Sequence, s.LocationId, s.Type,
                        s.WindowStart, s.WindowEnd, s.Instructions))
                    .ToList();

                lane = new LaneTransit(routeStops, totalDistanceKm);
            }

            CargoSpecification? cargoSpec = null;
            decimal? cargoValuePhp = null;

            if (req.Cargo is not null)
            {
                var cargoCurrency = !string.IsNullOrWhiteSpace(req.Cargo.DeclaredCargoValueCurrency)
                    ? req.Cargo.DeclaredCargoValueCurrency.Trim().ToUpperInvariant()
                    : req.Currency.Trim().ToUpperInvariant(); // fall back to the quotation's currency

                cargoSpec = CargoSpecification.Create(
                    req.Cargo.Commodity,
                    req.Cargo.TotalWeightKg,
                    req.Cargo.PalletCount,
                    new Money { Amount = req.Cargo.DeclaredCargoValueAmount, Currency = cargoCurrency },
                    req.Cargo.RequiresActiveRefrigeration);

                // 6b. The high-value approval rule is evaluated in PHP. The PHP value is ALWAYS computed
                //     here, server-side. Never accept it from the client, or approval can be bypassed.
                //     (PHP cargo needs no conversion; zero-value cargo needs none either.)
                var declared = cargoSpec.DeclaredCargoValue;
                if (declared.Amount > 0m &&
                    !string.Equals(declared.Currency, "PHP", StringComparison.OrdinalIgnoreCase))
                {
                    var rate = await fxRateService.GetRateAsync(declared.Currency, "PHP", ct);
                    if (rate is null or <= 0m)
                    {
                        return Result<Guid>.Fail(
                            $"No {declared.Currency} to PHP exchange rate is available, so the cargo value cannot be assessed for approval.");
                    }

                    cargoValuePhp = Math.Round(declared.Amount * rate.Value, 2);
                }
                else
                {
                    cargoValuePhp = declared.Amount;
                }
            }

            TemperatureControl? tempSpec = req.TemperatureSpec is null
                ? null
                : TemperatureControl.Create(
                    req.TemperatureSpec.Zone,
                    req.TemperatureSpec.SetpointCelsius,
                    req.TemperatureSpec.AllowableVarianceCelsius,
                    req.TemperatureSpec.Compliance,
                    req.TemperatureSpec.RequiresContinuousTelematics);

            // Clear first: UpdateDetails refuses a currency change while lines exist.
            //quotation.ClearLines();

            quotation.UpdateDetails(
                customerId: req.CustomerId,
                branchId: req.BranchId,
                currency: req.Currency,
                mode: req.Mode,
                freightMode: req.FreightMode,
                shipmentType: req.ShipmentType,
                incoterm: req.Incoterm,
                lane: lane,
                updatedBy: currentUserService.GetUserName(),
                cargoSpec: cargoSpec,
                tempSpec: tempSpec,
                isHazardous: req.IsHazardous,
                requiresCustomsBrokerage: req.RequiresCustomsBrokerage,
                notes: req.Notes,
                declaredCargoValuePhp: cargoValuePhp,
                polId: pol,
                podId: pod,
                serviceScope: serviceScope,
                pickupLocationId: pickupLocationId,
                deliveryLocationId: deliveryLocationId);

            await ratingEngine.AutoPriceAsync(quotation, customerContractId: null, ct);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Result<Guid>.Fail(ex.Message);
        }

        await tenantUow.SaveChangesAsync(ct);
        return Result<Guid>.Ok(quotation.Id);
    }
}
