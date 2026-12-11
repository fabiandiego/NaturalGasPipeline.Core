using NaturalGasPipeline.Core.Common;
using UnitsNet;

namespace NaturalGasPipeline.Compression;

/// <summary>
/// A documented compressor configuration for the gas model in <see cref="Station"/>.
/// The station's efficiency basis, gas and mechanical efficiencies, stage count,
/// and intercooling apply throughout the supplied operating ranges. Use ranges
/// for which that constant-efficiency model is valid for the gas and duty studied.
/// </summary>
public sealed class CompressorMachine
{
    /// <param name="station">Named machine and its stage model, including any intercooling temperature in K.</param>
    /// <param name="source">Manufacturer datasheet or other traceable source for the model and its operating limits.</param>
    /// <param name="minimumMassFlow">Minimum mass flow through the machine (kg/s).</param>
    /// <param name="maximumMassFlow">Maximum mass flow through the machine (kg/s).</param>
    /// <param name="minimumPressureRatio">Minimum overall ratio of absolute discharge to suction pressure.</param>
    /// <param name="maximumPressureRatio">Maximum overall ratio of absolute discharge to suction pressure.</param>
    /// <param name="maximumShaftPower">Available continuous shaft power under the stated operating conditions (W).</param>
    public CompressorMachine(
        CompressorStation station,
        string source,
        MassFlow minimumMassFlow,
        MassFlow maximumMassFlow,
        double minimumPressureRatio,
        double maximumPressureRatio,
        Power maximumShaftPower)
    {
        Guard.NotNull(station);

        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("A source for the machine data is required.", nameof(source));
        }

        double minimumFlow = minimumMassFlow.KilogramsPerSecond;
        double maximumFlow = maximumMassFlow.KilogramsPerSecond;
        RequireAtLeast(minimumFlow, 0.0, nameof(minimumMassFlow));
        RequireAtLeast(maximumFlow, minimumFlow, nameof(maximumMassFlow));
        RequireAtLeast(minimumPressureRatio, 1.0, nameof(minimumPressureRatio));
        RequireAtLeast(maximumPressureRatio, minimumPressureRatio, nameof(maximumPressureRatio));

        double watts = (double)maximumShaftPower.Watts;
        if (!double.IsFinite(watts) || watts <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumShaftPower), "Shaft power capacity must be positive and finite.");
        }

        Station = station;
        Source = source;
        MinimumMassFlow = minimumMassFlow;
        MaximumMassFlow = maximumMassFlow;
        MinimumPressureRatio = minimumPressureRatio;
        MaximumPressureRatio = maximumPressureRatio;
        MaximumShaftPower = maximumShaftPower;
    }

    public CompressorStation Station { get; }
    public string Source { get; }
    public MassFlow MinimumMassFlow { get; }
    public MassFlow MaximumMassFlow { get; }
    public double MinimumPressureRatio { get; }
    public double MaximumPressureRatio { get; }
    public Power MaximumShaftPower { get; }

    private static void RequireAtLeast(double value, double minimum, string parameter)
    {
        if (!double.IsFinite(value) || value < minimum)
        {
            throw new ArgumentOutOfRangeException(parameter, value, $"Value must be finite and at least {minimum}.");
        }
    }
}

/// <summary>Selected compressor and its calculated performance at the requested duty.</summary>
public sealed record CompressorSelection(CompressorMachine Machine, CompressorStationResult Performance);

/// <summary>
/// Caller-supplied compressor configurations for a common gas and operating regime.
/// Configurations are identified by their station names, and preserve the supplied order.
/// </summary>
public sealed class CompressorCatalog
{
    public CompressorCatalog(IEnumerable<CompressorMachine> machines)
    {
        Guard.NotNull(machines);
        var catalog = machines.ToArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (CompressorMachine machine in catalog)
        {
            if (machine is null || !names.Add(machine.Station.Name))
            {
                throw new ArgumentException("Machine entries must be present and have unique names.", nameof(machines));
            }
        }

        Machines = Array.AsReadOnly(catalog);
    }

    public IReadOnlyList<CompressorMachine> Machines { get; }

    /// <summary>
    /// Selects the lowest calculated shaft power (W) among configurations whose mass
    /// flow (kg/s), absolute-pressure ratio, and shaft power are within their inclusive
    /// limits. Returns null when no machine meets the duty, and takes the first entry
    /// on a tie. Pressures are absolute (Pa), temperatures are absolute (K).
    /// </summary>
    public CompressorSelection? Select(
        Pressure suctionPressure,
        Temperature suctionTemperature,
        Pressure dischargePressure,
        MassFlow massFlow)
    {
        double suction = suctionPressure.Pascals;
        double discharge = dischargePressure.Pascals;
        double temperature = suctionTemperature.Kelvins;
        double flow = massFlow.KilogramsPerSecond;

        if (!double.IsFinite(suction) || suction <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(suctionPressure), "Suction pressure must be positive and finite.");
        }

        double ratio = discharge / suction;
        if (!double.IsFinite(ratio) || ratio < 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(dischargePressure), "Discharge pressure must be finite and at least the suction pressure.");
        }

        if (!double.IsFinite(temperature) || temperature <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(suctionTemperature), "Suction temperature must be positive and finite.");
        }

        if (!double.IsFinite(flow) || flow < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(massFlow), "Mass flow must be non-negative and finite.");
        }

        CompressorSelection? best = null;
        double bestWatts = double.PositiveInfinity;

        foreach (CompressorMachine machine in Machines)
        {
            if (flow < machine.MinimumMassFlow.KilogramsPerSecond || flow > machine.MaximumMassFlow.KilogramsPerSecond ||
                ratio < machine.MinimumPressureRatio || ratio > machine.MaximumPressureRatio)
            {
                continue;
            }

            CompressorStationResult performance = machine.Station.Compress(suctionPressure, suctionTemperature, dischargePressure, massFlow);
            double watts = (double)performance.ShaftPower.Watts;

            if (watts <= (double)machine.MaximumShaftPower.Watts && watts < bestWatts)
            {
                best = new CompressorSelection(machine, performance);
                bestWatts = watts;
            }
        }

        return best;
    }
}
