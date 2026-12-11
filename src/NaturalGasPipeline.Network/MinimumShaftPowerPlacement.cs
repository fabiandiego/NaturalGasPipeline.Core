using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using UnitsNet;

namespace NaturalGasPipeline.Network;

/// <summary>
/// Method 3: minimise total shaft power locally for a fixed number of stations.
/// Search coordinates are chainages from A (m) and station discharge pressures
/// (Pa absolute). The last discharge is solved to match delivery within 1 Pa.
/// Assumes a steady, isothermal pipeline and a reusable machine catalogue for
/// all stations, configured for the gas used by the planner. The search starts
/// from a feasible layout and reports the best feasible layout it visits.
/// </summary>
public sealed class MinimumShaftPowerPlacement : IStationPlacementMethod
{
    private const double PressureTolerance = 1.0; // Pa
    private const double MinimumChainageStep = 1.0; // m
    private const double MinimumPressureStep = 100.0; // Pa
    private readonly StationSetting[]? _initialLayout;

    /// <param name="stationCount">Fixed number of stations, at least one.</param>
    /// <param name="catalog">Machine efficiencies and duty limits for the planner's gas.</param>
    /// <param name="initialLayout">Optional feasible seed in route order, using chainage from A in m and absolute pressures in Pa. The last discharge is solved for the delivery target. Defaults to method 2.</param>
    /// <param name="maximumSweeps">Maximum number of sweeps over the search coordinates.</param>
    public MinimumShaftPowerPlacement(
        int stationCount,
        CompressorCatalog catalog,
        IReadOnlyList<StationSetting>? initialLayout = null,
        int maximumSweeps = 40)
    {
        Guard.NotNull(catalog);

        if (stationCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(stationCount), "At least one station is required.");
        }

        if (initialLayout is not null && initialLayout.Count != stationCount)
        {
            throw new ArgumentException("The starting layout must have the requested number of stations.", nameof(initialLayout));
        }

        if (maximumSweeps < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumSweeps), "At least one search sweep is required.");
        }

        StationCount = stationCount;
        Catalog = catalog;
        MaximumSweeps = maximumSweeps;
        _initialLayout = initialLayout?.ToArray();
    }

    public string Name => $"Minimum shaft power, {StationCount} station(s)";
    public int StationCount { get; }
    public CompressorCatalog Catalog { get; }
    public int MaximumSweeps { get; }

    /// <summary>Searches from the starting layout using the planner's SI pressure, length and flow model.</summary>
    public StationPlan Place(CompressorStationPlanner planner, StationPlanningProblem problem)
    {
        Guard.NotNull(planner);
        PlanningRun run = planner.Begin(problem);
        StationSetting[] settings = _initialLayout?.ToArray() ?? new EqualRatioPlacement(StationCount)
            .Place(planner, problem).Stations.Select(station => new StationSetting(station.Chainage, station.DischargePressure)).ToArray();

        StationPlan best = Evaluate(planner, run, settings)
            ?? throw new StationPlacementInfeasibleException("The starting layout does not meet the pipeline criteria and compressor duty limits.");
        double bestWatts = (double)best.TotalShaftPower!.Value.Watts;
        double chainageStep = run.Route.Length / (4.0 * (StationCount + 1.0));
        double pressureStep = (run.Discharge - run.MinimumSuction) / 4.0;

        bool TryImprove(int index, StationSetting proposal)
        {
            var trial = (StationSetting[])settings.Clone();
            trial[index] = proposal;
            StationPlan? plan = Evaluate(planner, run, trial);
            if (plan?.TotalShaftPower is not Power power || (double)power.Watts >= bestWatts)
            {
                return false;
            }

            settings = trial;
            best = plan;
            bestWatts = (double)power.Watts;
            return true;
        }

        for (int sweep = 0; sweep < MaximumSweeps; sweep++)
        {
            bool improved = false;
            for (int i = 0; i < settings.Length; i++)
            {
                StationSetting station = settings[i];
                Length step = Length.FromMeters(chainageStep);
                improved |= TryImprove(i, station with { Chainage = station.Chainage - step });
                improved |= TryImprove(i, station with { Chainage = station.Chainage + step });
            }

            for (int i = 0; i < settings.Length - 1; i++)
            {
                StationSetting station = settings[i];
                Pressure step = Pressure.FromPascals(pressureStep);
                improved |= TryImprove(i, station with { DischargePressure = station.DischargePressure - step });
                improved |= TryImprove(i, station with { DischargePressure = station.DischargePressure + step });
            }

            if (!improved)
            {
                if (chainageStep <= MinimumChainageStep && pressureStep <= MinimumPressureStep)
                {
                    return best;
                }

                chainageStep *= 0.5;
                pressureStep *= 0.5;
            }
        }

        return best with
        {
            Warnings = best.Warnings.Concat(new[] { "Shaft-power search reached its sweep limit." }).ToArray()
        };
    }

    /// <summary>Evaluates a trial in m, Pa absolute and kg/s, with shaft power in W.</summary>
    private StationPlan? Evaluate(CompressorStationPlanner planner, PlanningRun run, StationSetting[] settings)
    {
        double previous = 0.0;
        foreach (StationSetting station in settings)
        {
            double chainage = station.Chainage.Meters;
            if (!(chainage > previous + 1e-6) || !(chainage < run.Route.Length - 1e-6))
            {
                return null;
            }

            previous = chainage;
        }

        StationPlan plan;
        try
        {
            double discharge = run.DischargeForTargetDelivery(previous);
            settings[^1] = settings[^1] with { DischargePressure = Pressure.FromPascals(discharge) };
            if (settings.Any(s => s.DischargePressure.Pascals <= 0.0 || s.DischargePressure.Pascals > run.Discharge + PressureTolerance))
            {
                return null;
            }

            plan = planner.EvaluateLayout(run, settings);
        }
        catch (FlowCapacityExceededException)
        {
            return null;
        }
        catch (ArgumentException exception) when (exception.ParamName == "stations")
        {
            return null;
        }

        if (Math.Abs(plan.DeliveryPressure.Pascals - run.DeliveryPressure) > PressureTolerance ||
            plan.Stations.Any(s => s.SuctionPressure.Pascals < run.MinimumSuction - PressureTolerance) ||
            !run.MeetsOperatingLimits(plan.Sections))
        {
            return null;
        }

        var stations = new PlannedStation[plan.StationCount];
        double watts = 0.0;
        for (int i = 0; i < stations.Length; i++)
        {
            PlannedStation station = plan.Stations[i];
            CompressorSelection? equipment = Catalog.Select(
                station.SuctionPressure, station.SuctionTemperature, station.DischargePressure, plan.MassFlow);

            if (equipment is null)
            {
                return null;
            }

            stations[i] = station with { Equipment = equipment };
            watts += (double)equipment.Performance.ShaftPower.Watts;
        }

        return plan with { Method = Name, Stations = stations, TotalShaftPower = Power.FromWatts(watts) };
    }
}
