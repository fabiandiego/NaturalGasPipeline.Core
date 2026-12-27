using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using NaturalGasPipeline.Hydraulics;
using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;
using Xunit.Abstractions;

namespace NaturalGasPipeline.Network.Tests;

/// <summary>
/// Non-isothermal route with stations and fuel withdrawals (phase 9).
/// Analytic limits, conservation of mass and energy, and the published
/// steady-state case of HEAT-02. The gas of the synthetic cases is the HEAT-02 gas.
/// </summary>
public class NonIsothermalRouteTests
{
    private const double SoilK = 278.15;

    private readonly ITestOutputHelper _output;

    public NonIsothermalRouteTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // ------------------------------------------------------------ pipe temperature

    [Fact]
    public void ConstantProperties_FlatPipe_FollowsExponentialDecay()
    {
        const double cp = 2500.0, k = 3.0, flow = 300.0, inletK = 320.0;
        var solver = new NonIsothermalRouteSolver(Model(), new ConstantThermalModel(cp, 0.0), Heat(k));

        NonIsothermalRouteSolution s = solver.SolveFromSupply(Problem(flow), Temperature.FromKelvins(inletK), NoStations);

        Assert.All(s.Profile, p => Assert.Equal(
            SoilK + (inletK - SoilK) * Math.Exp(-k * p.Chainage.Meters / (flow * cp)), p.Temperature.Kelvins, 1e-8));
        Assert.Equal(flow * cp * (inletK - s.DeliveryTemperature.Kelvins), W(s.HeatToSurroundings), 1.0);
    }

    [Fact]
    public void VeryHighHeatExchange_AtSoilTemperature_ReproducesIsothermalPlanner()
    {
        StationPlanningProblem problem = Problem(400.0, climb: 300.0);
        var planner = new CompressorStationPlanner(Model(), Temperature.FromKelvins(SoilK), M, Z, 1.3);

        NonIsothermalRouteSolution s = Solver(1e7).SolveFromSupply(problem, Temperature.FromKelvins(SoilK), NoStations);

        double isothermal = planner.EvaluateLayout(problem, Array.Empty<StationSetting>()).DeliveryPressure.Pascals;
        Assert.Equal(isothermal, s.DeliveryPressure.Pascals, 1.0);
    }

    /// <summary>No heat exchange: h + g·z is conserved, so the gas cools by Joule–Thomson and by climbing.</summary>
    [Theory]
    [InlineData(0.0)]
    [InlineData(800.0)]
    [InlineData(-800.0)]
    public void Adiabatic_ConservesEnthalpyPlusPotentialEnergy(double climb)
    {
        NonIsothermalRouteSolution s = Solver(0.0).SolveFromSupply(
            Problem(400.0, climb: climb), Temperature.FromKelvins(300.0), NoStations);

        double h1 = Thermal.SpecificEnthalpy(s.Profile[0].Pressure, s.Profile[0].Temperature);
        double h2 = Thermal.SpecificEnthalpy(s.DeliveryPressure, s.DeliveryTemperature);
        Assert.Equal(h1, h2 + PhysicalConstants.StandardGravity * climb, 1.0); // J/kg; 1 J/kg is about 0.4 mK
        Assert.Equal(0.0, W(s.HeatToSurroundings));
        if (climb >= 0) Assert.True(s.DeliveryTemperature.Kelvins < 299.0);
    }

    [Fact]
    public void JouleThomson_CoolsGasBelowSoilTemperature()
    {
        NonIsothermalRouteSolution s = Solver(0.5).SolveFromSupply(
            Problem(400.0), Temperature.FromKelvins(SoilK), NoStations);

        Assert.True(s.DeliveryTemperature.Kelvins < SoilK - 1.0);
        Assert.True(W(s.HeatToSurroundings) < 0.0); // heat flows from the soil to the gas
    }

    [Fact]
    public void PipeEnergyBalance_ClosesAndStepIsConverged()
    {
        NonIsothermalRouteSolution Run(double stepKm) => Solver(3.0).SolveFromSupply(
            Problem(400.0, climb: 500.0, stepKm: stepKm), Temperature.FromKelvins(315.0), NoStations);

        NonIsothermalRouteSolution coarse = Run(1.0), fine = Run(0.25);

        Assert.True(Math.Abs(W(coarse.PipeEnergyResidual)) < 1e-4 * W(coarse.HeatToSurroundings));
        Assert.Equal(fine.DeliveryTemperature.Kelvins, coarse.DeliveryTemperature.Kelvins, 0.002);
        Assert.Equal(fine.DeliveryPressure.Pascals, coarse.DeliveryPressure.Pascals, 50.0);
    }

