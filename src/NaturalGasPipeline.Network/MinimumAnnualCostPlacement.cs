using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using UnitsNet;

namespace NaturalGasPipeline.Network;

/// <summary>Cost components in the input currency per year.</summary>
public sealed record StationAnnualCost(double PipeCapital, double StationCapital, double ShaftEnergy)
{
    public double Total => PipeCapital + StationCapital + ShaftEnergy;
}

/// <summary>
/// Annualised capital plus energy cost for a fixed-diameter route and constant
/// operating duty. All monetary values use one caller-chosen currency. Capital
/// rates already include any annualisation, and energy price is per delivered
/// shaft joule so the caller can account for the drive and energy supply.
/// </summary>
public sealed class AnnualStationCostModel
{
    /// <param name="annualPipeCapitalPerMeter">Annualised pipe capital per metre of route, in currency/(m·year).</param>
    /// <param name="annualCapitalPerStation">Uniform annualised capital per station, in currency/year.</param>
    /// <param name="energyPricePerShaftJoule">Cost per joule delivered to the compressor shaft, in currency/J.</param>
    /// <param name="operatingSecondsPerYear">Time at the design duty, in s/year, up to 366 days.</param>
    public AnnualStationCostModel(
        double annualPipeCapitalPerMeter,
        double annualCapitalPerStation,
        double energyPricePerShaftJoule,
        double operatingSecondsPerYear)
    {
        AnnualPipeCapitalPerMeter = RequireNonNegative(annualPipeCapitalPerMeter, nameof(annualPipeCapitalPerMeter));
        AnnualCapitalPerStation = RequireNonNegative(annualCapitalPerStation, nameof(annualCapitalPerStation));
        EnergyPricePerShaftJoule = RequireNonNegative(energyPricePerShaftJoule, nameof(energyPricePerShaftJoule));
        OperatingSecondsPerYear = RequireNonNegative(operatingSecondsPerYear, nameof(operatingSecondsPerYear));

        if (operatingSecondsPerYear > 366.0 * 86400.0)
        {
            throw new ArgumentOutOfRangeException(nameof(operatingSecondsPerYear), "Annual operating time must fit in a year.");
        }
    }

    public double AnnualPipeCapitalPerMeter { get; }
    public double AnnualCapitalPerStation { get; }
    public double EnergyPricePerShaftJoule { get; }
    public double OperatingSecondsPerYear { get; }

    /// <summary>Costs a fixed layout using its route length (m), station count and total shaft power (W).</summary>
    public StationAnnualCost Evaluate(StationPlan plan)
    {
        Guard.NotNull(plan);

        if (plan.TotalShaftPower is not Power shaftPower)
        {
            throw new ArgumentException("The plan must include total shaft power.", nameof(plan));
        }

        var cost = new StationAnnualCost(
            AnnualPipeCapitalPerMeter * plan.RouteLength.Meters,
            AnnualCapitalPerStation * plan.StationCount,
            AnnualEnergyCost(shaftPower));
        if (!double.IsFinite(cost.Total))
        {
            throw new InvalidOperationException("Annual cost exceeds the numeric range.");
        }

        return cost;
    }

    /// <summary>Annual capital and shaft energy cost for a station drawing the stated power (W).</summary>
    internal double AnnualCostForStation(Power shaftPower) => AnnualCapitalPerStation + AnnualEnergyCost(shaftPower);

    private double AnnualEnergyCost(Power shaftPower) =>
        (double)shaftPower.Watts * OperatingSecondsPerYear * EnergyPricePerShaftJoule;

    private static double RequireNonNegative(double value, string parameter)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new ArgumentOutOfRangeException(parameter, value, "Cost and operating-time inputs must be finite and non-negative.");
        }

        return value;
    }
}

/// <summary>
/// Method 4: compare annual cost across the supplied station counts for the
/// same route, diameter and duty. Positive counts use the local shaft-power
/// search of method 3, since capital is constant for a given count under this
/// cost model. Zero stations is eligible if the unboosted outlet meets the
/// delivery target and the route meets its operating limits.
/// </summary>
public sealed class MinimumAnnualCostPlacement : IStationPlacementMethod
{
    private readonly int[] _stationCounts;
    private readonly CompressorCatalog _catalog;
    private readonly AnnualStationCostModel _costModel;

    public MinimumAnnualCostPlacement(
        IEnumerable<int> stationCounts, CompressorCatalog catalog, AnnualStationCostModel costModel)
    {
        Guard.NotNull(stationCounts);
        Guard.NotNull(catalog);
        Guard.NotNull(costModel);
        _stationCounts = stationCounts.Distinct().OrderBy(count => count).ToArray();
        if (_stationCounts.Length == 0 || _stationCounts[0] < 0)
        {
            throw new ArgumentException("Supply at least one non-negative station count.", nameof(stationCounts));
        }

        _catalog = catalog;
        _costModel = costModel;
    }

    public string Name => "Minimum annual cost";

    /// <summary>Compares feasible plans at the common design flow (kg/s) and pressure criteria (Pa absolute).</summary>
    public StationPlan Place(CompressorStationPlanner planner, StationPlanningProblem problem)
    {
        Guard.NotNull(planner);
        PlanningRun run = planner.Begin(problem);
        StationPlan? best = null;

        foreach (int count in _stationCounts)
        {
            StationPlan plan;
            try
            {
                if (count == 0)
                {
                    plan = planner.EvaluateLayout(run, Array.Empty<StationSetting>());
                    if (plan.DeliveryPressure.Pascals < run.DeliveryPressure - 1.0 || !run.MeetsOperatingLimits(plan.Sections))
                    {
                        continue;
                    }

                    plan = plan with { TotalShaftPower = Power.Zero };
                }
                else
                {
                    plan = new MinimumShaftPowerPlacement(count, _catalog).Place(planner, problem);
                }
            }
            catch (StationPlacementInfeasibleException)
            {
                continue;
            }
            catch (FlowCapacityExceededException)
            {
                continue;
            }

            StationAnnualCost cost = _costModel.Evaluate(plan);
            if (best?.AnnualCost is not StationAnnualCost previous || cost.Total < previous.Total)
            {
                best = plan with { Method = Name, AnnualCost = cost };
            }
        }

        return best ?? throw new StationPlacementInfeasibleException("No feasible layout was found for the supplied station counts.");
    }
}
