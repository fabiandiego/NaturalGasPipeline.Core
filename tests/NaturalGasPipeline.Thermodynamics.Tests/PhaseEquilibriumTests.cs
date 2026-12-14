using static NaturalGasPipeline.Thermodynamics.StandardGasComponents;

namespace NaturalGasPipeline.Thermodynamics.Tests;

public class PhaseEquilibriumTests
{
    private static PhaseEquilibrium Sample()
    {
        var gas = new GasMixture { Components = { Methane, Ethane, Propane, IsoButane, NormalButane, Nitrogen, CarbonDioxide } };
        double[] percentages = {92.4835, 3.941, 1.7646, .3244, .6872, .0934, .7059};
        for (int i = 0; i < percentages.Length; i++) gas.Components[i].MoleFraction = percentages[i] / 100;
        return new PhaseEquilibrium(gas);
    }

    [Fact]
    public void NormalBoilingPointsAgreeWithNistWebbook()
    {
        foreach (var (component, boiling) in new[] { (Methane,111.66), (Ethane,184.55), (Propane,231.05), (NormalButane,272.66) })
        {
            var model = new PhaseEquilibrium(new GasMixture { Components = { component } });
            Assert.InRange(model.DewPointK(101325)!.Value, boiling - 1, boiling + 1);
            Assert.Equal(model.BubblePointK(101325)!.Value, model.DewPointK(101325)!.Value, 4);
        }
    }

    [Fact]
    public void R1SplitConservesComponentsAndResolvesDewAndBubble()
    {
        var model = Sample();
        const double p = 4.2e6;
        double dew = model.DewPointK(p)!.Value, bubble = model.BubblePointK(p)!.Value;
        Assert.InRange(dew, 239, 241);
        Assert.InRange(bubble, 191, 193);
        Assert.Equal(0, model.Flash(p, bubble - .1).VaporFraction);
        var dry = model.Flash(p, 257);
        Assert.Equal(1, dry.VaporFraction);
        var split = model.Flash(p, 225);
        double v = split.VaporFraction;
        Assert.True(v > 0 && v < 1 && split.VaporMassFraction < v);
        for (int i = 0; i < dry.VaporComposition.Count; i++)
            Assert.Equal(dry.VaporComposition[i],
                (1 - v) * split.LiquidComposition[i] + v * split.VaporComposition[i], 9);
        Assert.Null(model.BubblePointK(7e6));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Flash(0, 257));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Flash(p, double.NaN));
    }

    [Theory]
    [InlineData(225)]
    [InlineData(285)]
    public void InvertCaloricState(double t)
    {
        var model = Sample();
        const double p = 4.2e6, cp = 2100;
        var (h,s) = model.Caloric(p, t, cp);
        Assert.Equal(t, model.FlashPH(p, h, cp, 210, 320).TemperatureK, 4);
        Assert.Equal(t, model.FlashPS(p, s, cp, 210, 320).TemperatureK, 4);
        Assert.Throws<ArgumentException>(() => model.FlashPH(p, h, cp, 300, 310));
    }

    [Fact]
    public void PureMethaneSupportsLatentHeatPlateau()
    {
        var model = new PhaseEquilibrium(new GasMixture { Components = { Methane } });
        const double p = 101325, cp = 2100;
        double h1 = model.Caloric(p, 110, cp).EnthalpyJPerKg;
        double h2 = model.Caloric(p, 113, cp).EnthalpyJPerKg;
        Assert.InRange(model.FlashPH(p, (h1 + h2) / 2, cp, 108, 120).VaporFraction, .47, .53);
    }
}