    [Fact]
    public void OverallCoefficient_ConvertsWithItsReferenceDiameter()
    {
        PipeHeatExchange h = PipeHeatExchange.FromOverallCoefficient(
            Temperature.FromKelvins(SoilK), 2.0, Length.FromMeters(1.0));
        Assert.Equal(2.0 * Math.PI, h.LinearCoefficient, 12);
    }

    // ------------------------------------------------------------ published case

    /// <summary>
    /// Heat-loss coefficient fitted here to one number of HEAT-02: the full numerical
    /// model's temperature at node 7 in case 1. The paper prints 3.0 W/(m·K), which
    /// reproduces neither its numerical nor its ideal-gas temperatures when read as heat
    /// lost per metre and kelvin (docs/NON_ISOTHERMAL_ROUTE.md). Unresolved: the original
    /// equation could not be read.
    /// </summary>
    private const double Heat02FittedCoefficient = 10.2;

    /// <summary>
    /// HEAT-02, Tables 1–3: 1383.6 mm, 1.0 µm, horizontal, flow at 273.15 K and
    /// 101.325 kPa. "Paper" is its full numerical solution (Eqs. 2–3). With one coefficient
    /// fitted to one point, the rest checks the shape of the profile and its response to
    /// flow, length and soil temperature. Field data are printed only: the authors fitted
    /// roughness and heat transfer to them, so they do not validate this engine.
    /// </summary>
    [Theory]
    [InlineData("1, nodes 1-7", 3515, 7.411, 21.0, 5.0, "38 61 91 124 154 177",
        "7.045 6.818 6.513 6.163 5.830 5.562", "16.7 14.4 11.8 9.3 7.3 5.9",
        "7.023 6.775 6.510 6.177 5.897 5.637", "15.9 14.0 11.5 9.5 7.0 6.3")]
    [InlineData("1, nodes 9-13", 3189, 7.174, 20.9, 5.5, "24 61 101 112",
        "6.977 6.666 6.319 6.220", "18.1 14.4 11.2 10.4",
        "6.991 6.647 6.349 6.198", "16.9 14.5 11.3 10.9")]
    [InlineData("2, nodes 1-7", 3733, 7.660, 23.8, 5.0, "38 61 91 124 154 177",
        "7.258 7.008 6.671 6.285 5.916 5.618", "19.1 16.6 13.6 10.8 8.4 6.8",
        "7.227 6.947 6.646 6.270 5.949 5.658", "18.7 15.7 11.9 9.3 6.5 5.6")]
    [InlineData("2, nodes 9-13", 3415, 7.226, 20.9, 5.6, "24 61 101 112",
        "7.003 6.649 6.250 6.137", "18.1 14.5 11.2 10.3",
        "7.017 6.627 6.279 6.108", "16.7 14.0 10.7 10.2")]
    public void Heat02_PublishedProfile(string name, double thousandM3PerHour, double inletMPa, double inletC, double soilC,
        string km, string modelMPa, string modelC, string fieldMPa, string fieldC)
    {
        double[] x = Parse(km), p = Parse(modelMPa), t = Parse(modelC), pf = Parse(fieldMPa), tf = Parse(fieldC);
        var normal = new StandardFlowConditions
        {
            Temperature = Temperature.FromKelvins(273.15),
            Pressure = Pressure.FromKilopascals(101.325),
            CompressibilityFactor = Z.Calculate(Pressure.FromKilopascals(101.325), Temperature.FromKelvins(273.15))
        };
        MassFlow flow = FlowRateConverter.ConvertStandardVolumeToMass(
            new StandardVolumetricFlow(VolumeFlow.FromCubicMetersPerHour(thousandM3PerHour * 1000.0), normal), M);
        var problem = new StationPlanningProblem
        {
            Route = new[] { 0.0 }.Concat(x).Select(v => new ProfilePoint(Length.FromKilometers(v), Length.Zero)).ToArray(),
            InternalDiameter = Length.FromMillimeters(1383.6),
            AbsoluteRoughness = Length.FromMicrometers(1.0),
            MassFlow = flow,
            Criteria = StationPlanningCriteria.Create(Pressure.FromMegapascals(inletMPa), Pressure.FromMegapascals(5.0))
        };
        var solver = new NonIsothermalRouteSolver(Model(), Thermal, new PipeHeatExchange(Temperature.FromDegreesCelsius(soilC), Heat02FittedCoefficient));

        NonIsothermalRouteSolution s = solver.SolveFromSupply(problem, Temperature.FromDegreesCelsius(inletC), NoStations);

        _output.WriteLine($"HEAT-02 case {name}: {flow.KilogramsPerSecond:F1} kg/s");
        for (int i = 0; i < x.Length; i++)
        {
            RouteState q = s.Profile.Single(v => Math.Abs(v.Chainage.Kilometers - x[i]) < 1e-6);
            _output.WriteLine($"  +{x[i],3} km: {q.Pressure.Megapascals:F3} MPa {q.Temperature.DegreesCelsius:F1} C | " +
                              $"paper {p[i]:F3} {t[i]:F1} | field {pf[i]:F3} {tf[i]:F1}");
        }

        for (int i = 0; i < x.Length; i++)
        {
            RouteState q = s.Profile.Single(v => Math.Abs(v.Chainage.Kilometers - x[i]) < 1e-6);
            Assert.Equal(p[i], q.Pressure.Megapascals, 0.06);
            Assert.Equal(t[i], q.Temperature.DegreesCelsius, 0.4);
        }
    }

