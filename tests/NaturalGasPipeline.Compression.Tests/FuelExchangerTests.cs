using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;
using Xunit.Abstractions;

namespace NaturalGasPipeline.Compression.Tests;

public class FuelExchangerTests(ITestOutputHelper log)
{
    private static readonly GasMixture Fuel = new() { Components = { StandardGasComponents.Methane } };
    private static readonly CompressorDriver Driver = CompressorDriver.GasTurbine(.36, 50e6);
    private static readonly Power Load = Power.FromMegawatts(9);
    private static readonly FuelRecoverySettings Design = new(6e6, 4e6, 315, .8, .96, 320, 700, 420, 5000);
    private static readonly FuelExchanger Heater = new(40, .2, 200000);

    private static FuelRecoveryDuty Run(FuelExchanger unit) =>
        Driver.EvaluateRecovery(Load, Fuel, Design.WithExchanger(unit));

    [Fact]
    public void PartialArea_MatchesIndependentSegmentedLmtd()
    {
        var result = Run(Heater);
        log.WriteLine(result.ToString());
        var hx = result.Exchanger!;
        Assert.Equal(4.2e6, hx.ExpanderOutletPressurePa);
        var gas = new Aga8DetailModel(Fuel);
        var expanded = gas.Properties(result.OutletTemperatureK, 4200);
        double n = 500 / gas.MolarMassGramsPerMole;
        double H(double t) => gas.Properties(t, 4000).Enthalpy;
        Assert.InRange(Math.Abs(expanded.Enthalpy - H(hx.HeaterInletTemperatureK)), 0, 1e-7);
        Assert.Equal(n * (H(320) - H(hx.HeaterOutletTemperatureK)), result.ExternalHeatW, 5);
        Assert.Equal(n * (H(hx.HeaterOutletTemperatureK) - expanded.Enthalpy), result.RecoveredHeatW, 5);
        Assert.Equal((700 - result.StackTemperatureK) * 5000, result.RecoveredHeatW, 6);
        Assert.True(result.ExpanderPowerW < Driver.EvaluateRecovery(Load, Fuel, Design).ExpanderPowerW);
        Assert.True(result.ExternalHeatW > 0 && result.RecoveredHeatW > 0);
        Assert.True(hx.RequiredAreaM2 > .2);

        // Independent local LMTDs using enthalpy increments, not Cp quadrature.
        double ReferenceArea(double end)
        {
            double area = 0, last = hx.HeaterInletTemperatureK, hEnd = H(end);
            double Approach(double t) => 700 - n * (hEnd - H(t)) / 5000 - t;
            for (int i = 1; i <= 256; i++)
            {
                double next = hx.HeaterInletTemperatureK + (end - hx.HeaterInletTemperatureK) * i / 256;
                double a = Approach(last), b = Approach(next);
                double lmtd = (a - b) / Math.Log(a / b);
                area += n * (H(next) - H(last)) / (40 * lmtd);
                last = next;
            }
            return area;
        }
        Assert.Equal(.2, ReferenceArea(hx.HeaterOutletTemperatureK), 6);
        Assert.Equal(hx.RequiredAreaM2!.Value, ReferenceArea(320), 6);
    }

    [Fact]
    public void ZeroAreaAndFullArea_BoundTrimAndRecoverIdealCase()
    {
        var ideal = Driver.EvaluateRecovery(Load, Fuel, Design);
        Assert.Null(ideal.Exchanger);
        var empty = Run(new FuelExchanger(40, 0, 0));
        Assert.Equal(0, empty.RecoveredHeatW);
        Assert.Equal(ideal.RecoveredHeatW, empty.ExternalHeatW);
        var full = Run(new FuelExchanger(40, empty.Exchanger!.RequiredAreaM2!.Value, 0));
        Assert.Equal(ideal.RecoveredHeatW, full.RecoveredHeatW);
        Assert.Equal(320, full.Exchanger!.HeaterOutletTemperatureK);
        Assert.Equal(0, full.ExternalHeatW);
        var larger = Run(new FuelExchanger(80, 100, 0));
        Assert.Equal(full.RecoveredHeatW, larger.RecoveredHeatW);
        Assert.Equal(full.Exchanger.RequiredAreaM2!.Value / 2, larger.Exchanger!.RequiredAreaM2!.Value, 8);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void StackLimit_CannotBeFixedWithMoreArea(double capacity)
    {
        var settings = Design with { ExhaustCapacityRateWPerK = capacity, Exchanger = new(40, 100, 0) };
        var duty = Driver.EvaluateRecovery(Load, Fuel, settings);
        Assert.Null(duty.Exchanger!.RequiredAreaM2);
        Assert.Equal(capacity * 280, duty.RecoveredHeatW);
        Assert.True(duty.ExternalHeatW > 0);
    }

    [Fact]
    public void NoFlowOrNoDemand_NeedsNoArea()
    {
        var off = Driver.EvaluateRecovery(Power.Zero, Fuel, Design.WithExchanger(Heater));
        Assert.Equal(0, off.Exchanger!.RequiredAreaM2);
        Assert.Equal(0, off.RecoveredHeatW);
        var uniform = Design with { InletPressurePa = 4e6, TargetTemperatureK = 315, Exchanger = new(40, 1, 0) };
        Assert.Equal(0, Driver.EvaluateRecovery(Load, Fuel, uniform).Exchanger!.RequiredAreaM2);
    }

    [Fact]
    public void PressureBudget_CanLeaveNoExpansion()
    {
        var duty = Run(Heater with { FuelPressureDropPa = 2e6 });
        Assert.Equal(0, duty.ExpanderPowerW);
        Assert.Equal(6e6, duty.Exchanger!.ExpanderOutletPressurePa);
        Assert.Throws<ArgumentException>(() => Run(Heater with { FuelPressureDropPa = 2e6 + 1 }));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(double.NaN, 1, 0)]
    [InlineData(40, -1, 0)]
    [InlineData(40, 1, -1)]
    [InlineData(40, double.PositiveInfinity, 0)]
    public void RejectsInvalidEquipment(double u, double area, double loss) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Run(new FuelExchanger(u, area, loss)));
}
