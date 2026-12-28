using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using NaturalGasPipeline.Core.Numerics;
using NaturalGasPipeline.Core.Pipeline;
using NaturalGasPipeline.Thermodynamics;
using UnitsNet;

namespace NaturalGasPipeline.Network;

// Phase 9: a given station layout on a non-isothermal route, with the turbine
// fuel withdrawn from the line. Equations, checks and limits: docs/NON_ISOTHERMAL_ROUTE.md.

/// <summary>
/// Heat exchange between the pipe and its surroundings, uniform along the route:
/// heat lost per metre = <see cref="LinearCoefficient"/>·(T_gas − T_surroundings).
/// </summary>
public sealed class PipeHeatExchange
{
    /// <param name="surroundingsTemperature">Undisturbed soil, water or air temperature.</param>
    /// <param name="linearCoefficient">Overall coefficient per metre of pipe, W/(m·K). Zero: insulated.</param>
    public PipeHeatExchange(Temperature surroundingsTemperature, double linearCoefficient)
    {
        PlanningGuard.RequirePositive(surroundingsTemperature.Kelvins, nameof(surroundingsTemperature));

        if (!double.IsFinite(linearCoefficient) || linearCoefficient < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(linearCoefficient), linearCoefficient, "Value must be finite and not negative.");
        }

        SurroundingsTemperature = surroundingsTemperature;
        LinearCoefficient = linearCoefficient;
    }

    public Temperature SurroundingsTemperature { get; }

    /// <summary>W/(m·K).</summary>
    public double LinearCoefficient { get; }

    /// <summary>From a coefficient U in W/(m²·K) and the diameter that U refers to: π·D·U.</summary>
    public static PipeHeatExchange FromOverallCoefficient(
        Temperature surroundingsTemperature, double overallCoefficient, Length referenceDiameter) =>
        new(surroundingsTemperature,
            Math.PI * PlanningGuard.RequirePositive(referenceDiameter.Meters, nameof(referenceDiameter)) * overallCoefficient);
}

/// <summary>
/// What a station is made of, independently of where it stands. One definition
/// can serve several nodes (decision D-02).
/// </summary>
public sealed class StationEquipment
{
    /// <param name="compressor">Compression model with its stated efficiencies.</param>
    /// <param name="driver">A gas turbine takes its fuel from the station suction; an electric drive takes no gas.</param>
    /// <param name="aftercoolerOutletTemperature">
    /// Gas is cooled to this temperature when the compressor discharges hotter. null: no aftercooler.
    /// </param>
    public StationEquipment(CompressorStation compressor, CompressorDriver driver, Temperature? aftercoolerOutletTemperature = null)
    {
        Guard.NotNull(compressor);
        Guard.NotNull(driver);

        if (aftercoolerOutletTemperature is Temperature t)
        {
            PlanningGuard.RequirePositive(t.Kelvins, nameof(aftercoolerOutletTemperature));
        }

        Compressor = compressor;
        Driver = driver;
        AftercoolerOutletTemperature = aftercoolerOutletTemperature;
    }

    public CompressorStation Compressor { get; }

    public CompressorDriver Driver { get; }

    public Temperature? AftercoolerOutletTemperature { get; }
}

/// <summary>A station at a node of the route.</summary>
public sealed class RouteStation
{
    public RouteStation(string name, Length chainage, Pressure dischargePressure, StationEquipment equipment)
    {
        Guard.NotNull(name);
        Guard.NotNull(equipment);
        PlanningGuard.RequirePositive(dischargePressure.Pascals, nameof(dischargePressure));

        Name = name;
        Chainage = chainage;
        DischargePressure = dischargePressure;
        Equipment = equipment;
    }

    public string Name { get; }

    /// <summary>Distance from A along the pipe.</summary>
    public Length Chainage { get; }

    /// <summary>Absolute pressure delivered to the line.</summary>
    public Pressure DischargePressure { get; }

    public StationEquipment Equipment { get; }
}