    // ------------------------------------------------------------ stations and fuel

    [Fact]
    public void TurbineStations_WithdrawFuel_AndMassCloses()
    {
        NonIsothermalRouteSolution s = Solver(3.0).SolveFromSupply(
            Problem(400.0, km: 300.0), Temperature.FromKelvins(300.0), TwoStations(Turbine()));

        Assert.Equal(2, s.Stations.Count);
        RouteStationResult a = s.Stations[0], b = s.Stations[1];
        Assert.Equal(400.0, a.ArrivingMassFlow.KilogramsPerSecond, 1e-9);
        Assert.True(a.FuelMassFlow.KilogramsPerSecond > 0.0);
        // Fuel comes off before the compressor, which handles only the rest.
        Assert.Equal(a.ArrivingMassFlow.KilogramsPerSecond - a.FuelMassFlow.KilogramsPerSecond,
            a.CompressedMassFlow.KilogramsPerSecond, 1e-9);
        CompressorStationResult duty = Compressor().Compress(
            a.SuctionPressure, a.SuctionTemperature, a.DischargePressure, a.CompressedMassFlow);
        Assert.Equal(W(duty.ShaftPower), W(a.ShaftPower), 1.0);
        Assert.Equal(W(a.ShaftPower) / (0.36 * 50.0e6), a.FuelMassFlow.KilogramsPerSecond, 1e-9);

        Assert.Equal(a.CompressedMassFlow.KilogramsPerSecond, b.ArrivingMassFlow.KilogramsPerSecond, 1e-9);
        Assert.All(s.Sections[1].Segments, g => Assert.Equal(a.CompressedMassFlow, g.MassFlow));
        Assert.Equal(s.SupplyMassFlow.KilogramsPerSecond,
            s.DeliveredMassFlow.KilogramsPerSecond + a.FuelMassFlow.KilogramsPerSecond + b.FuelMassFlow.KilogramsPerSecond, 1e-9);
        Assert.Equal(a.FuelMassFlow.KilogramsPerSecond + b.FuelMassFlow.KilogramsPerSecond,
            s.TotalFuelMassFlow.KilogramsPerSecond, 1e-12);
    }

    [Fact]
    public void SolveForDelivery_AddsTheFuelToTheSupply()
    {
        StationPlanningProblem problem = Problem(400.0, km: 300.0);
        NonIsothermalRouteSolution s = Solver(3.0).SolveForDelivery(problem, Temperature.FromKelvins(300.0), TwoStations(Turbine()));

        Assert.Equal(400.0, s.DeliveredMassFlow.KilogramsPerSecond, 1e-6);
        Assert.Equal(400.0 + s.TotalFuelMassFlow.KilogramsPerSecond, s.SupplyMassFlow.KilogramsPerSecond, 1e-6);
        Assert.True(s.SupplyMassFlow.KilogramsPerSecond > 401.0);
    }

