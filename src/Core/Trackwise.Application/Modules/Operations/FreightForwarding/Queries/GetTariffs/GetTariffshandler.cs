// ─────────────────────────────────────────────
// GetTariffsHandler.cs
// ─────────────────────────────────────────────
using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Modules.MasterData.Common;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries;

internal sealed class GetTariffsHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<GetTariffsQuery, PagedResult<TariffDto>>
{
    public async Task<PagedResult<TariffDto>> Handle(GetTariffsQuery req, CancellationToken ct)
    {
        var page = Math.Max(1, req.Page);
        var pageSize = Math.Clamp(req.PageSize, 1, 200);

        var query = tenantUow.Repository<Tariff>().Query().AsNoTracking();

        if (req.Direction.HasValue)
            query = query.Where(t => t.Direction == req.Direction.Value);

        if (req.IsActive.HasValue)
            query = query.Where(t => t.IsActive == req.IsActive.Value);
        else if (req.OnlyActive)
            query = query.Where(t => t.IsActive);

        if (req.AutoSyncWithSource.HasValue)
            query = query.Where(t => t.AutoSyncWithSource == req.AutoSyncWithSource.Value);

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var search = req.Search.Trim().ToLower();
            query = query.Where(t =>
                t.Name.ToLower().Contains(search) ||
                (t.ContractRef != null && t.ContractRef.ToLower().Contains(search)) ||
                (t.Customer != null && t.Customer.Name.ToLower().Contains(search)) ||
                (t.Carrier != null && (t.Carrier.Name.ToLower().Contains(search) || t.Carrier.Code.ToLower().Contains(search))) ||
                (t.OriginLane != null && t.OriginLane.ToLower().Contains(search)) ||
                (t.DestinationLane != null && t.DestinationLane.ToLower().Contains(search)) ||
                t.Currency.ToLower().Contains(search));
        }

        if (req.Mode.HasValue)
            query = query.Where(t => t.Mode == req.Mode.Value);

        if (req.TruckType.HasValue)
            query = query.Where(t => t.TruckType == req.TruckType.Value);

        if (req.TonnageClass.HasValue)
            query = query.Where(t => t.TonnageClass == req.TonnageClass.Value);

        if (req.ServiceLevel.HasValue)
            query = query.Where(t => t.ServiceLevel == req.ServiceLevel.Value);

        // Matches header CarrierId (Buying Tariffs) OR linked line CarrierId (Multi-carrier Selling Tariffs)
        if (req.CarrierId.HasValue)
        {
            var carrierId = req.CarrierId.Value;
            query = query.Where(t =>
                t.CarrierId == carrierId ||
                (t.Direction == TariffDirection.Sell &&
                 t.Rates.Any(r => r.SourceTariffRate != null &&
                                  r.SourceTariffRate.Tariff != null &&
                                  r.SourceTariffRate.Tariff.CarrierId == carrierId)));
        }

        if (!string.IsNullOrWhiteSpace(req.ContractRef))
        {
            var contractRef = req.ContractRef.Trim();
            query = query.Where(t => t.ContractRef == contractRef);
        }

        if (req.CustomerId.HasValue)
            query = query.Where(t => t.CustomerId == req.CustomerId.Value);

        if (!string.IsNullOrWhiteSpace(req.OriginLane))
        {
            var origin = req.OriginLane.Trim();
            query = query.Where(t => t.OriginLane == origin);
        }

        if (!string.IsNullOrWhiteSpace(req.DestinationLane))
        {
            var destination = req.DestinationLane.Trim();
            query = query.Where(t => t.DestinationLane == destination);
        }

        if (req.EffectiveOn.HasValue)
        {
            var date = req.EffectiveOn.Value;
            query = query.Where(t =>
                t.EffectiveFrom <= date &&
                (t.EffectiveTo == null || t.EffectiveTo >= date));
        }

        var totalItems = await query.CountAsync(ct);

        var tariffs = await query
            .OrderByDescending(t => t.EffectiveFrom)
            .ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TariffDto
            {
                Id = t.Id,
                Name = t.Name,
                Direction = t.Direction,
                Mode = t.Mode,
                ServiceLevel = t.ServiceLevel,
                CarrierId = t.CarrierId,
                CarrierCode = t.Carrier == null ? null : t.Carrier.Code,
                CarrierName = t.Carrier == null ? null : t.Carrier.Name,
                ContractRef = t.ContractRef,
                CustomerId = t.CustomerId,
                CustomerName = t.Customer == null ? null : t.Customer.Name,
                OriginLane = t.OriginLane,
                DestinationLane = t.DestinationLane,
                TruckType = t.TruckType,
                TonnageClass = t.TonnageClass,
                ContainerTypeId = t.ContainerTypeId,
                EffectiveFrom = t.EffectiveFrom,
                EffectiveTo = t.EffectiveTo,
                Version = t.Version,
                SupersedesTariffId = t.SupersedesTariffId,
                Currency = t.Currency,
                IsActive = t.IsActive,
                AutoSyncWithSource = t.AutoSyncWithSource,
                CreatedAt = t.CreatedAt,
                RateCount = t.Rates.Count,
                LinkedRateCount = t.Direction == TariffDirection.Sell
                    ? t.Rates.Count(r => r.SourceTariffRateId != null)
                    : 0,
                PureSellingRateCount = t.Direction == TariffDirection.Sell
                    ? t.Rates.Count(r => r.SourceTariffRateId == null)
                    : 0
            })
            .ToListAsync(ct);

        // Resolve soft-deletable ContainerTypes past the global query filter
        var containerTypes = await ContainerTypeLookup.ResolveAsync(
            tenantUow, tariffs.Select(t => t.ContainerTypeId), ct);

        foreach (var tariff in tariffs)
        {
            if (tariff.ContainerTypeId is { } typeId
                && containerTypes.TryGetValue(typeId, out var type))
            {
                tariff.ContainerTypeCode = type.Code;
                tariff.ContainerTypeName = type.Name;
            }
        }

        return PagedResult<TariffDto>.Ok(tariffs, totalItems, pageSize);
    }
}