/// <summary>Gas state at a point of the route. A station contributes two: its suction and its line inlet.</summary>
public readonly record struct RouteState(Length Chainage, Pressure Pressure, Temperature Temperature, MassFlow MassFlow);

/// <summary>Operating point of one station.</summary>
public sealed record RouteStationResult
{
    public required string Name { get; init; }

    public required Length Chainage { get; init; }

    /// <summary>Flow reaching the station, before the fuel is taken.</summary>
    public required MassFlow ArrivingMassFlow { get; init; }

    /// <summary>Fuel taken from the suction (zero for electric drives).</summary>
    public required MassFlow FuelMassFlow { get; init; }

    /// <summary>Arriving flow less fuel: what is compressed and sent downstream.</summary>
    public required MassFlow CompressedMassFlow { get; init; }

    public required Pressure SuctionPressure { get; init; }

    public required Temperature SuctionTemperature { get; init; }

    public required Pressure DischargePressure { get; init; }

    /// <summary>At the compressor flange.</summary>
    public required Temperature DischargeTemperature { get; init; }

    /// <summary>After the aftercooler, if there is one.</summary>
    public required Temperature LineInletTemperature { get; init; }

    public required Power ShaftPower { get; init; }

    /// <summary>Electrical input, or fuel thermal input on an LHV basis.</summary>
    public required Power DriverInputPower { get; init; }

    /// <summary>Heat rejected by the aftercooler.</summary>
    public required Power CoolerDuty { get; init; }

    /// <summary>
    /// Compressor gas power less the enthalpy rise of the compressed gas. Not zero:
    /// the compressor model uses ideal-gas temperature relations with a constant k,
    /// and the enthalpy comes from the thermal model.
    /// </summary>
    public required Power EnergyResidual { get; init; }
}

/// <summary>A solved non-isothermal route.</summary>
public sealed record NonIsothermalRouteSolution
{
    /// <summary>Flow entering at A.</summary>
    public required MassFlow SupplyMassFlow { get; init; }

    /// <summary>Flow leaving at B: supply less every fuel withdrawal.</summary>
    public required MassFlow DeliveredMassFlow { get; init; }

    public required MassFlow TotalFuelMassFlow { get; init; }

    public required Power TotalShaftPower { get; init; }

    public required Pressure DeliveryPressure { get; init; }

    public required Temperature DeliveryTemperature { get; init; }

    public required IReadOnlyList<RouteStationResult> Stations { get; init; }

    /// <summary>A → first station, …, last station → B.</summary>
    public required IReadOnlyList<PipelineSection> Sections { get; init; }

    /// <summary>State at A and at the end of every calculation step, in flow order.</summary>
    public required IReadOnlyList<RouteState> Profile { get; init; }

    /// <summary>Net heat lost by the pipe. Negative when the surroundings heat the gas.</summary>
    public required Power HeatToSurroundings { get; init; }

    /// <summary>
    /// Fall of ṁ·(h + g·z) along the pipe less <see cref="HeatToSurroundings"/>.
    /// It measures the error of the step approximation and tends to zero with the step length.
    /// </summary>
    public required Power PipeEnergyResidual { get; init; }

    public required IReadOnlyList<string> Warnings { get; init; }
}

/// <summary>
/// Steady single-phase flow along a route with heat exchange, Joule–Thomson
/// cooling, elevation, stations at given positions and discharge pressures, and
/// fuel withdrawals.
///
/// Pipe energy balance, kinetic energy neglected as in the momentum balance:
///   cp·dT/dx = cp·μ_JT·dP/dx − g·dz/dx − K·(T − T_s)/ṁ
/// Each step uses cp and μ_JT at its mean state and is then integrated exactly.
/// The pressure drop comes from the segment model at the mean step temperature.
/// Stations are not moved and discharge pressures are not trimmed: unmet
/// criteria are reported as warnings.
/// </summary>
public sealed class NonIsothermalRouteSolver
{
    private const double TemperatureTolerance = 1e-7; // K
    private const int MaximumIterations = 100;