    [Fact]
    public void ElectricStations_TakeNoGas()
    {
        NonIsothermalRouteSolution s = Solver(3.0).SolveForDelivery(
            Problem(400.0, km: 300.0), Temperature.FromKelvins(300.0), TwoStations(CompressorDriver.Electric(0.95)));

        Assert.Equal(400.0, s.SupplyMassFlow.KilogramsPerSecond, 1e-9);
        Assert.Equal(0.0, s.TotalFuelMassFlow.KilogramsPerSecond);
        Assert.Equal(W(s.Stations[0].ShaftPower) / 0.95, W(s.Stations[0].DriverInputPower), 1.0);
    }

    [Fact]
    public void Aftercooler_SetsLineTemperature_AndReportsItsDuty()
    {
        Temperature setpoint = Temperature.FromKelvins(303.15);
        NonIsothermalRouteSolution Run(Temperature? cooler) => Solver(3.0).SolveFromSupply(
            Problem(400.0, km: 300.0), Temperature.FromKelvins(300.0), TwoStations(Turbine(), cooler));

        NonIsothermalRouteSolution hot = Run(null), cooled = Run(setpoint);

        RouteStationResult h = hot.Stations[0], c = cooled.Stations[0];
        Assert.Equal(h.DischargeTemperature, h.LineInletTemperature);
        Assert.Equal(0.0, W(h.CoolerDuty));
        Assert.True(c.DischargeTemperature > setpoint);
        Assert.Equal(setpoint, c.LineInletTemperature);
        double dh = Thermal.SpecificEnthalpy(c.DischargePressure, c.DischargeTemperature)
                  - Thermal.SpecificEnthalpy(c.DischargePressure, setpoint);
        Assert.Equal(c.CompressedMassFlow.KilogramsPerSecond * dh, W(c.CoolerDuty), 1.0);
        // Hotter gas is less dense: more friction, lower suction, more power at the next station.
        Assert.True(hot.Stations[1].ShaftPower > cooled.Stations[1].ShaftPower);
    }

    [Fact]
    public void Aftercooler_DoesNotHeatColderGas()
    {
        Temperature setpoint = Temperature.FromKelvins(370.0);
        NonIsothermalRouteSolution s = Solver(3.0).SolveFromSupply(
            Problem(400.0, km: 300.0), Temperature.FromKelvins(300.0), TwoStations(Turbine(), setpoint));

        Assert.Equal(s.Stations[0].DischargeTemperature, s.Stations[0].LineInletTemperature);
        Assert.Equal(0.0, W(s.Stations[0].CoolerDuty));
    }

    [Fact]
    public void MissedCriteria_AreReported()
    {
        StationPlanningProblem problem = Problem(400.0, km: 300.0);
        problem = problem with
        {
            Criteria = StationPlanningCriteria.Create(Pressure.FromMegapascals(7.5), Pressure.FromMegapascals(7.4),
                stationDischargePressure: Pressure.FromMegapascals(7.45),
                maximumAllowableOperatingPressure: Pressure.FromMegapascals(7.2),
                maximumGasVelocity: Speed.FromMetersPerSecond(1.0))
        };
        NonIsothermalRouteSolution s = Solver(3.0).SolveFromSupply(problem, Temperature.FromKelvins(300.0), TwoStations(Turbine()));

        Assert.Contains(s.Warnings, w => w.Contains("below the minimum suction"));
        Assert.Contains(s.Warnings, w => w.Contains("above the station discharge limit"));
        Assert.Contains(s.Warnings, w => w.Contains("below the target"));
        Assert.Contains(s.Warnings, w => w.Contains("exceeds the MAOP"));
        Assert.Contains(s.Warnings, w => w.Contains("exceeds the limit"));
    }

    // ------------------------------------------------------------ invalid input

