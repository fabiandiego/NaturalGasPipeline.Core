using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Hydraulics;
using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;
using Xunit.Abstractions;

namespace NaturalGasPipeline.Network.Tests;

/// <summary>
/// Methods 1 and 2 on the non-isothermal route. The reference is the isothermal
/// planner, which both must reproduce when the gas stays at soil temperature
/// and no fuel is taken.
/// </summary>
public class NonIsothermalPlacementTests
{
    private static readonly Temperature Soil = Temperature.FromDegreesCelsius(10.0);
    private static readonly RealisticCasesTests.ExampleCase Case = RealisticCasesTests.Cases.Single(x => x.Id == "R3");
    private static readonly GasMixture Gas = RealisticCasesTests.Mixture(Case);
    private static readonly MolarMass M = Gas.CalculateMolarMass();
    private static readonly Aga8DetailModel Z = new(Gas);

    private readonly ITestOutputHelper _output;

    public NonIsothermalPlacementTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>5.0 MPa: the last station is trimmed. 7.0 MPa: an extra station is needed near B.</summary>
    [Theory]
    [InlineData(5.0)]
    [InlineData(7.0)]
    public void MaximumSpacing_AtSoilTemperature_ReproducesIsothermalMethod1(double deliveryMPa)
    {
        StationPlanningProblem problem = Problem(deliveryMPa);
        StationPlan expected = Planner().Plan(problem, new MaximumSpacingPlacement());

        NonIsothermalRouteSolution s = Placement(1e7, Isothermal()).MaximumSpacing(problem, Soil, RouteFlowBasis.Supply);

        AssertSameLayout(expected, s);
    }

    [Fact]
    public void EqualRatio_AtSoilTemperature_ReproducesIsothermalMethod2()
    {
        StationPlanningProblem problem = Problem(5.0);
        StationPlan expected = Planner().Plan(problem, new EqualRatioPlacement(4));

        NonIsothermalRouteSolution s = Placement(1e7, Isothermal()).EqualRatio(problem, Soil, RouteFlowBasis.Supply, 4);

        AssertSameLayout(expected, s);
    }

    [Fact]
    public void WarmGasWithFuel_MeetsTheCriteria_AndDeliversTheDesignFlow()
    {
        StationPlanningProblem problem = Problem(5.0);
        NonIsothermalStationPlacement placement = Placement(3.0, Turbine());

        NonIsothermalRouteSolution one = placement.MaximumSpacing(problem, Soil, RouteFlowBasis.Delivery);
        NonIsothermalRouteSolution two = placement.EqualRatio(problem, Soil, RouteFlowBasis.Delivery, one.Stations.Count);

        foreach (NonIsothermalRouteSolution s in new[] { one, two })
        {
            Assert.Equal(5.0e6, s.DeliveryPressure.Pascals, 20.0);
            Assert.Equal(400.0, s.DeliveredMassFlow.KilogramsPerSecond, 1e-5);
            Assert.Equal(400.0 + s.TotalFuelMassFlow.KilogramsPerSecond, s.SupplyMassFlow.KilogramsPerSecond, 1e-5);
            Assert.All(s.Stations, x => Assert.True(x.SuctionPressure.Pascals >= 5.0e6 - 1.0));
            Assert.All(s.Stations, x => Assert.True(x.FuelMassFlow.KilogramsPerSecond > 0.0));
        }

        double suction = two.Stations[0].SuctionPressure.Pascals;
        Assert.All(two.Stations, x => Assert.Equal(suction, x.SuctionPressure.Pascals, 1.0));
        Assert.All(two.Stations, x => Assert.Equal(8.0e6, x.DischargePressure.Pascals, 1e-3));
    }

    [Fact]
    public void ShortRoute_NeedsNoStation()
    {
        StationPlanningProblem problem = Problem(5.0) with { Route = Route((0, 0), (40, 0)) };
        NonIsothermalStationPlacement placement = Placement(3.0, Turbine());

        NonIsothermalRouteSolution s = placement.MaximumSpacing(problem, Soil, RouteFlowBasis.Delivery);

        Assert.Empty(s.Stations);
        Assert.True(s.DeliveryPressure.Megapascals > 5.0);
        Assert.Throws<StationPlacementInfeasibleException>(() => placement.EqualRatio(problem, Soil, RouteFlowBasis.Delivery, 1));
    }

