using NaturalGasPipeline.Thermodynamics;
using static System.Math;

namespace NaturalGasPipeline.Compression.Tests;

public class EquipmentDesignTests
{
    private static DesignRequest Duty => new(75, 7e6, 288.15, 8.75e6);
    private static GasMixture Gas => NaturalGasMixtures.TypicalNaturalGas;

    private static CompressorOption Select(DesignReport design)
    {
        Assert.True(design.Selected != null, string.Join(" / ",design.Candidates.Select(x => x.Rejection)));
        return design.Selected!;
    }

    [Fact]
    public void DesignWithoutCatalogueClosesMassEnergyEulerAndTorque()
    {
        var r = Duty;
        var gas = Gas;
        var eos = new Aga8DetailModel(gas);
        var report = EquipmentDesign.Calculate(gas,r);
        var c = Select(report);
        Assert.Equal(1, c.StageCount);
        Assert.Equal(6, report.Candidates.Count);
        Assert.True(report.Sheets.Count >= 10);
        Assert.All(report.Sheets.SelectMany(x => x.Values), x => Assert.True(double.IsFinite(x.Value)));
        Assert.Contains(report.Sheets,x => x.Name == "Vertical separator" && x.Values.Count == 0);
        foreach (var alternative in report.Candidates.Where(x => x.Rejection == null))
        {
            double hz = alternative.Rpm/60;
            Assert.Equal(alternative.ShaftW, alternative.TorqueNm*2*PI*hz, 6);
            Assert.Equal(alternative.RatingW,alternative.ShaftW*1.1,6);
            Assert.Equal(r.AllowableShearPa,16*alternative.TorqueNm*1.1/(PI*Pow(alternative.ShaftDiameterM,3)),4);
            var first = alternative.Stages[0];
            Assert.Equal(r.FlowCoefficient,first.Phi,8);
            Assert.Equal(r.OutletPa,alternative.Stages.Last().OutletPa);
            foreach (var w in alternative.Stages)
            {
                Assert.Equal(r.WorkCoefficient,w.Psi,8);
                Assert.Equal(w.WorkJPerKg,w.TipMS*w.Cu2MS,7);
                Assert.Equal(w.TipMS,PI*hz*w.DiameterM,8);
                Assert.Equal(r.MassKgS,w.ExitDensityKgM3*PI*w.DiameterM*w.WidthM*w.Cm2MS*w.ExitOpenFraction,8);
                Assert.InRange(Abs(w.SchultzHeadJPerKg/w.HeadJPerKg - 1),0,.001);
                Assert.True(w.OutletEntropyJPerKgK > w.InletEntropyJPerKgK);
                Assert.True(w.DiffuserRecoveryPa > 0 && w.Mach <= r.MaxMach);
            }
            var h1 = eos.Properties(r.InletK,r.InletPa/1000).Enthalpy;
            var h2 = eos.Properties(alternative.OutletK,r.OutletPa/1000).Enthalpy;
            Assert.Equal((h2-h1)*1000*r.MassKgS/eos.MolarMassGramsPerMole,alternative.ShaftW*r.MechanicalEfficiency,4);
        }
    }

    [Fact]
    public void ReversibleGasPreservesEntropyAndIdealLowPressureLimit()
    {
        var gas = Gas;
        var r = Duty with { InletPa = 10000, OutletPa = 12500, MassKgS = .1, PolytropicEfficiency = 1, FixedStages = 1 };
        var w = Select(EquipmentDesign.Calculate(gas,r)).Stages.Single();
        Assert.InRange(Abs(w.OutletEntropyJPerKgK - w.InletEntropyJPerKgK),0,1e-5);
        var cp = new Aga8DetailModel(gas).Properties(r.InletK,10).Cp;
        double idealK = r.InletK * Pow(1.25,8.31451/cp);
        Assert.InRange(Abs(w.OutletK - idealK),0,.5);
    }

    [Theory]
    [InlineData(StageDistribution.EqualWork)]
    [InlineData(StageDistribution.CommonDiameter)]
    [InlineData(StageDistribution.EqualRatio)]
    public void TwoWheelsShareOneShaft(StageDistribution mode)
    {
        var r = Duty with { FixedStages = 2, Distribution = mode };
        var c = Select(EquipmentDesign.Calculate(Gas,r));
        var a = c.Stages[0];
        var b = c.Stages[1];
        Assert.Equal(a.OutletPa,b.InletPa);
        Assert.Equal(a.OutletK,b.InletK);
        if (mode == StageDistribution.EqualWork) Assert.InRange(Abs(a.WorkJPerKg-b.WorkJPerKg),0,.01);
        if (mode == StageDistribution.CommonDiameter) Assert.Equal(a.DiameterM,b.DiameterM);
        if (mode == StageDistribution.EqualRatio) Assert.Equal(a.OutletPa/a.InletPa,b.OutletPa/b.InletPa,9);
    }

    [Fact]
    public void CoolerClosesAndCalibratedLossesReplaceEfficiency()
    {
        var r = Duty with { IntercoolK = 290, FixedStages = 2,
            Geometry = new StageGeometry(Losses:new StageLosses(.1,.2,.1,.1)) };
        var c = Select(EquipmentDesign.Calculate(Gas,r));
        Assert.True(c.CoolingW > 0);
        Assert.Equal(290,c.Stages[1].InletK);
        var w = c.Stages[0];
        var eos = new Aga8DetailModel(Gas);
        double h = eos.Properties(w.OutletK,w.OutletPa/1000).Enthalpy - eos.Properties(290,w.OutletPa/1000).Enthalpy;
        Assert.Equal(r.MassKgS*h*1000/eos.MolarMassGramsPerMole,c.CoolingW,4);
        Assert.NotEqual(r.PolytropicEfficiency,w.Efficiency);
    }

    [Fact]
    public void RejectsSingularDataAndExplainsImpossibleBounds()
    {
        foreach (var r in new[] { Duty with { MassKgS = 0 }, Duty with { InletPa = Duty.OutletPa },
            Duty with { MaxTipMS = double.NaN }, Duty with { MaxStages = 0 }, Duty with { MechanicalEfficiency = 1.1 } })
            Assert.ThrowsAny<ArgumentException>(() => EquipmentDesign.Calculate(Gas,r));
        foreach (var r in new[] { Duty with { MaxTipMS = 1 }, Duty with { MaxMach = .001 },
            Duty with { MaxOutletK = 280 }, Duty with { OutletPa = Duty.InletPa+1 } })
        {
            var result = EquipmentDesign.Calculate(Gas,r);
            Assert.Null(result.Selected);
            Assert.Empty(result.Sheets);
            Assert.All(result.Candidates,x => Assert.NotNull(x.Rejection));
        }
    }
}