    [Fact]
    public void InvalidInputs_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Heat(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Heat(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PipeHeatExchange(Temperature.FromKelvins(0.0), 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConstantThermalModel(0.0, 0.0));

        NonIsothermalRouteSolver solver = Solver(3.0);
        StationPlanningProblem problem = Problem(400.0, km: 300.0);
        Temperature t = Temperature.FromKelvins(300.0);
        StationEquipment unit = Unit(Turbine());
        RouteStation At(double km, double mpa) => new("CS", Length.FromKilometers(km), Pressure.FromMegapascals(mpa), unit);

        Assert.Throws<ArgumentOutOfRangeException>(() => solver.SolveFromSupply(problem, Temperature.FromKelvins(-1.0), NoStations));
        Assert.Throws<ArgumentException>(() => solver.SolveFromSupply(problem, t, new[] { At(100, 7.5), At(50, 7.5) }));
        Assert.Throws<ArgumentException>(() => solver.SolveFromSupply(problem, t, new[] { At(300, 7.5) }));
        Assert.Throws<ArgumentException>(() => solver.SolveFromSupply(problem, t, new[] { At(100, 3.0) }));
        Assert.Throws<FlowCapacityExceededException>(() => solver.SolveFromSupply(Problem(4000.0), t, NoStations));
    }

    // ------------------------------------------------------------ Ruby sensitivity

    /// <summary>
    /// Ruby at its published mileposts (docs/BASELINE.md), 0.010 mm, 1440 psig at each
    /// discharge. Not a validation: soil 15 °C, supply 15 °C, driver efficiency 0.36 and the
    /// linear coefficient are assumed. 1e7 W/(m·K) holds the gas at soil temperature, so that row
    /// differs from the isothermal baseline only by the fuel. Expected values are regression values. The design flow is delivered at Malin.
    /// </summary>
    [Theory]
    [InlineData(1e7, null, 43.2, 2.508, 6.829)]
    [InlineData(10.0, null, 44.0, 2.551, 6.775)]
    [InlineData(3.0, null, 46.0, 2.670, 6.510)]
    [InlineData(3.0, 30.0, 44.5, 2.582, 6.715)]
    public void Ruby_PublishedSites_Sensitivity(
        double linearCoefficient, double? coolerC, double shaftMw, double fuelKgPerS, double deliveryMPa)
    {
        RealisticCasesTests.ExampleCase c = RealisticCasesTests.Cases.Single(x => x.Id == "R3");
        (_, StationPlanningProblem problem) = RealisticCasesTests.Setup(c, c.FlowMMm3PerDay, c.DeliveryMPa, 0.010);
        GasMixture gas = RealisticCasesTests.Mixture(c);
        MolarMass m = gas.CalculateMolarMass();
        var z = new Aga8DetailModel(gas);
        var compressor = new CompressorStation("assumed", new CompressorStage(
            m, z, 1.28, CompressionEfficiencyBasis.Isentropic, 0.80, 0.98), 1);
        double lhv = FuelProperties.Calculate(gas).LhvJPerKg;
        var equipment = new StationEquipment(compressor, CompressorDriver.GasTurbine(0.36, lhv),
            coolerC is double v ? Temperature.FromDegreesCelsius(v) : null);
        RouteStation[] stations = new[] { ("Wildcat Hills", 172.5), ("Wieland Flat", 330.3), ("Desert Valley", 476.4) }
            .Select(s => new RouteStation(s.Item1, Length.FromKilometers(s.Item2 * 1.609344), problem.Criteria.InletPressure, equipment))
            .ToArray();
        var solver = new NonIsothermalRouteSolver(
            new IsothermalSegmentModel(m, z, new LeeGonzalezEakinViscosityModel(), new ColebrookWhiteModel()),
            new Aga8ThermalModel(gas), new PipeHeatExchange(Temperature.FromDegreesCelsius(15.0), linearCoefficient));

        NonIsothermalRouteSolution s = solver.SolveForDelivery(problem, Temperature.FromDegreesCelsius(15.0), stations);

        _output.WriteLine($"RUBY K {linearCoefficient} cooler {coolerC}: supply {s.SupplyMassFlow.KilogramsPerSecond:F2}, fuel {s.TotalFuelMassFlow.KilogramsPerSecond:F3} kg/s, " +
            $"shaft {s.TotalShaftPower.Megawatts:F1} MW, Malin {s.DeliveryPressure.Megapascals:F3} MPa {s.DeliveryTemperature.DegreesCelsius:F1} C");
        foreach (RouteStationResult r in s.Stations)
            _output.WriteLine($"  {r.Name}: {r.SuctionPressure.Megapascals:F3} MPa {r.SuctionTemperature.DegreesCelsius:F1} C -> {r.DischargeTemperature.DegreesCelsius:F1} C, {r.ShaftPower.Megawatts:F1} MW, fuel {r.FuelMassFlow.KilogramsPerSecond:F3} kg/s");
        foreach (string w in s.Warnings) _output.WriteLine("  ! " + w);

        // Limit recorded in docs/NON_ISOTHERMAL_ROUTE.md: the constant-k compressor model
        // puts more power into the gas than the AGA8 enthalpy rise accounts for.
        foreach (RouteStationResult r in s.Stations)
        {
            double fraction = W(r.EnergyResidual) / (W(r.ShaftPower) * 0.98);
            _output.WriteLine($"  {r.Name}: energy residual {fraction:P1} of the gas power");
            Assert.InRange(fraction, 0.09, 0.13);
        }

        Assert.Equal(problem.MassFlow.KilogramsPerSecond, s.DeliveredMassFlow.KilogramsPerSecond, 1e-6);
        Assert.Equal(shaftMw, W(s.TotalShaftPower) / 1e6, 0.1);
        Assert.Equal(fuelKgPerS, s.TotalFuelMassFlow.KilogramsPerSecond, 0.01);
        Assert.Equal(deliveryMPa, s.DeliveryPressure.Megapascals, 0.01);
    }

    // ------------------------------------------------------------ setup

    private static readonly RouteStation[] NoStations = Array.Empty<RouteStation>();
    private static readonly GasMixture Gas = Heat02Gas();
    private static readonly MolarMass M = Gas.CalculateMolarMass();
    private static readonly Aga8DetailModel Z = new(Gas);
    private static readonly Aga8ThermalModel Thermal = new(Gas);

    private static GasMixture Heat02Gas()
    {
        var gas = new GasMixture();
        foreach ((GasComponent c, double percent) in new[]
        {
            (StandardGasComponents.Methane, 98.29), (StandardGasComponents.Ethane, 0.64), (StandardGasComponents.Propane, 0.23),
            (StandardGasComponents.Nitrogen, 0.81), (StandardGasComponents.CarbonDioxide, 0.03)
        })
        {
            c.MoleFraction = percent / 100.0;
            gas.Components.Add(c);
        }

        return gas;
    }

    private static IsothermalSegmentModel Model() => new(M, Z, new LeeGonzalezEakinViscosityModel(), new ColebrookWhiteModel());

    private static PipeHeatExchange Heat(double k) => new(Temperature.FromKelvins(SoilK), k);

    private static NonIsothermalRouteSolver Solver(double k) => new(Model(), Thermal, Heat(k));

    private static StationPlanningProblem Problem(double flow, double climb = 0.0, double km = 120.0, double stepKm = 1.0) => new()
    {
        Route = new[]
        {
            new ProfilePoint(Length.Zero, Length.Zero),
            new ProfilePoint(Length.FromKilometers(km), Length.FromMeters(climb))
        },
        InternalDiameter = Length.FromMillimeters(990.0),
        AbsoluteRoughness = Length.FromMillimeters(0.010),
        MassFlow = MassFlow.FromKilogramsPerSecond(flow),
        Criteria = StationPlanningCriteria.Create(
            Pressure.FromMegapascals(7.5), Pressure.FromMegapascals(4.0), maximumStepLength: Length.FromKilometers(stepKm))
    };

    private static CompressorStation Compressor() => new("test", new CompressorStage(
        M, Z, 1.3, CompressionEfficiencyBasis.Isentropic, 0.80, 0.98), 1);

    private static CompressorDriver Turbine() => CompressorDriver.GasTurbine(0.36, 50.0e6);

    private static StationEquipment Unit(CompressorDriver driver, Temperature? cooler = null) => new(Compressor(), driver, cooler);

    /// <summary>One equipment definition serves both nodes (decision D-02).</summary>
    private static RouteStation[] TwoStations(CompressorDriver driver, Temperature? cooler = null)
    {
        StationEquipment unit = Unit(driver, cooler);
        return new[]
        {
            new RouteStation("CS-1", Length.FromKilometers(100.0), Pressure.FromMegapascals(7.5), unit),
            new RouteStation("CS-2", Length.FromKilometers(200.0), Pressure.FromMegapascals(7.5), unit)
        };
    }

    private static double W(Power power) => (double)power.Watts;

    private static double[] Parse(string values) =>
        values.Split(' ').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
}