    private readonly ISegmentModel _model;
    private readonly IGasThermalModel _thermal;
    private readonly PipeHeatExchange _heat;

    /// <param name="segmentModel">Pressure drop of a pipe step at a given temperature.</param>
    /// <param name="thermalModel">Caloric properties of the same gas.</param>
    /// <param name="heatExchange">Heat exchange with the surroundings.</param>
    public NonIsothermalRouteSolver(ISegmentModel segmentModel, IGasThermalModel thermalModel, PipeHeatExchange heatExchange)
    {
        Guard.NotNull(segmentModel);
        Guard.NotNull(thermalModel);
        Guard.NotNull(heatExchange);

        _model = segmentModel;
        _thermal = thermalModel;
        _heat = heatExchange;
    }

    /// <summary>The problem's mass flow enters at A; the delivered flow is a result.</summary>
    /// <param name="problem">Route, pipe, flow and criteria.</param>
    /// <param name="inletTemperature">Gas temperature at A.</param>
    /// <param name="stations">Stations in flow order, strictly inside the route.</param>
    /// <exception cref="ArgumentException">Positions do not increase, or a discharge pressure is below the suction pressure.</exception>
    /// <exception cref="FlowCapacityExceededException">The flow cannot pass some part of the route.</exception>
    public NonIsothermalRouteSolution SolveFromSupply(
        StationPlanningProblem problem, Temperature inletTemperature, IReadOnlyList<RouteStation> stations)
    {
        Guard.NotNull(problem);
        return Solve(problem, inletTemperature, stations, problem.MassFlow.KilogramsPerSecond);
    }

    /// <summary>
    /// The problem's mass flow is delivered at B; the supply at A is a result.
    /// Parameters and exceptions as in <see cref="SolveFromSupply"/>.
    /// </summary>
    public NonIsothermalRouteSolution SolveForDelivery(
        StationPlanningProblem problem, Temperature inletTemperature, IReadOnlyList<RouteStation> stations)
    {
        Guard.NotNull(problem);
        return ForDelivery(
            problem.MassFlow.KilogramsPerSecond, supply => Solve(problem, inletTemperature, stations, supply));
    }

    /// <summary>Supply flow (kg/s) whose solution delivers <paramref name="target"/>.</summary>
    internal static NonIsothermalRouteSolution ForDelivery(double target, Func<double, NonIsothermalRouteSolution> solve)
    {
        double supply = PlanningGuard.RequirePositive(target, nameof(target));

        double previousSupply = 0.0;
        double previousMissing = 0.0;

        // Fuel is a small, nearly proportional fraction of the flow: one direct
        // correction and then the secant through the last two trials.
        for (int i = 0; i < MaximumIterations; i++)
        {
            NonIsothermalRouteSolution s = solve(supply);
            double missing = target - s.DeliveredMassFlow.KilogramsPerSecond;

            if (Math.Abs(missing) <= 1e-10 * target)
            {
                return s;
            }

            double slope = i == 0 ? -1.0 : (missing - previousMissing) / (supply - previousSupply);
            previousSupply = supply;
            previousMissing = missing;

            // Delivery rises almost one for one with supply. Any other slope is noise or a change of layout.
            supply -= missing / (slope < -0.5 && slope > -2.0 ? slope : -1.0);
        }

        throw new InvalidOperationException("The supply flow did not converge.");
    }

