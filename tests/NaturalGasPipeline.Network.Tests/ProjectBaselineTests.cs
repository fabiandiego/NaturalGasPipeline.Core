using NaturalGasPipeline.Core.Flow;
using UnitsNet;
using Xunit;
using Xunit.Abstractions;
using ExampleCase = NaturalGasPipeline.Network.Tests.RealisticCasesTests.ExampleCase;

namespace NaturalGasPipeline.Network.Tests;

/// <summary>
/// Baseline of docs/BASELINE.md: the engine against published data of Ruby and
/// TAP. Sources are catalogue IDs (docs/references/catalogue.md).
///
/// The expected numbers are calculated results frozen as regression values, not
/// published ones. A passing test means that the report is still reproducible,
/// not that the model is accurate. Shaft power = isentropic / (0.80 × 0.98),
/// both efficiencies assumed.
/// </summary>
public class ProjectBaselineTests
{
    private const double KilometersPerMile = 1.609344;
    private const double MegawattsPerHorsepower = 745.699872e-6;
    private const double ShaftEfficiency = 0.80 * 0.98;

    /// <summary>Ruby stations: milepost, ISO and site horsepower (PROJ-01, §4.1.2.1 and Table 4.1-2).</summary>
    private static readonly (string Name, double Milepost, double IsoHp, double SiteHp)[] RubyStations =
    {
        ("Wildcat Hills", 172.5, 28668, 16787),
        ("Wieland Flat", 330.3, 39662, 27004),
        ("Desert Valley", 476.4, 19831, 9090),
    };

    private readonly ITestOutputHelper _output;

    public ProjectBaselineTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Ruby_PublishedPowerTotals()
    {
        Assert.Equal(88161, RubyStations.Sum(s => s.IsoHp));
        Assert.Equal(39.43, RubyStations.Sum(s => s.SiteHp) * MegawattsPerHorsepower, 2);
    }

    /// <summary>
    /// Stations at their published mileposts, each discharging at 1440 psig.
    /// Suction and delivery pressures are results. Wall in inches (PROJ-02
    /// range), roughness in mm (0.0457 bare steel; 0.010 shipped case and 0.005, FLOW-05).
    /// </summary>
    [Theory]
    [InlineData(0.600, 0.0457, 20.8, 24.0, 15.8, 5.713)]
    [InlineData(0.600, 0.010, 13.8, 17.4, 11.1, 6.829)]
    [InlineData(0.600, 0.005, 12.2, 15.8, 9.9, 7.110)]
    [InlineData(0.541, 0.005, 11.9, 15.5, 9.7, 7.163)]
    public void Ruby_PublishedSites_FullDischargePressure(
        double wallInch, double roughnessMm, double wildcatMw, double wielandMw, double desertMw, double deliveryMPa)
    {
        (CompressorStationPlanner planner, StationPlanningProblem problem) = Ruby(wallInch, roughnessMm);
        StationPlan plan = planner.EvaluateLayout(
            problem, RubyStations.Select(s => At(s.Milepost, problem.Criteria.InletPressure.Pascals)).ToArray());
        Print($"Ruby sites, wall {wallInch} in, roughness {roughnessMm} mm", plan);

        Assert.Equal(wildcatMw, ShaftMw(plan.Stations[0]), 0.1);
        Assert.Equal(wielandMw, ShaftMw(plan.Stations[1]), 0.1);
        Assert.Equal(desertMw, ShaftMw(plan.Stations[2]), 0.1);
        Assert.Equal(deliveryMPa, plan.DeliveryPressure.Megapascals, 0.01);
    }

    /// <summary>
    /// Each station limited to its published site power as well as to 1440 psig.
    /// The delivery pressure shows whether that power can move the design flow;
    /// null means that the gas does not reach the end of the route.
    /// </summary>
    [Theory]
    [InlineData(0.0457, null)]
    [InlineData(0.010, 5.601)]
    [InlineData(0.005, 6.268)]
    public void Ruby_PublishedSites_LimitedToSitePower(double roughnessMm, double? deliveryMPa)
    {
        (CompressorStationPlanner planner, StationPlanningProblem problem) = Ruby(0.600, roughnessMm);
        double maximum = problem.Criteria.InletPressure.Pascals;
        var discharges = RubyStations.Select(_ => maximum).ToArray();

        // Stations downstream of the one being set stay at full pressure until their turn.
        // null: the flow stops before the end of the route.
        StationPlan? Evaluate()
        {
            try
            {
                return planner.EvaluateLayout(problem, RubyStations.Select((s, k) => At(s.Milepost, discharges[k])).ToArray());
            }
            catch (FlowCapacityExceededException)
            {
                return null;
            }
        }

        StationPlan? plan = Evaluate();
        for (int i = 0; i < RubyStations.Length && plan is not null; i++)
        {
            double limit = RubyStations[i].SiteHp * MegawattsPerHorsepower;
            if (ShaftMw(plan.Stations[i]) <= limit)
            {
                continue;
            }

            // Highest discharge within the power limit; a blocked flow needs more pressure, not less.
            double low = plan.Stations[i].SuctionPressure.Pascals;
            double high = maximum;
            while (high - low > 1000.0)
            {
                discharges[i] = 0.5 * (low + high);
                StationPlan? trial = Evaluate();
                if (trial is not null && ShaftMw(trial.Stations[i]) > limit)
                {
                    high = discharges[i];
                }
                else
                {
                    low = discharges[i];
                }
            }

            discharges[i] = low;
            plan = Evaluate();
        }

        if (plan is null)
        {
            _output.WriteLine($"BASELINE Ruby sites at site power, roughness {roughnessMm} mm: the design flow does not reach Malin; " +
                              $"discharges {string.Join(", ", discharges.Select(d => (d / 1e6).ToString("F3")))} MPa(a)");
            Assert.Null(deliveryMPa);
            return;
        }

        Print($"Ruby sites at site power, roughness {roughnessMm} mm", plan);
        Assert.NotNull(deliveryMPa);
        Assert.Equal(deliveryMPa!.Value, plan.DeliveryPressure.Megapascals, 0.02);
        Assert.All(plan.Stations.Zip(RubyStations), x => Assert.True(ShaftMw(x.First) <= x.Second.SiteHp * MegawattsPerHorsepower + 1e-6));
    }

