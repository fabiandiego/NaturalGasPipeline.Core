using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Thermodynamics;
using UnitsNet;

namespace NaturalGasPipeline.Network;

/// <summary>Directed connection between named station ports (role.port).</summary>
public sealed record StationConnection(string From, string To);

/// <summary>Operating shaft efficiency on an LHV basis, J/kg, Pa absolute, K and exhaust capacity W/K.</summary>
public sealed record StationTurbine(double Efficiency, double LhvJPerKg, double DeliveryPa,
    double TargetK, double ExhaustK, double ExhaustCapacityWPerK);

/// <summary>Isentropic and shaft efficiencies as fractions at the specified operating point.</summary>
public sealed record StationExpander(double IsentropicEfficiency, double MechanicalEfficiency);

/// <summary>Overall U in W/(m² K), surface in m², fuel-side pressure loss in Pa and stack floor in K.</summary>
public sealed record StationRecuperator(double U, double AreaM2, double LossPa, double StackMinimumK);

/// <summary>Fuel state in the direction of flow. Absolute Pa, K and positive or zero kg/s.</summary>
public sealed record FuelPortState(double PressurePa, double TemperatureK, double MassFlowKgS);

/// <summary>Steady supply, delivered gas and fuel (kg/s), fuel heating and closure errors (W, kg/s).</summary>
public sealed record StationEnergyBalance(double SupplyKgS, double ProcessKgS, double FuelKgS,
    double FuelHeatingW, double MassResidualKgS, double HeatResidualW, FuelRecoveryDuty Recovery,
    IReadOnlyDictionary<string, FuelPortState> FuelPorts);

/// <summary>One compressor shaft coupled to a turbine fed by an upstream fuel takeoff.</summary>
public static class StationEnergyCircuit
{
    private static readonly StationConnection[] Required =
    {
        new("supply.fuel-out", "expander.in"),
        new("expander.out", "recuperator.in"),
        new("recuperator.out", "turbine.fuel"),
        new("turbine.exhaust", "recuperator.exhaust"),
        new("turbine.shaft", "compressor.shaft")
    };

    /// <summary>
    /// Validate one directed train without missing, duplicated or bypassed ports.
    /// The exhaust feedback transfers heat only. The shaft sets turbine load.
    /// </summary>
    public static void Validate(IEnumerable<StationConnection> connections)
    {
        if (connections is null) throw new ArgumentNullException(nameof(connections));
        var pending = new HashSet<StationConnection>(Required);
        foreach (var link in connections)
        {
            if (link is null || !pending.Remove(link))
                throw new ArgumentException($"Unexpected or duplicate station connection: {link?.From} → {link?.To}.");
        }
        if (pending.Count != 0)
        {
            var missing = pending.First();
            throw new ArgumentException($"Connect {missing.From} to {missing.To}.");
        }
    }

    /// <summary>
    /// Fixed delivery (kg/s), absolute suction pressure (Pa), suction temperature (K)
    /// and required shaft power (W). Single dry gas phase, no fuel line losses beyond
    /// the specified heater loss. The trim heater is included in the recuperator package.
    /// Expander power is exported independently. Turbine efficiency is specified at
    /// the target fuel temperature, so the exhaust coupling closes without iteration.
    /// </summary>
    public static StationEnergyBalance Solve(GasMixture gas, double processKgS, double suctionPa,
        double suctionK, double shaftW, StationTurbine turbine, StationExpander expander,
        StationRecuperator recuperator, IEnumerable<StationConnection> connections)
    {
        Validate(connections);
        if (turbine is null) throw new ArgumentNullException(nameof(turbine));
        if (expander is null) throw new ArgumentNullException(nameof(expander));
        if (recuperator is null) throw new ArgumentNullException(nameof(recuperator));
        if (!double.IsFinite(processKgS) || processKgS <= 0)
            throw new ArgumentOutOfRangeException(nameof(processKgS));
        if (!double.IsFinite(shaftW) || shaftW < 0)
            throw new ArgumentOutOfRangeException(nameof(shaftW));

        var settings = new FuelRecoverySettings(suctionPa, turbine.DeliveryPa, suctionK,
            expander.IsentropicEfficiency, expander.MechanicalEfficiency, turbine.TargetK,
            turbine.ExhaustK, recuperator.StackMinimumK, turbine.ExhaustCapacityWPerK)
            .WithExchanger(new FuelExchanger(recuperator.U, recuperator.AreaM2, recuperator.LossPa));
        var driver = CompressorDriver.GasTurbine(turbine.Efficiency, turbine.LhvJPerKg);
        var duty = driver.EvaluateRecovery(Power.FromWatts(shaftW), gas, settings);
        var hx = duty.Exchanger!;
        double fuel = duty.Driver.FuelMassFlow.KilogramsPerSecond;
        double supply = processKgS + fuel;
        if (!double.IsFinite(supply)) throw new OverflowException("Nonfinite station intake.");

        var inlet = new FuelPortState(suctionPa, suctionK, fuel);
        var expanded = new FuelPortState(hx.ExpanderOutletPressurePa, duty.OutletTemperatureK, fuel);
        var conditioned = new FuelPortState(turbine.DeliveryPa, turbine.TargetK, fuel);
        var ports = new Dictionary<string, FuelPortState>
        {
            ["supply.fuel-out"] = inlet, ["expander.in"] = inlet,
            ["expander.out"] = expanded, ["recuperator.in"] = expanded,
            ["recuperator.out"] = conditioned, ["turbine.fuel"] = conditioned
        };

        // Independent fuel-side enthalpy rise versus exhaust cooling and external trim.
        var model = new Aga8DetailModel(gas);
        double hIn = model.Properties(expanded.TemperatureK, expanded.PressurePa / 1000).Enthalpy;
        double hOut = model.Properties(conditioned.TemperatureK, conditioned.PressurePa / 1000).Enthalpy;
        double heating = fuel * 1000 / model.MolarMassGramsPerMole * (hOut - hIn);
        double exhaust = turbine.ExhaustCapacityWPerK * (turbine.ExhaustK - duty.StackTemperatureK);
        double residual = heating - exhaust - duty.ExternalHeatW;
        if (!double.IsFinite(residual) || Math.Abs(residual) > 1e-3 + 1e-7 * Math.Abs(heating))
            throw new InvalidOperationException("Fuel and exhaust heat balances do not close.");
        return new StationEnergyBalance(supply, processKgS, fuel, heating, supply - processKgS - fuel,
            residual, duty, ports);
    }
}
