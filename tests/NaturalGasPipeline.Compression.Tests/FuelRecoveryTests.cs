using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;
using Xunit.Abstractions;

namespace NaturalGasPipeline.Compression.Tests;

public class FuelRecoveryTests(ITestOutputHelper output)
{
    private static readonly GasMixture Fuel = new() { Components = { StandardGasComponents.Methane } };
    private static readonly CompressorDriver Driver = CompressorDriver.GasTurbine(.36, 50e6);
    private static readonly Power Load = Power.FromMegawatts(9);
    private static readonly FuelRecoverySettings Design = new(6e6, 4e6, 315, .8, .96, 320, 700, 420, 5000);

    [Fact]
    public void ExpansionAndReheat_CloseMolarEnergyAndEntropyBalances()
    {
        var model = new Aga8DetailModel(Fuel);
        var inlet = model.Properties(315, 6000);
        var ideal = Driver.EvaluateRecovery(Load, Fuel, Design with { IsentropicEfficiency = 1 });
        var result = Driver.EvaluateRecovery(Load, Fuel, Design);
        output.WriteLine(result.ToString());
        var outlet = model.Properties(result.OutletTemperatureK, 4000);
        Assert.Equal(inlet.Entropy, model.Properties(ideal.OutletTemperatureK, 4000).Entropy, 7);
        Assert.True(outlet.Entropy > inlet.Entropy);
        Assert.Equal(.8 * ideal.ExpanderPowerW, result.ExpanderPowerW, 5);
        Assert.Equal(.5, result.Driver.FuelMassFlow.KilogramsPerSecond, 10);
        double n = 500 / inlet.MolarMassGramsPerMole;
        Assert.Equal(n * (inlet.Enthalpy - outlet.Enthalpy) * .96, result.ExpanderPowerW, 4);
        Assert.Equal(n * (model.Properties(320, 4000).Enthalpy - outlet.Enthalpy), result.RecoveredHeatW, 4);
        Assert.Equal(0, result.ExternalHeatW);
        Assert.Equal((9e6 + result.ExpanderPowerW) / 25e6, result.UsefulEfficiency, 10);
        Assert.True(result.UsefulEfficiency > result.BaselineEfficiency);
    }

    [Fact]
    public void DiluteGasSmallRatio_ApproachesIdealReversibleWork()
    {
        var result = Driver.EvaluateRecovery(Load, Fuel, Design with
        {
            InletPressurePa = 1000, OutletPressurePa = 999, MechanicalEfficiency = 1, IsentropicEfficiency = 1
        });
        double specificGasConstant = 8.31451 * 1000 / new Aga8DetailModel(Fuel).MolarMassGramsPerMole;
        double firstOrderWork = .5 * specificGasConstant * 315 * .001;
        Assert.InRange(result.ExpanderPowerW / firstOrderWork, .999, 1.001);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(5000)]
    public void ExhaustAndTrim_SupplyExactlyHeatingDemand(double capacity)
    {
        var cold = Driver.EvaluateRecovery(Load, Fuel, Design with { ExhaustTemperatureK = 420 });
        var result = Driver.EvaluateRecovery(Load, Fuel, Design with { ExhaustCapacityRateWPerK = capacity });
        Assert.Equal(Math.Min(capacity * 280, cold.ExternalHeatW), result.RecoveredHeatW, 6);
        Assert.Equal(result.RecoveredHeatW, capacity * (700 - result.StackTemperatureK), 6);
        Assert.Equal(cold.ExternalHeatW, result.RecoveredHeatW + result.ExternalHeatW, 6);
        Assert.Equal(cold.UsefulEfficiency, result.BaselineEfficiency, 10);
        Assert.InRange(result.StackTemperatureK, 420, 700);
    }

    [Fact]
    public void RecoveryCannotExceedRejectedEnergy()
    {
        var driver = CompressorDriver.GasTurbine(.9999, 50e6);
        var result = driver.EvaluateRecovery(Load, Fuel, Design);
        Assert.Equal(9e6 / .9999 - 9e6, result.RecoveredHeatW, 6);
        Assert.True(result.ExternalHeatW > 0);
    }

    [Fact]
    public void OffAndBypass_DoNotCreateEnergy()
    {
        var off = Driver.EvaluateRecovery(Power.Zero, Fuel, Design);
        Assert.Equal(0, off.ExpanderPowerW + off.RecoveredHeatW + off.ExternalHeatW);
        Assert.Equal(0, off.UsefulEfficiency);
        var bypass = Driver.EvaluateRecovery(Load, Fuel, Design with { OutletPressurePa = 6e6, TargetTemperatureK = 315 });
        Assert.Equal(315, bypass.OutletTemperatureK);
        Assert.Equal(0, bypass.ExpanderPowerW + bypass.RecoveredHeatW + bypass.ExternalHeatW);
        Assert.Equal(.36, bypass.UsefulEfficiency, 10);
    }

    [Fact]
    public void FlagsExtrapolatedTemperatures()
    {
        Assert.True(Driver.EvaluateRecovery(Load, Fuel, Design with { TargetTemperatureK = 360 }).OutsideNormalRange);
    }

    [Fact]
    public void InvalidOrIncompatibleInputsFail()
    {
        foreach (var invalid in new[]
        {
            Design with { OutletPressurePa = 7e6 }, Design with { OutletPressurePa = 0 },
            Design with { InletTemperatureK = double.NaN }, Design with { TargetTemperatureK = 250 },
            Design with { MinimumStackTemperatureK = 300 }, Design with { ExhaustTemperatureK = 400 },
            Design with { IsentropicEfficiency = 0 }, Design with { MechanicalEfficiency = 1.01 },
            Design with { ExhaustCapacityRateWPerK = -1 }, Design with { ExhaustCapacityRateWPerK = double.PositiveInfinity }
        })
            Assert.ThrowsAny<ArgumentException>(() => Driver.EvaluateRecovery(Load, Fuel, invalid));
        Assert.Throws<InvalidOperationException>(() => CompressorDriver.Electric(.9).EvaluateRecovery(Load, Fuel, Design));
    }
}
