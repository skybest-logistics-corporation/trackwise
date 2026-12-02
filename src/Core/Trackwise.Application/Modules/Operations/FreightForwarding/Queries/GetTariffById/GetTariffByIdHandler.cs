// ─────────────────────────────────────────────
// GetTariffByIdHandler.cs
// ─────────────────────────────────────────────
using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Modules.MasterData.Common;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries;

internal sealed class GetTariffByIdHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<GetTariffByIdQuery, Result<TariffDto>>
{
    public async Task<Result<TariffDto>> Handle(GetTariffByIdQuery req, CancellationToken ct)
    {
        // 1. Project Tariff header
        var tariff = await tenantUow.Repository<Tariff>()
            .Query()
            .AsNoTracking()
            .Where(t => t.Id == req.Id)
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
                CreatedAt = t.CreatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (tariff is null)
        {
            return Result<TariffDto>.Fail($"Tariff with ID '{req.Id}' not found.");
        }

        // 2. Project Rates with Carrier Origin metadata (avoids Cartesian explosion with History)
        var isSellTariff = tariff.Direction == TariffDirection.Sell;

        tariff.Rates = await tenantUow.Repository<TariffRate>()
            .Query()
            .AsNoTracking()
            .Where(r => r.TariffId == req.Id)
            .OrderBy(r => r.ChargeCode == null ? string.Empty : r.ChargeCode.Code)
            .Select(r => new TariffRateDto
            {
                Id = r.Id,
                TariffId = r.TariffId,
                ChargeCodeId = r.ChargeCodeId,
                ChargeCode = r.ChargeCode == null ? null : new ChargeCodeDto
                {
                    Id = r.ChargeCode.Id,
                    Code = r.ChargeCode.Code,
                    Name = r.ChargeCode.Name,
                    Category = r.ChargeCode.Category,
                    DefaultUnit = r.ChargeCode.DefaultUnit,
                    IsActive = r.ChargeCode.IsActive
                },
                SourceTariffRateId = r.SourceTariffRateId,
                SourceTariffId = r.SourceTariffRate == null ? null : r.SourceTariffRate.TariffId,
                SourceTariffName = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.Name
                    : null,
                SourceTariffVersion = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.Version
                    : null,
                SourceTariffCurrency = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.Currency
                    : null,
                SourceTariffIsActive = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.IsActive
                    : null,
                SourceContractRef = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.ContractRef
                    : null,
                SourceCarrierId = r.SourceTariffRate != null && r.SourceTariffRate.Tariff != null
                    ? r.SourceTariffRate.Tariff.CarrierId
                    : null,
                SourceCarrierCode = r.SourceTariffRate != null &&
                                    r.SourceTariffRate.Tariff != null &&
                                    r.SourceTariffRate.Tariff.Carrier != null
                    ? r.SourceTariffRate.Tariff.Carrier.Code
                    : null,
                SourceCarrierName = r.SourceTariffRate != null &&
                                    r.SourceTariffRate.Tariff != null &&
                                    r.SourceTariffRate.Tariff.Carrier != null
                    ? r.SourceTariffRate.Tariff.Carrier.Name
                    : null,
                IsPureSellingCharge = isSellTariff && r.SourceTariffRateId == null,
                AutoSyncWithSource = r.AutoSyncWithSource,
                LastSyncedAt = r.LastSyncedAt,
                MarkupType = r.MarkupType,
                MarkupValue = r.MarkupValue,
                PricingModel = r.PricingModel,
                EstimatedBuyingAmount = r.EstimatedBuyingAmount,
                BaseAmount = r.BaseAmount,
                Unit = r.Unit,
                Minimum = r.Minimum,
                Maximum = r.Maximum,
                FreeDays = r.FreeDays,
                RateAfterFreeDays = r.RateAfterFreeDays,
                BuyingRateAfterFreeDays = r.BuyingRateAfterFreeDays,
                Percentage = r.Percentage,
                PercentageBase = r.PercentageBase,
                BreakpointJson = r.BreakpointJson,
                BreakpointMode = r.BreakpointMode
            })
            .ToListAsync(ct);

        tariff.RateCount = tariff.Rates.Count;
        tariff.LinkedRateCount = isSellTariff ? tariff.Rates.Count(r => r.SourceTariffRateId.HasValue) : 0;
        tariff.PureSellingRateCount = isSellTariff ? tariff.Rates.Count(r => !r.SourceTariffRateId.HasValue) : 0;

        // 3. Project History
        tariff.History = await tenantUow.Repository<TariffHistory>()
            .Query()
            .AsNoTracking()
            .Where(h => h.TariffId == req.Id)
            .OrderByDescending(h => h.CreatedAt)
            .Select(h => new TariffHistoryDto
            {
                Id = h.Id,
                TariffId = h.TariffId,
                OldVersion = h.OldVersion,
                NewVersion = h.NewVersion,
                ChangedBy = h.ChangedBy,
                ChangeReason = h.ChangeReason,
                CreatedAt = h.CreatedAt
            })
            .ToListAsync(ct);

        // 4. Resolve soft-deletable ContainerType past the global query filter
        var containerTypes = await ContainerTypeLookup.ResolveAsync(
            tenantUow, [tariff.ContainerTypeId], ct);

        if (tariff.ContainerTypeId is { } typeId
            && containerTypes.TryGetValue(typeId, out var type))
        {
            tariff.ContainerTypeCode = type.Code;
            tariff.ContainerTypeName = type.Name;
        }

        return Result<TariffDto>.Ok(tariff);
    }
}
