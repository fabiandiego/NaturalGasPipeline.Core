using Xunit;

namespace NaturalGasPipeline.Compression.Tests;

public class BraytonCycleTests
{
    [Fact]
    public void IdealCycle_HasAnalyticTemperaturesAndMassRatio()
    {
        // R/Cp = 1/4, PR=16. With f=0.02 and 1 kg/s air, gross 612 kW, compression 300 kW.
        var model = new BraytonCycle(300, 100000, 16, 1200, 1, 1, 1, 1, 0,
            1000, 1000, 250, 250);
        var duty = model.Solve(312000, 30_901_850, 17, 0, 0);
        Assert.Equal(600, duty.CompressorOutletK, 8);
        Assert.Equal(600, duty.ExhaustK, 8);
        Assert.Equal(1, duty.AirKgS, 10);
        Assert.Equal(.02, duty.FuelKgS, 10);
        Assert.Equal(1020, duty.ExhaustCapacityWPerK, 8);
        Assert.Equal(0, duty.EnergyResidualW, 7);
    }

    [Fact]
    public void EnergyClosesAndBackpressureCostsFuel()
    {
        var cycle = new BraytonCycle();
        var baseline = cycle.Solve(2e6, 48e6, 17, 0, 0);
        var heated = cycle.Solve(2e6, 48e6, 17, 100000, 0);
        var restricted = cycle.Solve(2e6, 48e6, 17, 0, 5000);
        Assert.True(heated.FuelKgS < baseline.FuelKgS);
        Assert.True(restricted.FuelKgS > baseline.FuelKgS);
        foreach (var d in new[] { baseline, heated, restricted })
        {
            Assert.Equal(d.AirKgS + d.FuelKgS, d.ExhaustKgS, 10);
            Assert.Equal(2e6, d.TurbineW - d.AirCompressorW - d.ShaftLossW, 6);
            Assert.Equal(0, d.EnergyResidualW, 6);
        }
    }

    [Fact]
    public void InvalidOrImpossibleCyclesAreRejected()
    {
        var model = new BraytonCycle();
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Solve(0, 48e6, 17, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Solve(1, 48e6, 17, double.NaN, 0));
        Assert.Throws<InvalidOperationException>(() => model.Solve(1, 48e6, 17, 0, 2e6));
        Assert.Throws<InvalidOperationException>(() => model.Solve(1, 48e6, 1000, 0, 0));
        Assert.Throws<InvalidOperationException>(() => new BraytonCycle(ShaftEfficiency: .01).Solve(1, 48e6, 17, 0, 0));
    }
}
