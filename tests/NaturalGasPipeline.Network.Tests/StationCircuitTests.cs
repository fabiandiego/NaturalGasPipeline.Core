using NaturalGasPipeline.Thermodynamics;
using Xunit;

namespace NaturalGasPipeline.Network.Tests;

public class StationCircuitTests
{
    private static readonly StationConnection[] Links =
    {
        new("supply.fuel-out", "expander.in"), new("expander.out", "recuperator.in"),
        new("recuperator.out", "turbine.fuel"), new("turbine.exhaust", "recuperator.exhaust"),
        new("turbine.shaft", "compressor.shaft")
    };

    [Theory]
    [InlineData(0, 0)]
    [InlineData(9e6, 0)]
    [InlineData(9e6, 0.2)]
    [InlineData(9e6, 5)]
    public void FuelPortsAndHeatClose(double shaftW, double area)
    {
        var b = StationEnergyCircuit.Solve(new GasMixture { Components = { StandardGasComponents.Methane } },
            75, 6e6, 315, shaftW, new(.36, 50e6, 4e6, 320, 700, 5000),
            new(.8, .96), new(40, area, 200000, 420), Links.Reverse());
        Assert.Equal(shaftW / 18e6, b.FuelKgS, 10);
        Assert.Equal(75 + b.FuelKgS, b.SupplyKgS, 10);
        Assert.Equal(0, b.MassResidualKgS, 10);
        Assert.InRange(Math.Abs(b.HeatResidualW), 0, .001);
        Assert.Equal(4.2e6, b.FuelPorts["expander.out"].PressurePa);
        Assert.Equal(4e6, b.FuelPorts["turbine.fuel"].PressurePa);
        Assert.Equal(320, b.FuelPorts["turbine.fuel"].TemperatureK);
        Assert.All(b.FuelPorts.Values, p => Assert.Equal(b.FuelKgS, p.MassFlowKgS));
        if (area == 0) Assert.Equal(0, b.Recovery.RecoveredHeatW);
        if (area == 5) Assert.Equal(0, b.Recovery.ExternalHeatW);
    }

    [Fact]
    public void RejectsOpenDuplicatedAndReversedLinks()
    {
        foreach (var link in Links)
        {
            Assert.Throws<ArgumentException>(() => StationEnergyCircuit.Validate(Links.Except(new[] { link })));
            Assert.Throws<ArgumentException>(() => StationEnergyCircuit.Validate(Links.Append(link)));
            Assert.Throws<ArgumentException>(() => StationEnergyCircuit.Validate(Links.Select(x =>
                x == link ? new StationConnection(link.To, link.From) : x)));
        }
    }

    [Fact]
    public void ProcessOrderDependsOnPortsAndRejectsIslands()
    {
        ProcessUnit[] units = { new(1, "Boundary", "connection-node"), new(2, "Filter", "gas-cleaning-unit"),
            new(3, "Valve", "valve"), new(4, "Package", "gas-compressor-unit") };
        ProcessPipe[] pipes = { new(1, 1, "to-station", 2, "in"), new(2, 2, "out", 3, "in"),
            new(3, 3, "out", 4, "suction"), new(4, 4, "discharge", 1, "from-station") };
        Assert.Equal(pipes, StationProcessGraph.Trace(units, pipes.Reverse()).First);
        Assert.Throws<ArgumentException>(() => StationProcessGraph.Trace(units, pipes.Take(3)));
        Assert.Throws<ArgumentException>(() => StationProcessGraph.Trace(units, pipes.Append(new(5, 1, "main-out", 1, "main-in"))));
    }
}
