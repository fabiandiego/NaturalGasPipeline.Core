using UnitsNet;
using Xunit;

namespace NaturalGasPipeline.Compression.Tests;

public class CompressorDriverTests
{
    [Fact]
    public void Electric_AccountsForDriveLossOnly()
    {
        var duty = CompressorDriver.Electric(0.96).Evaluate(Power.FromKilowatts(960));
        Assert.Equal(1_000_000, (double)duty.InputPower.Watts, 6);
        Assert.Equal(0, duty.FuelMassFlow.KilogramsPerSecond);
    }

    [Fact]
    public void Turbine_ConservesEnergyAcrossParallelLoads()
    {
        const double lhv = 48e6;
        var driver = CompressorDriver.GasTurbine(0.375, lhv);
        var total = driver.Evaluate(Power.FromMegawatts(9));
        Assert.Equal(24, (double)total.InputPower.Megawatts, 10);
        Assert.Equal(0.5, total.FuelMassFlow.KilogramsPerSecond, 12);
        var loads = new[] { 3, 6 }.Select(mw => driver.Evaluate(Power.FromMegawatts(mw)));
        double fuel = loads.Sum(duty => duty.FuelMassFlow.KilogramsPerSecond);
        Assert.Equal(9e6, fuel * lhv * 0.375, 6);
    }

    [Fact]
    public void OffAndLosslessLimits()
    {
        foreach (var driver in new[] { CompressorDriver.Electric(1), CompressorDriver.GasTurbine(1, 50e6) })
        {
            var off = driver.Evaluate(Power.Zero);
            Assert.Equal(0, (double)off.InputPower.Watts);
            Assert.Equal(0, off.FuelMassFlow.KilogramsPerSecond);
            Assert.Equal(1, (double)driver.Evaluate(Power.FromWatts(1)).InputPower.Watts);
            Assert.Throws<ArgumentOutOfRangeException>(() => driver.Evaluate(Power.FromWatts(-1)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsInvalidParameters(double invalid)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressorDriver.Electric(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressorDriver.GasTurbine(invalid, 50e6));
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressorDriver.GasTurbine(0.4, invalid));
    }

    [Fact]
    public void RejectsImpossibleEfficiencyAndOverflow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressorDriver.Electric(1.001));
        var driver = CompressorDriver.GasTurbine(0.4, double.Epsilon);
        Assert.Throws<OverflowException>(() => driver.Evaluate(Power.FromWatts(1)));
    }
}