    /// <summary>
    /// TAP at the published maximum hourly flow (PROJ-04), Kipoi to ACS03 at km
    /// 759, where the line becomes 36 in (PROJ-06). Wall in mm (PROJ-07).
    /// </summary>
    [Theory]
    [InlineData(17.5, 0.0457, 6.379)]
    [InlineData(17.5, 0.010, 7.091)]
    [InlineData(17.5, 0.005, 7.265)]
    [InlineData(21.0, 0.0457, 6.248)]
    public void Tap_InitialCapacity_ArrivalAtFier(double wallMm, double roughnessMm, double arrivalMPa)
    {
        StationPlan plan = Tap(wallMm, roughnessMm, 1.0);
        Print($"TAP 10 bcm/y, wall {wallMm} mm, roughness {roughnessMm} mm", plan);

        Assert.Equal(0, plan.StationCount);
        Assert.Equal(arrivalMPa, plan.DeliveryPressure.Megapascals, 0.01);
    }

    /// <summary>TAP at twice that flow, with the published 59 bar at the ACS03 inlet (PROJ-08) as the target.</summary>
    [Theory]
    [InlineData(17.5, 0.0457, 3, 85.9)]
    [InlineData(17.5, 0.010, 2, 66.3)]
    [InlineData(17.5, 0.005, 2, 55.0)]
    [InlineData(21.0, 0.0457, 3, 91.9)]
    public void Tap_ExpandedCapacity_StationsAndPower(double wallMm, double roughnessMm, int stations, double shaftMw)
    {
        StationPlan plan = Tap(wallMm, roughnessMm, 2.0);
        Print($"TAP 20 bcm/y, wall {wallMm} mm, roughness {roughnessMm} mm", plan);

        Assert.Equal(stations, plan.StationCount);
        Assert.Equal(shaftMw, plan.Stations.Sum(ShaftMw), 0.2);
    }

    private static (CompressorStationPlanner Planner, StationPlanningProblem Problem) Ruby(double wallInch, double roughnessMm)
    {
        ExampleCase c = RealisticCasesTests.Cases.Single(x => x.Id == "R3") with
        {
            InternalDiameterMm = (42.0 - 2.0 * wallInch) * 25.4
        };
        return RealisticCasesTests.Setup(c, c.FlowMMm3PerDay, c.DeliveryMPa, roughnessMm);
    }

    private static StationPlan Tap(double wallMm, double roughnessMm, double flowMultiple)
    {
        const double inletOfFierStationMPa = 5.9; // "59 bar"; the source does not say gauge or absolute
        const double maximumFlowMMm3PerDay = 1.35e6 * 24.0 / 1.0e6;

        ExampleCase shipped = RealisticCasesTests.Cases.Single(x => x.Id == "R1");
        ExampleCase c = shipped with
        {
            InternalDiameterMm = 48.0 * 25.4 - 2.0 * wallMm,
            // Shipped terrain cut at km 759; elevation interpolated between km 740 (50 m) and km 765 (10 m).
            Route = shipped.Route.Take(shipped.Route.Length - 1).Append((759.0, 19.6)).ToArray()
        };
        (CompressorStationPlanner planner, StationPlanningProblem problem) =
            RealisticCasesTests.Setup(c, maximumFlowMMm3PerDay * flowMultiple, inletOfFierStationMPa, roughnessMm);
        return RealisticCasesTests.MinimumCountPlan(planner, problem);
    }

    private static StationSetting At(double milepost, double dischargePascals) =>
        new(Length.FromKilometers(milepost * KilometersPerMile), Pressure.FromPascals(dischargePascals));

    private static double ShaftMw(PlannedStation s) => (double)s.IsentropicPower.Megawatts / ShaftEfficiency;

    private void Print(string title, StationPlan plan)
    {
        _output.WriteLine($"BASELINE {title}: N {plan.StationCount}, shaft {plan.Stations.Sum(ShaftMw):F1} MW, end {plan.DeliveryPressure.Megapascals:F3} MPa(a)");
        foreach (PlannedStation s in plan.Stations)
        {
            _output.WriteLine($"  km {s.Chainage.Kilometers:F1}: {s.SuctionPressure.Megapascals:F3} -> {s.DischargePressure.Megapascals:F3} MPa(a), {ShaftMw(s):F1} MW");
        }
    }
}
