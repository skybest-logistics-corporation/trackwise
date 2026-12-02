using Trackwise.Domain.Entities;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Xunit;

namespace Trackwise.Application.Tests.Operations;

public class TariffTests
{
    private static readonly Guid HighCube40 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Reefer40 = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid CarrierAId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid CarrierBId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public void Create_SellTariff_SetsDirectionAndInitialVersion()
    {
        var tariff = Tariff.Create(
            direction: TariffDirection.Sell,
            mode: FreightMode.Import,
            serviceLevel: ServiceLevel.Standard,
            name: "Asia-US Tariff",
            currency: "usd",
            originLane: "CNSHA",
            destinationLane: "USLAX",
            truckType: null,
            tonnageClass: null,
            containerTypeId: HighCube40,
            carrierId: null,
            effectiveFrom: new DateOnly(2026, 1, 1),
            contractRef: null,
            autoSyncWithSource: true);

        Assert.Equal(TariffDirection.Sell, tariff.Direction);
        Assert.Equal("Asia-US Tariff", tariff.Name);
        Assert.Equal(FreightMode.Import, tariff.Mode);
        Assert.Equal(ServiceLevel.Standard, tariff.ServiceLevel);
        Assert.Equal("USD", tariff.Currency);
        Assert.Equal("CNSHA", tariff.OriginLane);
        Assert.Equal("USLAX", tariff.DestinationLane);
        Assert.Equal(HighCube40, tariff.ContainerTypeId);
        Assert.Null(tariff.CarrierId);
        Assert.True(tariff.AutoSyncWithSource);
        Assert.Equal(1, tariff.Version);
        Assert.True(tariff.IsActive);
        Assert.Contains(tariff.DomainEvents, item => item is TariffCreated);
    }