    internal NonIsothermalRouteSolution Solve(
        StationPlanningProblem problem, Temperature inletTemperature, IReadOnlyList<RouteStation> stations, double supply)
    {
        Guard.NotNull(problem.Criteria);
        Guard.NotNull(stations);
        StationPlanningCriteria criteria = problem.Criteria;
        PlanningGuard.RequirePositive(supply, nameof(problem.MassFlow));
        PlanningGuard.RequirePositive(inletTemperature.Kelvins, nameof(inletTemperature));
        PlanningGuard.RequirePositive(criteria.InletPressure.Pascals, nameof(criteria.InletPressure));
        double maxStep = PlanningGuard.RequirePositive(criteria.MaximumStepLength.Meters, nameof(criteria.MaximumStepLength));
        var route = new RouteProfile(problem.Route, problem.InternalDiameter, problem.AbsoluteRoughness);

        var state = new RouteState(Length.Zero, criteria.InletPressure, inletTemperature, MassFlow.FromKilogramsPerSecond(supply));
        var profile = new List<RouteState> { state };
        var results = new List<RouteStationResult>(stations.Count);
        var sections = new List<PipelineSection>(stations.Count + 1);
        var warnings = new List<string>();
        double heat = 0.0;
        double residual = 0.0;

        for (int i = 0; i <= stations.Count; i++)
        {
            RouteStation? next = i < stations.Count ? stations[i] : null;
            double start = state.Chainage.Meters;
            double end = next?.Chainage.Meters ?? route.Length;

            if (next is not null && (!(end > start + 1e-6) || !(end < route.Length - 1e-6)))
            {
                throw new ArgumentException("Station chainages must increase strictly and lie inside the route.", nameof(stations));
            }

            RouteState sectionInlet = state;
            SectionMarch march = March(route, maxStep, state, end, stopAt: null);
            state = march.Outlet;
            profile.AddRange(march.States);
            heat += march.Heat;
            residual += state.MassFlow.KilogramsPerSecond * (
                _thermal.SpecificEnthalpy(sectionInlet.Pressure, sectionInlet.Temperature)
                - _thermal.SpecificEnthalpy(state.Pressure, state.Temperature)
                - PhysicalConstants.StandardGravity * (route.ElevationAt(end) - route.ElevationAt(start))) - march.Heat;

            string name = $"{(i == 0 ? "A" : stations[i - 1].Name)} → {next?.Name ?? "B"}";
            sections.Add(PlanningRun.BuildSection(criteria, name, start, end, sectionInlet.Pressure.Pascals, march.Segments, warnings));

            if (next is not null)
            {
                RouteStationResult r = Operate(next, state);
                AddStationWarnings(r, criteria, warnings);
                results.Add(r);
                state = LineInlet(r);
                profile.Add(state);
            }
        }

        if (state.Pressure.Pascals < criteria.DeliveryPressure.Pascals - 1.0)
        {
            warnings.Add($"Delivery {state.Pressure.Megapascals:F4} MPa is below the target.");
        }

        return new NonIsothermalRouteSolution
        {
            SupplyMassFlow = profile[0].MassFlow,
            DeliveredMassFlow = state.MassFlow,
            TotalFuelMassFlow = MassFlow.FromKilogramsPerSecond(results.Sum(r => r.FuelMassFlow.KilogramsPerSecond)),
            TotalShaftPower = Power.FromWatts(results.Sum(r => (double)r.ShaftPower.Watts)),
            DeliveryPressure = state.Pressure,
            DeliveryTemperature = state.Temperature,
            Stations = results,
            Sections = sections,
            Profile = profile,
            HeatToSurroundings = Power.FromWatts(heat),
            PipeEnergyResidual = Power.FromWatts(residual),
            Warnings = warnings
        };
    }

    /// <summary>Pipe from <paramref name="Inlet"/>: a state per step end, and whether the stop pressure was reached.</summary>
    internal sealed record SectionMarch(RouteState Inlet, List<SegmentResult> Segments, List<RouteState> States, double Heat, bool Stopped)
    {
        public RouteState Outlet => States.Count > 0 ? States[^1] : Inlet;
    }

