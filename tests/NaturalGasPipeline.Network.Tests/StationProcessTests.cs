using NaturalGasPipeline.Compression;
using NaturalGasPipeline.Core.Flow;
using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using Xunit;

namespace NaturalGasPipeline.Network.Tests;

public class StationProcessTests
{
    private static readonly Pressure Inlet = Pressure.FromMegapascals(6);
    private static readonly Temperature TemperatureIn = Temperature.FromKelvins(300);
    private static readonly MassFlow Flow = MassFlow.FromKilogramsPerSecond(20);

    private static CompressorElement Package()
    {
        var stage = new CompressorStage(StandardGasComponents.Methane.MolarMass, new ConstantCompressibilityModel(1),
            1.3, CompressionEfficiencyBasis.Polytropic, .82, .98);
        return new CompressorElement("GPA1", new CompressorStation("GPA1", stage, 1), 1.25);
    }

    [Fact]
    public void ProcessTrain_ReconstructsEachPortAndPreservesDryGasFlow()
    {
        var system = new SeriesSystem(new SystemElement[]
        {
            new PressureLossElement("Filter", Pressure.FromKilopascals(40), LossKind.Separator),
            new PressureLossElement("Isolation", Pressure.Zero, LossKind.Isolation),
            Package(),
            new PressureLossElement("Check", Pressure.FromKilopascals(10), LossKind.Check),
            new CoolerElement("Cooler", Temperature.FromKelvins(305), Pressure.FromKilopascals(30)),
            new PressureLossElement("Control", Pressure.FromKilopascals(50), LossKind.Control)
        });
        var forward = system.SolveForward(Inlet, TemperatureIn, Flow);
        var backward = system.SolveBackward(Pressure.FromPascals(7360000), TemperatureIn, Flow);
        double[] expectedPa = { 6000000, 5960000, 5960000, 7450000, 7440000, 7410000, 7360000 };
        foreach (var solution in new[] { forward, backward })
        {
            Assert.Equal(Flow, solution.MassFlow);
            Assert.Equal(expectedPa.Length, solution.Nodes.Count);
            for (int i = 0; i < expectedPa.Length; i++)
            {
                Assert.Equal(expectedPa[i], solution.Nodes[i].Pressure.Pascals, 5);
                if (i > 0 && system.Elements[i - 1] is PressureLossElement loss)
                {
                    Assert.Same(loss, solution.ElementResults[i - 1]);
                    Assert.Equal(solution.Nodes[i - 1].Temperature, solution.Nodes[i].Temperature);
                }
            }
        }
        Assert.Equal(305, forward.Nodes[^1].Temperature.Kelvins);
        Assert.Equal((double)forward.CompressorShaftPower.Watts, (double)backward.CompressorShaftPower.Watts, 5);
    }

    [Fact]
    public void RejectsClosedUnknownOrInvalidLosses()
    {
        var loss = new PressureLossElement("V", Pressure.Zero, LossKind.Check);
        Assert.Throws<ArgumentException>(() => new SeriesSystem(new[] { loss.WithOpenState(false) }));
        Assert.Throws<ArgumentException>(() => new SeriesSystem(new[] { loss with { Kind = (LossKind)99 } }));
        Assert.Throws<ArgumentException>(() => new SeriesSystem(new[] { loss with { PressureDrop = Pressure.FromPascals(-1) } }));
        var system = new SeriesSystem(new[] { loss with { PressureDrop = Inlet } });
        Assert.Throws<FlowCapacityExceededException>(() => system.SolveForward(Inlet, TemperatureIn, Flow));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.SolveBackward(Inlet, TemperatureIn, MassFlow.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.SolveForward(Inlet, TemperatureIn, MassFlow.FromKilogramsPerSecond(-1)));
    }

    [Fact]
    public void ShaftLimit_IsInclusiveAndAppliesInBothPressureModes()
    {
        var unit = Package();
        var reference = new SeriesSystem(new[] { unit }).SolveForward(Inlet, TemperatureIn, Flow);
        var limited = new SeriesSystem(new[] { unit.WithMaximumShaftPower(reference.CompressorShaftPower) });
        Assert.Equal(reference.OutletPressure, limited.SolveForward(Inlet, TemperatureIn, Flow).OutletPressure);
        var excessive = MassFlow.FromKilogramsPerSecond(21);
        Assert.Throws<FlowCapacityExceededException>(() => limited.SolveForward(Inlet, TemperatureIn, excessive));
        Assert.Throws<FlowCapacityExceededException>(() => limited.SolveBackward(reference.OutletPressure, TemperatureIn, excessive));
        Assert.Throws<ArgumentException>(() => new SeriesSystem(new[] { unit.WithMaximumShaftPower(Power.Zero) }));
    }
}
