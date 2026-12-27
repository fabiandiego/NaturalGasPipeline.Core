using UnitsNet;

namespace NaturalGasPipeline.Thermodynamics;

/// <summary>Caloric properties of a single-phase gas, needed by the energy balance of a pipe.</summary>
public interface IGasThermalModel
{
    /// <summary>Isobaric heat capacity cp in J/(kg·K) and Joule–Thomson coefficient (∂T/∂P)h in K/Pa.</summary>
    (double HeatCapacity, double JouleThomson) Coefficients(Pressure pressure, Temperature temperature);

    /// <summary>Specific enthalpy in J/kg. Only differences between states are meaningful.</summary>
    double SpecificEnthalpy(Pressure pressure, Temperature temperature);
}

/// <summary>Real-gas properties from the AGA8 DETAIL equation (GAS-01).</summary>
public sealed class Aga8ThermalModel : IGasThermalModel
{
    private readonly Aga8DetailModel _equation;

    public Aga8ThermalModel(GasMixture mixture)
    {
        _equation = new Aga8DetailModel(mixture);
    }

    public (double HeatCapacity, double JouleThomson) Coefficients(Pressure pressure, Temperature temperature)
    {
        Aga8Properties p = _equation.Properties(temperature.Kelvins, pressure.Kilopascals);
        return (p.Cp / p.MolarMassGramsPerMole * 1000.0, p.JouleThomson / 1000.0);
    }

    public double SpecificEnthalpy(Pressure pressure, Temperature temperature)
    {
        Aga8Properties p = _equation.Properties(temperature.Kelvins, pressure.Kilopascals);
        return p.Enthalpy / p.MolarMassGramsPerMole * 1000.0;
    }
}

/// <summary>Constant cp and Joule–Thomson coefficient, for analytical checks and hand calculations.</summary>
public sealed class ConstantThermalModel : IGasThermalModel
{
    private readonly double _heatCapacity;
    private readonly double _jouleThomson;

    /// <param name="heatCapacity">cp in J/(kg·K), positive.</param>
    /// <param name="jouleThomson">(∂T/∂P)h in K/Pa. Zero for an ideal gas.</param>
    public ConstantThermalModel(double heatCapacity, double jouleThomson)
    {
        if (!double.IsFinite(heatCapacity) || heatCapacity <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(heatCapacity), heatCapacity, "cp must be finite and greater than zero.");
        }

        if (!double.IsFinite(jouleThomson))
        {
            throw new ArgumentOutOfRangeException(nameof(jouleThomson), jouleThomson, "The Joule–Thomson coefficient must be finite.");
        }

        _heatCapacity = heatCapacity;
        _jouleThomson = jouleThomson;
    }

    public (double HeatCapacity, double JouleThomson) Coefficients(Pressure pressure, Temperature temperature) =>
        (_heatCapacity, _jouleThomson);

    public double SpecificEnthalpy(Pressure pressure, Temperature temperature) =>
        _heatCapacity * (temperature.Kelvins - _jouleThomson * pressure.Pascals);
}