    /// <summary>
    /// Marches to <paramref name="end"/> (m from A), or to the point where the pressure
    /// falls to <paramref name="stopAt"/> (Pa absolute) if that comes first.
    /// </summary>
    internal SectionMarch March(RouteProfile route, double maxStep, RouteState inlet, double end, double? stopAt)
    {
        var segments = new List<SegmentResult>();
        var states = new List<RouteState>();
        double heat = 0.0;
        RouteState state = inlet;
        double x = inlet.Chainage.Meters;
        double slope = 0.0; // K/m in the previous step

        if (stopAt is double floor0 && inlet.Pressure.Pascals <= floor0)
        {
            return new SectionMarch(inlet, segments, states, heat, true);
        }

        while (end - x > 1e-6)
        {
            double length = route.StepLength(x, end, maxStep, forward: true);
            RouteState from = state;
            double start = x;
            (SegmentResult Result, double OutletKelvins, double Heat)? step = null;
            bool stopped = false;

            try
            {
                step = Step(route.Segment(start, length), from, start, slope);
            }
            catch (FlowCapacityExceededException) when (stopAt is not null)
            {
                // The stop pressure lies inside this step.
            }

            if (stopAt is double floor && (step is null || step.Value.Result.OutletPressure.Pascals <= floor))
            {
                double Excess(double l)
                {
                    try
                    {
                        return Step(route.Segment(start, l), from, start, slope).Result.OutletPressure.Pascals - floor;
                    }
                    catch (FlowCapacityExceededException)
                    {
                        return -floor;
                    }
                }

                length = BrentRootSolver.FindRoot(Excess, 1e-9 * length, length, absoluteTolerance: 1e-3);
                step = Step(route.Segment(start, length), from, start, slope);
                stopped = true;
            }

            x += length;
            (SegmentResult result, double outletK, double stepHeat) = step!.Value;
            state = new RouteState(Length.FromMeters(x), result.OutletPressure, Temperature.FromKelvins(outletK), from.MassFlow);
            segments.Add(result);
            states.Add(state);
            heat += stepHeat;
            slope = (outletK - from.Temperature.Kelvins) / length;

            if (stopped)
            {
                return new SectionMarch(inlet, segments, states, heat, true);
            }
        }

        return new SectionMarch(inlet, segments, states, heat, false);
    }

    /// <summary>
    /// One pipe step: pressure result, outlet temperature (K) and heat lost (W).
    /// <paramref name="slopeGuess"/> (K/m) only starts the iteration.
    /// </summary>
    private (SegmentResult Result, double OutletKelvins, double Heat) Step(PipeSegment segment, RouteState inlet, double x, double slopeGuess)
    {
        double flow = inlet.MassFlow.KilogramsPerSecond;
        double t1 = inlet.Temperature.Kelvins;
        double t2 = t1 + slopeGuess * segment.Length.Meters;
        double excess = t1 - _heat.SurroundingsTemperature.Kelvins;
        double conductance = _heat.LinearCoefficient * segment.Length.Meters; // W/K

        for (int i = 0; i < MaximumIterations; i++)
        {
            Temperature mean = Temperature.FromKelvins(0.5 * (t1 + t2));
            SegmentResult r;
            try
            {
                r = _model.SolveOutletPressure(segment, mean, inlet.Pressure, inlet.MassFlow);
            }
            catch (FlowCapacityExceededException)
            {
                throw new FlowCapacityExceededException(
                    $"The flow cannot pass the pipe after km {x / 1e3:F2}: no positive outlet pressure.");
            }

            (double cp, double jouleThomson) = _thermal.Coefficients(r.AveragePressure, mean);

            // Without heat exchange the step would change the temperature by 'source'.
            double source = jouleThomson * (r.OutletPressure.Pascals - r.InletPressure.Pascals)
                            - PhysicalConstants.StandardGravity * segment.ElevationChange.Meters / cp;
            double n = conductance / (flow * cp);

            // φ = (1 − e^−n)/n and ψ = (1 − φ)/n, by series where the subtraction loses digits.
            double phi = n < 1e-4 ? 1.0 - n / 2.0 + n * n / 6.0 : (1.0 - Math.Exp(-n)) / n;
            double psi = n < 1e-4 ? 0.5 - n / 6.0 + n * n / 24.0 : (1.0 - phi) / n;
            double updated = t1 + (source - n * excess) * phi;

            if (!double.IsFinite(updated) || updated <= 0.0)
            {
                throw new InvalidOperationException($"No physical gas temperature after km {x / 1e3:F2}.");
            }

            if (Math.Abs(updated - t2) <= TemperatureTolerance)
            {
                return (r, updated, conductance * (excess * phi + source * psi));
            }

            t2 = updated;
        }

        throw new InvalidOperationException($"The gas temperature did not converge after km {x / 1e3:F2}.");
    }

