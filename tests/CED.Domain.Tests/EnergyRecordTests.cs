using CED.Domain.Entities;
using CED.Domain.Enums;

namespace CED.Domain.Tests;

public class EnergyRecordTests
{
    private static readonly Guid CommodityId = Guid.NewGuid();

    private static ConversionFactor CreateFactor(
        decimal factor = 3.6m,
        Guid? commodityId = null) =>
        new(
            commodityId ?? CommodityId,
            "GWh",
            factor,
            "SIMULATED TEST FACTOR",
            new DateOnly(2026, 1, 1));

    [Fact]
    public void NewRecord_CalculatesEnergyInTerajoules()
    {
        var record = new EnergyRecord(
            Guid.NewGuid(),
            CommodityId,
            EnergyFlowType.Production,
            10m,
            "GWh",
            CreateFactor());

        Assert.Equal(36m, record.EnergyTerajoules);
        Assert.Equal(3.6m, record.AppliedConversionFactor);
        Assert.True(record.UsedIllustrativeFactor);
    }

    [Fact]
    public void NewRecord_RejectsNegativeQuantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new EnergyRecord(
                Guid.NewGuid(),
                CommodityId,
                EnergyFlowType.Production,
                -1m,
                "GWh",
                CreateFactor()));
    }

    [Fact]
    public void NewRecord_RejectsMismatchedCommodity()
    {
        Assert.Throws<ArgumentException>(() =>
            new EnergyRecord(
                Guid.NewGuid(),
                CommodityId,
                EnergyFlowType.Production,
                10m,
                "GWh",
                CreateFactor(commodityId: Guid.NewGuid())));
    }

    [Fact]
    public void UpdateQuantity_RecalculatesEnergyUsingNewFactor()
    {
        var record = new EnergyRecord(
            Guid.NewGuid(),
            CommodityId,
            EnergyFlowType.Production,
            10m,
            "GWh",
            CreateFactor());

        var newFactor = CreateFactor(4m);

        record.UpdateQuantity(5m, newFactor);

        Assert.Equal(20m, record.EnergyTerajoules);
        Assert.Equal(4m, record.AppliedConversionFactor);
        Assert.Equal(5m, record.Quantity);
        Assert.Equal(newFactor.Id, record.ConversionFactorId);
    }

    [Fact]
    public void UpdateQuantity_RejectsNegativeQuantity()
    {
        var record = new EnergyRecord(
            Guid.NewGuid(),
            CommodityId,
            EnergyFlowType.Production,
            10m,
            "GWh",
            CreateFactor());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            record.UpdateQuantity(-1m, CreateFactor()));
    }

    [Fact]
    public void NewRecord_RejectsUndefinedEnergyFlowType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new EnergyRecord(
                Guid.NewGuid(),
                CommodityId,
                (EnergyFlowType)99,
                10m,
                "GWh",
                CreateFactor()));
    }
}
