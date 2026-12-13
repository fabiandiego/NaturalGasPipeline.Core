using NaturalGasPipeline.Thermodynamics;
using UnitsNet;

namespace NaturalGasPipeline.Compression;

/// <summary>
/// Steady-state driver at a specified operating point. Efficiency maps electrical
/// or fuel input to delivered shaft power, independently of compressor losses.
/// Use only where the supplied efficiency applies. Zero load means switched off.
/// </summary>
public sealed class CompressorDriver
{
    private readonly double _efficiency;
    private readonly double? _lowerHeatingValueJPerKg;

    private CompressorDriver(double efficiency, double? lowerHeatingValueJPerKg)
    {
        if (!double.IsFinite(efficiency) || efficiency <= 0 || efficiency > 1)
            throw new ArgumentOutOfRangeException(nameof(efficiency), "Driver efficiency must be in (0, 1].");

        _efficiency = efficiency;
        _lowerHeatingValueJPerKg = lowerHeatingValueJPerKg;
    }

    /// <summary>Electric drive with shaft/electrical efficiency in (0, 1].</summary>
    public static CompressorDriver Electric(double efficiency) => new(efficiency, null);

    /// <summary>
    /// Gas turbine with shaft/thermal efficiency in (0, 1] on a lower heating
    /// value basis. Supply the actual fuel LHV in J/kg, strictly positive.
    /// </summary>
    public static CompressorDriver GasTurbine(double efficiency, double lowerHeatingValueJPerKg)
    {
        if (!double.IsFinite(lowerHeatingValueJPerKg) || lowerHeatingValueJPerKg <= 0)
            throw new ArgumentOutOfRangeException(nameof(lowerHeatingValueJPerKg), "Fuel LHV must be positive and finite.");

        return new CompressorDriver(efficiency, lowerHeatingValueJPerKg);
    }

    /// <summary>
    /// Steady gas turbine at the specified compressor shaft demand (W). Route all fuel
    /// through the expander and indirect exhaust heater. Use a single dry gas phase
    /// and an LHV efficiency valid at the conditioned fuel delivery temperature.
    /// </summary>
    public FuelRecoveryDuty EvaluateRecovery(Power shaftPower, GasMixture fuel, FuelRecoverySettings settings)
    {
        if (!_lowerHeatingValueJPerKg.HasValue)
            throw new InvalidOperationException("Fuel recovery requires a gas turbine.");
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        return settings.Calculate(Evaluate(shaftPower), (double)shaftPower.Watts, fuel);
    }

    /// <summary>
    /// Convert nonnegative compressor shaft demand (W) to driver input (W) and
    /// fuel consumption (kg/s). Excludes auxiliaries and idle consumption.
    /// Fuel is reported separately and is not withdrawn from the pipeline.
    /// </summary>
    public DriverDuty Evaluate(Power shaftPower)
    {
        double watts = (double)shaftPower.Watts;
        if (!double.IsFinite(watts) || watts < 0)
            throw new ArgumentOutOfRangeException(nameof(shaftPower), "Shaft demand must be nonnegative and finite.");

        double input = watts / _efficiency;
        double fuel = _lowerHeatingValueJPerKg is double lhv ? input / lhv : 0;
        if (!double.IsFinite(input) || !double.IsFinite(fuel))
            throw new OverflowException("Driver duty exceeds the supported numerical range.");

        return new DriverDuty(Power.FromWatts(input), MassFlow.FromKilogramsPerSecond(fuel));
    }
}

/// <summary>Electrical or LHV thermal input (W) and fuel demand (kg/s, zero for electric drives).</summary>
public sealed class DriverDuty
{
    internal DriverDuty(Power inputPower, MassFlow fuelMassFlow)
    {
        InputPower = inputPower;
        FuelMassFlow = fuelMassFlow;
    }

    public Power InputPower { get; }
    public MassFlow FuelMassFlow { get; }
}