    [Fact]
    public void Create_BuyTariffWithoutCarrier_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Tariff.Create(
                direction: TariffDirection.Buy,
                mode: FreightMode.Import,
                serviceLevel: ServiceLevel.Standard,
                name: "Invalid Buy Tariff",
                currency: "USD",
                originLane: "CNSHA",
                destinationLane: "PHMNL",
                truckType: null,
                tonnageClass: null,
                containerTypeId: HighCube40,
                carrierId: null,
                effectiveFrom: new DateOnly(2026, 1, 1),
                contractRef: null));
    }

    [Fact]
    public void UpdateDetails_ChangesDetailsAndKeepsVersion()
    {
        var tariff = CreateSellTariff();

        tariff.UpdateDetails(
            mode: FreightMode.Export,
            serviceLevel: ServiceLevel.Express,
            name: "Updated Tariff",
            currency: "eur",
            effectiveFrom: new DateOnly(2026, 2, 1),
            effectiveTo: new DateOnly(2026, 12, 31),
            isActive: false,
            originLane: "USLAX",
            destinationLane: "CNSHA",
            truckType: null,
            tonnageClass: null,
            containerTypeId: Reefer40,
            carrierId: null,
            customerId: null,
            contractRef: null);

        Assert.Equal("Updated Tariff", tariff.Name);
        Assert.Equal(FreightMode.Export, tariff.Mode);
        Assert.Equal(ServiceLevel.Express, tariff.ServiceLevel);
        Assert.Equal("EUR", tariff.Currency);
        Assert.Equal(new DateOnly(2026, 2, 1), tariff.EffectiveFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), tariff.EffectiveTo);
        Assert.Equal("USLAX", tariff.OriginLane);
        Assert.Equal("CNSHA", tariff.DestinationLane);
        Assert.Equal(Reefer40, tariff.ContainerTypeId);
        Assert.Equal(1, tariff.Version);
        Assert.False(tariff.IsActive);
        Assert.False(tariff.AutoSyncWithSource);
        Assert.Contains(tariff.DomainEvents, item => item is TariffUpdated);
        Assert.Contains(tariff.DomainEvents, item => item is TariffDeactivated);
    }

    [Fact]
    public void AddRate_PureSellingCharge_HasNoCarrierSourceAndZeroBuyingCost()
    {
        var tariff = CreateSellTariff();

        var rate = tariff.AddRate(
            chargeCodeId: Guid.NewGuid(),
            pricingModel: PricingModel.PerUnit,
            baseAmount: 150m,
            unit: "per day",
            minimum: 10m,
            maximum: 500m,
            freeDays: 5,
            rateAfterFreeDays: 150m,
            percentage: null,
            percentageBase: null,
            breakpointJson: "{\"tiers\":[]}");

        Assert.Equal(tariff.Id, rate.TariffId);
        Assert.Equal(150m, rate.BaseAmount);
        Assert.Null(rate.SourceTariffRateId);
        Assert.Null(rate.EstimatedBuyingAmount);
        Assert.True(rate.IsPureSellingCharge);
        Assert.Equal("per day", rate.Unit);
        Assert.Equal(5, rate.FreeDays);
        Assert.Equal(150m, rate.RateAfterFreeDays);
        Assert.Equal(0m, rate.ApplyBuying(10m).Amount);
        Assert.Contains(rate, tariff.Rates);
        Assert.Contains(tariff.DomainEvents, item => item is TariffRateAdded);
    }

    [Fact]
    public void AddLinkedRate_AndSyncFromSource_LinksToCarrierRateAndAppliesMarkup()
    {
        var buyTariffA = CreateBuyTariff(CarrierAId, "Maersk Buy", "USD");
        var buyTariffB = CreateBuyTariff(CarrierBId, "Evergreen Buy", "USD");
        var sellTariff = CreateSellTariff(currency: "USD", autoSyncWithSource: true);

        var oceanChargeId = Guid.NewGuid();
        var thcChargeId = Guid.NewGuid();

        var maerskOceanRate = buyTariffA.AddRate(oceanChargeId, PricingModel.PerUnit, 1_600m, "per container");
        var evergreenThcRate = buyTariffB.AddRate(thcChargeId, PricingModel.PerUnit, 130m, "per container");

        var linkedOcean = sellTariff.AddLinkedRate(maerskOceanRate, MarkupType.FixedAmount, 250m);
        var linkedThc = sellTariff.AddLinkedRate(evergreenThcRate, MarkupType.Percentage, 10m);

        Assert.Equal(maerskOceanRate.Id, linkedOcean.SourceTariffRateId);
        Assert.Equal(1_600m, linkedOcean.EstimatedBuyingAmount);
        Assert.Equal(1_850m, linkedOcean.BaseAmount);
        Assert.False(linkedOcean.IsPureSellingCharge);

        Assert.Equal(evergreenThcRate.Id, linkedThc.SourceTariffRateId);
        Assert.Equal(130m, linkedThc.EstimatedBuyingAmount);
        Assert.Equal(143m, linkedThc.BaseAmount);

        // Simulate carrier updating its buying rate and syncing linked selling rate
        maerskOceanRate.UpdateStandalone(
            chargeCodeId: null,
            pricingModel: PricingModel.PerUnit,
            baseAmount: 1_750m,
            unit: "per container",
            minimum: null,
            maximum: null,
            freeDays: null,
            rateAfterFreeDays: null,
            percentage: null,
            percentageBase: null,
            breakpointJson: null,
            breakpointMode: BreakpointMode.AllUnits);

        linkedOcean.SyncFromSource(maerskOceanRate);

        Assert.Equal(1_750m, linkedOcean.EstimatedBuyingAmount);
        Assert.Equal(2_000m, linkedOcean.BaseAmount);
        Assert.NotNull(linkedOcean.LastSyncedAt);
    }

    [Fact]
    public void CreateSuperseding_IncrementsVersionAndClonesRatesWithCarrierLinks()
    {
        var buyTariff = CreateBuyTariff(CarrierAId, "Carrier Buy v1", "USD");
        var sellTariff = CreateSellTariff(currency: "USD", autoSyncWithSource: true);
        var sourceBuyRate = buyTariff.AddRate(Guid.NewGuid(), PricingModel.Flat, 500m, "per shipment");
        sellTariff.AddLinkedRate(sourceBuyRate, MarkupType.FixedAmount, 100m);

        var superseded = Tariff.CreateSuperseding(sellTariff, new DateOnly(2026, 3, 1), null);
        foreach (var r in sellTariff.Rates)
        {
            superseded.CloneRate(r);
        }

        Assert.Equal(sellTariff.Version + 1, superseded.Version);
        Assert.Equal(sellTariff.Id, superseded.SupersedesTariffId);
        Assert.Single(superseded.Rates);
        var clonedRate = superseded.Rates.Single();
        Assert.Equal(sourceBuyRate.Id, clonedRate.SourceTariffRateId);
        Assert.Equal(500m, clonedRate.EstimatedBuyingAmount);
        Assert.Equal(600m, clonedRate.BaseAmount);
        Assert.Contains(superseded.DomainEvents, e => e is TariffSuperseded);
    }

    [Fact]
    public void RemoveRate_ActiveTariff_RemovesRateAndRaisesEvent()
    {
        var tariff = CreateSellTariff();
        var rate = tariff.AddRate(Guid.NewGuid(), PricingModel.Flat, 100m, "per shipment");

        tariff.RemoveRate(rate);

        Assert.DoesNotContain(rate, tariff.Rates);
        Assert.Contains(tariff.DomainEvents, e => e is TariffRateRemoved);
    }

    [Fact]
    public void HistoryCreate_StoresVersionTransitionAndRaisesEvent()
    {
        var tariffId = Guid.NewGuid();

        var history = TariffHistory.Create(
            tariffId: tariffId,
            oldVersion: 1,
            newVersion: 2,
            changedBy: "user-1",
            changeReason: "Updated lane");

        Assert.Equal(tariffId, history.TariffId);
        Assert.Equal(1, history.OldVersion);
        Assert.Equal(2, history.NewVersion);
        Assert.Contains(history.DomainEvents, item => item is TariffHistoryCreated);
    }

    private static Tariff CreateSellTariff(string currency = "USD", bool autoSyncWithSource = false)
    {
        return Tariff.Create(
            direction: TariffDirection.Sell,
            mode: FreightMode.Domestic,
            serviceLevel: ServiceLevel.Economy,
            name: "Test Tariff",
            currency: currency,
            originLane: "A",
            destinationLane: "B",
            truckType: null,
            tonnageClass: null,
            containerTypeId: null,
            carrierId: null,
            effectiveFrom: new DateOnly(2026, 1, 1),
            contractRef: null,
            autoSyncWithSource: autoSyncWithSource);
    }

    private static Tariff CreateBuyTariff(Guid carrierId, string name, string currency)
    {
        return Tariff.Create(
            direction: TariffDirection.Buy,
            mode: FreightMode.Import,
            serviceLevel: ServiceLevel.Standard,
            name: name,
            currency: currency,
            originLane: "CNSHA",
            destinationLane: "PHMNL",
            truckType: null,
            tonnageClass: null,
            containerTypeId: HighCube40,
            carrierId: carrierId,
            effectiveFrom: new DateOnly(2026, 1, 1),
            contractRef: "CT-001");
    }
}