    internal RouteStationResult Operate(RouteStation station, RouteState suction)
    {
        if (station.DischargePressure < suction.Pressure)
        {
            throw new ArgumentException(
                $"{station.Name}: discharge {station.DischargePressure.Megapascals:F4} MPa is below its suction {suction.Pressure.Megapascals:F4} MPa.",
                "stations");
        }

        StationEquipment unit = station.Equipment;
        double arriving = suction.MassFlow.KilogramsPerSecond;

        // Shaft power and fuel are proportional to the compressed flow at fixed
        // pressures and efficiencies: fuel = b·compressed and arriving = compressed + fuel.
        CompressorStationResult full = unit.Compressor.Compress(
            suction.Pressure, suction.Temperature, station.DischargePressure, suction.MassFlow);
        double b = unit.Driver.Evaluate(full.ShaftPower).FuelMassFlow.KilogramsPerSecond / arriving;
        MassFlow compressed = MassFlow.FromKilogramsPerSecond(arriving / (1.0 + b));

        CompressorStationResult duty = unit.Compressor.Compress(
            suction.Pressure, suction.Temperature, station.DischargePressure, compressed);
        DriverDuty driver = unit.Driver.Evaluate(duty.ShaftPower);

        double enthalpyRise = compressed.KilogramsPerSecond * (
            _thermal.SpecificEnthalpy(station.DischargePressure, duty.DischargeTemperature)
            - _thermal.SpecificEnthalpy(suction.Pressure, suction.Temperature));

        Temperature line = duty.DischargeTemperature;
        double cooling = 0.0;
        if (unit.AftercoolerOutletTemperature is Temperature setpoint && setpoint < line)
        {
            cooling = compressed.KilogramsPerSecond * (
                _thermal.SpecificEnthalpy(station.DischargePressure, line)
                - _thermal.SpecificEnthalpy(station.DischargePressure, setpoint));
            line = setpoint;
        }

        return new RouteStationResult
        {
            Name = station.Name,
            Chainage = station.Chainage,
            ArrivingMassFlow = suction.MassFlow,
            FuelMassFlow = driver.FuelMassFlow,
            CompressedMassFlow = compressed,
            SuctionPressure = suction.Pressure,
            SuctionTemperature = suction.Temperature,
            DischargePressure = station.DischargePressure,
            DischargeTemperature = duty.DischargeTemperature,
            LineInletTemperature = line,
            ShaftPower = duty.ShaftPower,
            DriverInputPower = driver.InputPower,
            CoolerDuty = Power.FromWatts(cooling),
            EnergyResidual = Power.FromWatts((double)duty.GasPower.Watts - enthalpyRise)
        };
    }

    /// <summary>State of the gas that a station sends into the line.</summary>
    internal static RouteState LineInlet(RouteStationResult station) =>
        new(station.Chainage, station.DischargePressure, station.LineInletTemperature, station.CompressedMassFlow);

    private static void AddStationWarnings(RouteStationResult s, StationPlanningCriteria criteria, List<string> warnings)
    {
        if (s.SuctionPressure.Pascals < criteria.MinimumSuction - 1.0)
        {
            warnings.Add($"{s.Name}: suction {s.SuctionPressure.Megapascals:F4} MPa is below the minimum suction pressure.");
        }

        if (s.DischargePressure.Pascals > criteria.Discharge + 1.0)
        {
            warnings.Add($"{s.Name}: discharge {s.DischargePressure.Megapascals:F4} MPa is above the station discharge limit.");
        }
    }
}
