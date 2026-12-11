using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;

namespace NaturalGasPipeline.Compression.Tests;

public class CompressorCatalogTests
{
    private static readonly Pressure Suction = Pressure.FromMegapascals(5.0);
    private static readonly Pressure Discharge = Pressure.FromMegapascals(7.5);
    private static readonly Temperature SuctionTemperature = Temperature.FromKelvins(300.0);
    private static readonly MassFlow Flow = MassFlow.FromKilogramsPerSecond(20.0);

    [Fact]
    public void Select_ShouldUseLowestShaftPowerAmongEligibleMachines()
    {
        CompressorMachine lessEfficient = Machine("A", 0.70);
        CompressorMachine ratedForDuty = Machine("B", 0.82);
        CompressorMachine insufficientFlow = Machine("C", 0.95, maximumFlow: 19.0);
        CompressorMachine insufficientRatio = Machine("D", 0.95, maximumRatio: 1.49);
        CompressorMachine insufficientPower = Machine("E", 0.95, ratedWatts: 100.0);
        var catalog = new CompressorCatalog(new[]
        {
            lessEfficient, ratedForDuty, insufficientFlow, insufficientRatio, insufficientPower
        });

        CompressorSelection? selection = catalog.Select(Suction, SuctionTemperature, Discharge, Flow);

        Assert.NotNull(selection);
        Assert.Same(ratedForDuty, selection.Machine);
        Assert.Equal(0.82, selection.Machine.Station.Stage.Efficiency);
        Assert.Equal(0.96, selection.Machine.Station.Stage.MechanicalEfficiency);
        Assert.Equal(Flow, selection.Performance.Stages[0].MassFlow);

        // Ideal gas: shaft power equals ṁ·cp·ΔT divided by the mechanical efficiency.
        double cp = 1.3 / 0.3 * 8.31446261815324 / 0.018;
        double temperatureRise = 300.0 * (Math.Pow(1.5, 0.3 / 1.3) - 1.0) / 0.82;
        double expectedWatts = 20.0 * cp * temperatureRise / 0.96;
        Assert.Equal(expectedWatts, (double)selection.Performance.ShaftPower.Watts, 1e-6);
    }

    [Fact]
    public void Select_ShouldIncludeRangeBoundariesAndReturnNullOutsideThem()
    {
        CompressorMachine machine = Machine("A", 0.82, minimumFlow: 20.0, maximumFlow: 20.0, maximumRatio: 1.5);
        var catalog = new CompressorCatalog(new[] { machine });

        Assert.NotNull(catalog.Select(Suction, SuctionTemperature, Discharge, Flow));
        Assert.Null(catalog.Select(Suction, SuctionTemperature, Discharge, MassFlow.Zero));
        Assert.Null(catalog.Select(Suction, SuctionTemperature, Pressure.FromMegapascals(7.6), Flow));
    }

    [Fact]
    public void Select_ShouldReturnZeroPowerAtRatioOneAndKeepFirstOnATie()
    {
        CompressorMachine first = Machine("A", 0.70);
        var catalog = new CompressorCatalog(new[] { first, Machine("B", 0.82) });

        CompressorSelection? selection = catalog.Select(Suction, SuctionTemperature, Suction, Flow);

        Assert.NotNull(selection);
        Assert.Same(first, selection.Machine);
        Assert.Equal(Power.Zero, selection.Performance.ShaftPower);
    }

    [Fact]
    public void Catalog_ShouldRejectDuplicateMachineNamesAndInvalidEnvelopes()
    {
        Assert.Throws<ArgumentException>(() => new CompressorCatalog(new[] { Machine("A", 0.70), Machine("a", 0.82) }));
        Assert.Throws<ArgumentOutOfRangeException>("maximumMassFlow", () => Machine("A", 0.70, minimumFlow: 20.0, maximumFlow: 19.0));
        Assert.Throws<ArgumentOutOfRangeException>("maximumPressureRatio", () => Machine("A", 0.70, maximumRatio: 0.99));
        Assert.Throws<ArgumentOutOfRangeException>("maximumShaftPower", () => Machine("A", 0.70, ratedWatts: 0.0));
    }

    [Fact]
    public void Select_ShouldRejectInvalidPressuresForAnEmptyCatalog()
    {
        var catalog = new CompressorCatalog(Array.Empty<CompressorMachine>());

        Assert.Throws<ArgumentOutOfRangeException>("suctionPressure", () => catalog.Select(Pressure.Zero, SuctionTemperature, Discharge, Flow));
        Assert.Throws<ArgumentOutOfRangeException>("dischargePressure", () => catalog.Select(Discharge, SuctionTemperature, Suction, Flow));
        Assert.Null(catalog.Select(Suction, SuctionTemperature, Discharge, Flow));
    }

    private static CompressorMachine Machine(
        string name, double efficiency, double minimumFlow = 10.0, double maximumFlow = 30.0,
        double maximumRatio = 2.0, double ratedWatts = 10.0e6)
    {
        var stage = new CompressorStage(MolarMass.FromKilogramsPerMole(0.018), new ConstantCompressibilityModel(1.0),
            1.3, CompressionEfficiencyBasis.Isentropic, efficiency, 0.96);
        var station = new CompressorStation(name, stage, 1);

        return new CompressorMachine(station, "Synthetic test fixture", MassFlow.FromKilogramsPerSecond(minimumFlow),
            MassFlow.FromKilogramsPerSecond(maximumFlow), 1.0, maximumRatio, Power.FromWatts(ratedWatts));
    }
}
