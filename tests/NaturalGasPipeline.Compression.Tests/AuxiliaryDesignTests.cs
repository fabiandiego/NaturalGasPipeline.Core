using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression.Tests;

public class AuxiliaryDesignTests
{
    private static readonly DesignRequest Request = new(75, 7e6, 288.15, 8.75e6);
    private static readonly CompressorOption Compressor = new(1, null, Array.Empty<StageDesign>(),
        ShaftW: 2.45e6, OutletK: 330);

    [Fact]
    public void GasValveChokesAtTheSpecifiedLimit()
    {
        var a = AuxiliaryDesign.ValveCapacity(1, 10, 1e6, 5e5, 1.4, .5);
        var b = AuxiliaryDesign.ValveCapacity(1, 10, 1e6, 9e5, 1.4, .5);
        Assert.True(a.Choked);
        Assert.Equal(a, b);
        Assert.Equal(3600 * 1.5 * Math.Sqrt(.01 / 5), a.Kv, 8);
        Assert.Throws<ArgumentException>(() => AuxiliaryDesign.ValveCapacity(1, 10, 1e6, 0, 1.4, .5));
    }

    [Fact]
    public void FilmAndWallResistanceAreOnOutsideArea()
    {
        double resistance = .01 + .02 * Math.Log(2) / 40 + 2 * .005;
        Assert.Equal(1 / resistance, AuxiliaryDesign.TubeU(.01, .02, 20, 200, 100), 9);
        Assert.True(AuxiliaryDesign.TubeU(.01, .02, 20, 200, 100, .001) < 1 / resistance);
        Assert.Throws<ArgumentException>(() => AuxiliaryDesign.TubeU(.02, .02, 20, 200, 100));
    }

    [Fact]
    public void SuctionGeometryAndCoolerCloseMassAndEnergy()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        var a = new AuxiliaryInputs { FilterFaceMS = .3, CartridgeAreaM2 = 1, SeparatorKMS = .08,
            LiquidDensityKgM3 = 800, ValveDropPa = 5000, ValveXT = .6 };
        var fuel = FuelStudy.Compare(gas, new FuelStudySettings(Compressor.ShaftW, 7e6, 288.15, 4e6, 320) { AreaM2 = .2 });
        var sheets = AuxiliaryDesign.Size(gas, Request with { Auxiliaries = a }, Compressor, fuel);
        Assert.All(sheets, sheet => Assert.True(sheet.Values.Count > 0, sheet.Name + " " + sheet.Note));
        double V(string key) => sheets.SelectMany(s => s.Values).Single(v => v.Label == key).Value;
        var model = new Aga8DetailModel(gas);
        var inlet = model.Properties(Request.InletK, Request.InletPa / 1000);
        double q = Request.MassKgS / (inlet.MolarMassGramsPerMole * inlet.DensityMolPerLitre);
        Assert.Equal(q, V("Gas section") * V("Maximum superficial velocity"), 8);
        Assert.Equal(q, Math.PI / 4 * Math.Pow(V("Suction minimum ID"), 2) * a.PipeVelocityMS, 8);
        Assert.Equal(Math.Ceiling(q / .3), V("Cartridges"));
        Assert.Equal(V("Required cooling"), V("Air mass flow") * V("Air Cp") * a.AirRiseK, 5);
        Assert.Equal(V("Fan electrical input") * a.FanEfficiency * a.MotorEfficiency, V("Inlet air flow") * a.FanDropPa, 6);
        Assert.True(V("Full recovery area") > V("Installed area"));
        Assert.True(V("Full recovery stack") >= V("Minimum stack"));
    }

    [Fact]
    public void MissingInputsAndTemperatureCrossLeavePipingAvailable()
    {
        var sheets = AuxiliaryDesign.Size(NaturalGasMixtures.TypicalNaturalGas,
            Request with { CoolerTargetK = Request.AmbientK }, Compressor, null);
        Assert.NotEmpty(sheets.Single(s => s.Name == "Process piping").Values);
        Assert.All(sheets.Where(s => s.Name != "Process piping"), s =>
        {
            Assert.Empty(s.Values);
            Assert.StartsWith("Unavailable", s.Note);
        });
    }
}
