using Xunit;

namespace NaturalGasPipeline.Thermodynamics.Tests;

public class FuelPropertiesTests
{
    private static GasMixture Blend(params (GasComponent Component, double X)[] parts)
    {
        var gas = new GasMixture();
        foreach (var (component, x) in parts)
        {
            component.MoleFraction = x;
            gas.Components.Add(component);
        }
        return gas;
    }

    [Fact]
    public void ReproducesNeqSim2016TestCalculate3()
    {
        var pentane = new GasComponent
        {
            Name = "NormalPentane",
            MolarMass = UnitsNet.MolarMass.FromKilogramsPerMole(.07214878),
            CriticalTemperature = UnitsNet.Temperature.FromKelvins(469.7),
            CriticalPressure = UnitsNet.Pressure.FromPascals(3.37e6),
            AcentricFactor = .251
        };
        var gas = Blend((StandardGasComponents.Methane, .92470), (StandardGasComponents.Ethane, .035),
            (StandardGasComponents.Propane, .0098), (StandardGasComponents.NormalButane, .00220),
            (StandardGasComponents.IsoButane, .0034), (pentane, .0006),
            (StandardGasComponents.Nitrogen, .0175), (StandardGasComponents.CarbonDioxide, .0068));
        var f = FuelProperties.Calculate(gas, 288.15);
        Assert.Equal(0.99773023373, f.CompressionFactor, 9);
        Assert.Equal(0.6045115156, f.RelativeDensity, 8);
        Assert.Equal(38956.94693, f.HhvJPerM3 / 1000, 5);
        Assert.Equal(50105.17975854, f.UpperWobbeJPerM3 / 1000, 4);
        Assert.Equal(45201.5624460, f.LowerWobbeJPerM3 / 1000, 4);
        Assert.Equal(.0068 * .0440095 / f.MolarMassKgPerMol, f.Co2KgPerKg - f.FormedCo2KgPerKg, 10);
    }

    [Fact]
    public void MethaneMatchesCombustionAndElementBalances()
    {
        var f = FuelProperties.Calculate(Blend((StandardGasComponents.Methane, 1)));
        Assert.InRange(f.HhvJPerKg * f.MolarMassKgPerMol, 890300, 891100);
        Assert.Equal(802600, f.LhvJPerKg * f.MolarMassKgPerMol, 6);
        Assert.Equal(2, f.AirKgPerKg * f.MolarMassKgPerMol * .20946 / .02896546, 10);
        Assert.Equal(2, f.WaterKgPerKg * f.MolarMassKgPerMol / .01801528, 10);
        Assert.Equal(1, f.Co2KgPerKg * f.MolarMassKgPerMol / .0440095, 10);
    }

    [Fact]
    public void RejectsInertWetAndNonFiniteFuel()
    {
        var water = StandardGasComponents.Methane;
        water.Name = "Water";
        Assert.Throws<ArgumentException>(() => FuelProperties.Calculate(Blend((water, 1))));
        Assert.Throws<ArgumentException>(() => FuelProperties.Calculate(Blend((StandardGasComponents.Nitrogen, 1))));
        Assert.Throws<ArgumentException>(() => FuelProperties.Calculate(Blend((StandardGasComponents.Methane, double.NaN))));
    }
}