    [Fact]
    public void InfeasibleOrInvalidInputs_AreRejected()
    {
        NonIsothermalStationPlacement placement = Placement(3.0, Turbine());

        Assert.Throws<StationPlacementInfeasibleException>(() => placement.EqualRatio(Problem(5.0), Soil, RouteFlowBasis.Supply, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => placement.EqualRatio(Problem(5.0), Soil, RouteFlowBasis.Supply, 0));
        // Target above the discharge limit.
        Assert.Throws<StationPlacementInfeasibleException>(() => placement.MaximumSpacing(
            Problem(5.0) with { Criteria = Criteria(8.5, 5.0) }, Soil, RouteFlowBasis.Supply));
        // Inlet not above the minimum suction.
        Assert.Throws<ArgumentException>(() => placement.MaximumSpacing(
            Problem(5.0) with { Criteria = Criteria(5.0, 8.0) }, Soil, RouteFlowBasis.Supply));
    }

    /// <summary>
    /// Ruby as shipped (0.010 mm), fuel burnt on the way, design flow delivered. Soil and supply
    /// 15 °C, K and turbine efficiency 0.36 are assumed: a sensitivity, not a validation.
    /// Expected values are regression values.
    /// </summary>
    [Theory]
    [InlineData(10.0, 2, 360.0, 678.5, 45.1)]
    [InlineData(3.0, 2, 381.3, 712.5, 49.9)]
    public void Ruby_MinimumCount_Sensitivity(double k, int count, double km1, double km2, double shaftMw)
    {
        (_, StationPlanningProblem problem) = RealisticCasesTests.Setup(Case, Case.FlowMMm3PerDay, Case.DeliveryMPa, 0.010);
        var soil = Temperature.FromDegreesCelsius(15.0);
        var placement = new NonIsothermalStationPlacement(
            new NonIsothermalRouteSolver(Model(), new Aga8ThermalModel(Gas), new PipeHeatExchange(soil, k)), Turbine());

        var watch = System.Diagnostics.Stopwatch.StartNew();
        NonIsothermalRouteSolution minimum = placement.MaximumSpacing(problem, soil, RouteFlowBasis.Delivery);
        NonIsothermalRouteSolution s = placement.EqualRatio(problem, soil, RouteFlowBasis.Delivery, minimum.Stations.Count);

        _output.WriteLine($"RUBY K {k}: N {s.Stations.Count}, shaft {s.TotalShaftPower.Megawatts:F1} MW, fuel {s.TotalFuelMassFlow.KilogramsPerSecond:F3} kg/s, Malin {s.DeliveryPressure.Megapascals:F4} MPa, {watch.Elapsed.TotalSeconds:F1} s");
        foreach (RouteStationResult r in s.Stations)
            _output.WriteLine($"  km {r.Chainage.Kilometers:F1}: {r.SuctionPressure.Megapascals:F3} MPa {r.SuctionTemperature.DegreesCelsius:F1} C -> {r.DischargeTemperature.DegreesCelsius:F1} C, {r.ShaftPower.Megawatts:F1} MW");

        Assert.Equal(count, s.Stations.Count);
        Assert.Equal(km1, s.Stations[0].Chainage.Kilometers, 0.2);
        Assert.Equal(km2, s.Stations[1].Chainage.Kilometers, 0.2);
        Assert.Equal(shaftMw, (double)s.TotalShaftPower.Megawatts, 0.1);
    }

    private static void AssertSameLayout(StationPlan expected, NonIsothermalRouteSolution actual)
    {
        Assert.Equal(expected.StationCount, actual.Stations.Count);
        Assert.Equal(expected.DeliveryPressure.Pascals, actual.DeliveryPressure.Pascals, 20.0);
        foreach ((PlannedStation e, RouteStationResult a) in expected.Stations.Zip(actual.Stations))
        {
            Assert.Equal(e.Chainage.Meters, a.Chainage.Meters, 5.0);
            Assert.Equal(e.SuctionPressure.Pascals, a.SuctionPressure.Pascals, 200.0);
            Assert.Equal(e.DischargePressure.Pascals, a.DischargePressure.Pascals, 200.0);
        }
    }

    private static IsothermalSegmentModel Model() => new(M, Z, new LeeGonzalezEakinViscosityModel(), new ColebrookWhiteModel());

    private static CompressorStationPlanner Planner() => new(Model(), Soil, M, Z, 1.28);

    private static NonIsothermalStationPlacement Placement(double k, StationEquipment equipment) =>
        new(new NonIsothermalRouteSolver(Model(), new Aga8ThermalModel(Gas), new PipeHeatExchange(Soil, k)), equipment);

    private static CompressorStation Compressor() => new("assumed", new CompressorStage(
        M, Z, 1.28, CompressionEfficiencyBasis.Isentropic, 0.80, 0.98), 1);

    /// <summary>Electric drive and gas cooled to soil temperature: the isothermal planner's assumptions.</summary>
    private static StationEquipment Isothermal() => new(Compressor(), CompressorDriver.Electric(1.0), Soil);

    private static StationEquipment Turbine() => new(
        Compressor(), CompressorDriver.GasTurbine(0.36, FuelProperties.Calculate(Gas).LhvJPerKg));

    private static ProfilePoint[] Route(params (double Km, double M)[] points) =>
        points.Select(p => new ProfilePoint(Length.FromKilometers(p.Km), Length.FromMeters(p.M))).ToArray();

    private static StationPlanningCriteria Criteria(double deliveryMPa, double suctionMPa) => StationPlanningCriteria.Create(
        Pressure.FromMegapascals(8.0), Pressure.FromMegapascals(deliveryMPa),
        minimumSuctionPressure: Pressure.FromMegapascals(suctionMPa), maximumStepLength: Length.FromKilometers(2.0));

    private static StationPlanningProblem Problem(double deliveryMPa) => new()
    {
        Route = Route((0, 0), (150, 400), (320, 100), (500, 300)),
        InternalDiameter = Length.FromMillimeters(990.0),
        AbsoluteRoughness = Length.FromMillimeters(0.010),
        MassFlow = MassFlow.FromKilogramsPerSecond(400.0),
        Criteria = Criteria(deliveryMPa, 5.0)
    };
}
