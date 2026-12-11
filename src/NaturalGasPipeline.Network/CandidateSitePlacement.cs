using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using UnitsNet;

namespace NaturalGasPipeline.Network;

/// <summary>
/// Method 5: dynamic programming over candidate chainages from A (m) and a
/// grid of absolute station discharge pressures (Pa). Minimises shaft power
/// (W) or annual cost over those choices. B must receive at least its target
/// pressure. At fixed mass flow, gas and isothermal pipe temperature, future
/// sections depend only on the latest station location and discharge pressure.
/// </summary>
public sealed class CandidateSitePlacement : IStationPlacementMethod
{
    private const double PressureTolerance = 1.0; // Pa
    private const double ChainageTolerance = 1e-6; // m
    private readonly double[] _sites;
    private readonly double[] _pressures;
    private readonly CompressorCatalog _catalog;
    private readonly AnnualStationCostModel? _costModel;

    private sealed record State(
        double Chainage, double DischargePressure, double Score, State? Previous, CompressorSelection? Equipment);

    /// <param name="candidateSites">Buildable locations, measured along the route from A (m).</param>
    /// <param name="dischargePressures">Absolute discharge pressure choices (Pa), shared by all candidate sites.</param>
    /// <param name="catalog">Machine efficiencies and duty limits for the planner's gas and site conditions.</param>
    /// <param name="costModel">Optional annual cost model. Null minimises shaft power.</param>
    public CandidateSitePlacement(
        IEnumerable<Length> candidateSites,
        IEnumerable<Pressure> dischargePressures,
        CompressorCatalog catalog,
        AnnualStationCostModel? costModel = null)
    {
        Guard.NotNull(candidateSites);
        Guard.NotNull(dischargePressures);
        Guard.NotNull(catalog);

        _sites = candidateSites.Select(site => site.Meters).OrderBy(site => site).ToArray();
        _pressures = dischargePressures.Select(pressure => pressure.Pascals).Distinct().OrderBy(pressure => pressure).ToArray();
        if (_sites.Any(site => !double.IsFinite(site) || site <= 0.0))
        {
            throw new ArgumentOutOfRangeException(nameof(candidateSites), "Candidate chainages from A must be finite and positive.");
        }

        if ((_sites.Length > 0 && _pressures.Length == 0) || _pressures.Any(pressure => !double.IsFinite(pressure) || pressure <= 0.0))
        {
            throw new ArgumentOutOfRangeException(nameof(dischargePressures), "Candidate sites require a grid of finite positive discharge pressures.");
        }

        _catalog = catalog;
        _costModel = costModel;
    }

    public string Name => _costModel is null ? "Candidate sites, minimum shaft power" : "Candidate sites, minimum annual cost";

    /// <summary>Evaluates routes at the problem's design mass flow (kg/s) and absolute pressure limits (Pa).</summary>
    public StationPlan Place(CompressorStationPlanner planner, StationPlanningProblem problem)
    {
        Guard.NotNull(planner);
        PlanningRun run = planner.Begin(problem);
        double previousSite = 0.0;
        foreach (double site in _sites)
        {
            if (site <= previousSite + ChainageTolerance || site >= run.Route.Length - ChainageTolerance)
            {
                throw new ArgumentException("Candidate sites must be distinct and strictly inside the route.");
            }

            previousSite = site;
        }

        double pressureLimit = Math.Min(run.Discharge,
            problem.Criteria.MaximumAllowableOperatingPressure?.Pascals ?? double.PositiveInfinity);
        double[] pressures = _pressures.Where(pressure => pressure <= pressureLimit + PressureTolerance).ToArray();
        var states = new List<State> { new(0.0, run.InletPressure, 0.0, null, null) };

        foreach (double site in _sites)
        {
            var bestAtSite = new State?[pressures.Length];
            foreach (State source in states)
            {
                PlanningRun.March? connection = Connect(run, source, site);
                if (connection is null || connection.Pressure < run.MinimumSuction - PressureTolerance)
                {
                    continue;
                }

                for (int i = 0; i < pressures.Length; i++)
                {
                    double discharge = pressures[i];
                    if (discharge <= connection.Pressure || bestAtSite[i]?.Score <= source.Score)
                    {
                        continue;
                    }

                    CompressorSelection? equipment = _catalog.Select(
                        Pressure.FromPascals(connection.Pressure), planner.FlowingTemperature,
                        Pressure.FromPascals(discharge), problem.MassFlow);
                    if (equipment is null)
                    {
                        continue;
                    }

                    Power power = equipment.Performance.ShaftPower;
                    double score = source.Score + (_costModel?.AnnualCostForStation(power) ?? (double)power.Watts);
                    if (!double.IsFinite(score))
                    {
                        throw new InvalidOperationException("The candidate-site objective exceeds the numeric range.");
                    }

                    if (bestAtSite[i] is not State current || score < current.Score)
                    {
                        bestAtSite[i] = new State(site, discharge, score, source, equipment);
                    }
                }
            }

            states.AddRange(bestAtSite.OfType<State>());
        }

        State? best = null;
        foreach (State state in states)
        {
            if (best?.Score <= state.Score)
            {
                continue;
            }

            PlanningRun.March? connection = Connect(run, state, run.Route.Length);
            if (connection is not null && connection.Pressure >= run.DeliveryPressure - PressureTolerance)
            {
                best = state;
            }
        }

        if (best is null)
        {
            throw new StationPlacementInfeasibleException("The candidate sites and pressure grid do not provide a feasible layout.");
        }

        var path = new Stack<State>();
        for (State state = best; state.Previous is not null; state = state.Previous)
        {
            path.Push(state);
        }

        StationSetting[] settings = path.Select(state => new StationSetting(
            Length.FromMeters(state.Chainage), Pressure.FromPascals(state.DischargePressure))).ToArray();
        StationPlan plan = planner.EvaluateLayout(run, settings);
        PlannedStation[] stations = plan.Stations.Zip(path, (station, state) => station with { Equipment = state.Equipment }).ToArray();
        double watts = stations.Sum(station => (double)station.Equipment!.Performance.ShaftPower.Watts);
        plan = plan with { Method = Name, Stations = stations, TotalShaftPower = Power.FromWatts(watts) };

        return _costModel is null ? plan : plan with { AnnualCost = _costModel.Evaluate(plan) };
    }

    /// <summary>Marches from a state's absolute pressure in Pa to a downstream chainage from A in m.</summary>
    private static PlanningRun.March? Connect(PlanningRun run, State source, double destination)
    {
        try
        {
            PlanningRun.March connection = run.Forward(source.Chainage, source.DischargePressure, stopAt: null, end: destination);
            return run.MeetsOperatingLimits(source.DischargePressure, connection.Segments) ? connection : null;
        }
        catch (FlowCapacityExceededException)
        {
            return null;
        }
    }
}
