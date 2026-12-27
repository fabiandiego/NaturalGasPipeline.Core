using UnitsNet;
using Xunit;

namespace NaturalGasPipeline.Thermodynamics.Tests;

public class ThermalModelTests
{
    /// <summary>cp and the Joule–Thomson coefficient must be the derivatives of the reported enthalpy.</summary>
    [Theory]
    [InlineData(5.0, 280.0)]
    [InlineData(8.0, 320.0)]
    public void Aga8_CoefficientsMatchEnthalpyDerivatives(double mpa, double kelvins)
    {
        GasComponent methane = StandardGasComponents.Methane;
        methane.MoleFraction = 1.0;
        var gas = new GasMixture();
        gas.Components.Add(methane);
        var model = new Aga8ThermalModel(gas);
        Pressure p = Pressure.FromMegapascals(mpa);
        Temperature t = Temperature.FromKelvins(kelvins);
        double H(double dp, double dt) =>
            model.SpecificEnthalpy(Pressure.FromPascals(mpa * 1e6 + dp), Temperature.FromKelvins(kelvins + dt));

        (double cp, double jt) = model.Coefficients(p, t);

        double dhdt = (H(0, 0.1) - H(0, -0.1)) / 0.2;
        double dhdp = (H(1e4, 0) - H(-1e4, 0)) / 2e4;
        Assert.Equal(1.0, cp / dhdt, 1e-5);
        Assert.Equal(1.0, jt / (-dhdp / dhdt), 1e-4);
    }

    [Fact]
    public void Constant_EnthalpyIsConsistentWithItsCoefficients()
    {
        var model = new ConstantThermalModel(2500.0, 4e-6);
        double dh = model.SpecificEnthalpy(Pressure.FromPascals(6e6), Temperature.FromKelvins(310))
                  - model.SpecificEnthalpy(Pressure.FromPascals(5e6), Temperature.FromKelvins(300));
        Assert.Equal(2500.0 * (10.0 - 4e-6 * 1e6), dh, 6);
    }
}
