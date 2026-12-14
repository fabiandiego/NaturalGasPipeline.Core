using NaturalGasPipeline.Thermodynamics;
using Xunit;

namespace NaturalGasPipeline.Compression.Tests;

public class FuelStudyTests
{
    private static readonly FuelStudySettings Design = new(2440915, 7e6, 288.15, 4e6, 320);

    [Fact]
    public void DesignClosesAndRanksWithoutMachineData()
    {
        var study = FuelStudy.Compare(NaturalGasMixtures.TypicalNaturalGas, Design);
        Assert.Equal(6, study.Cases.Count);
        foreach (var a in study.Cases)
        {
            Assert.True(a.Error == null, a.Name + a.Error);
            Assert.Equal(4.2e6, a.OutletPa);
            Assert.InRange(Math.Abs(a.HeatResidualW), 0, .0001);
            Assert.InRange(Math.Abs(a.CycleResidualW), 0, .0001);
            Assert.InRange(Math.Abs(a.MassResidualKgS), 0, 1e-8);
            Assert.Equal(a.ExpanderW * .95, a.ElectricW, 6);
            Assert.Equal(a.FuelKgS * study.LhvJPerKg + a.TrimW - a.ElectricW, a.NetInputW, 5);
            Assert.True(a.ExergyLossW >= 0);
            Assert.True(a.StackK >= Design.StackMinimumK);
            Assert.True(a.NetInputW >= study.Cases.Last().NetInputW);
        }
        var c = study.Cases;
        Assert.Equal(0, c[0].ExpanderW);
        Assert.True(c[0].OutletK > c[1].OutletK);
        Assert.True(c[2].RecoveredW > 0 && c[2].TrimW < c[1].TrimW);
        Assert.True(c[3].PreheatW > 0 && c[3].ExpanderW > c[1].ExpanderW);
        Assert.True(c[2].FuelKgS > c[1].FuelKgS);
    }

    [Fact]
    public void F5FixedEfficiencyPreservesFuelAndBalancesHeat()
    {
        var s = Design with { FixedEfficiency = .36, MeasuredLhvJPerKg = 50e6, AreaM2 = .2 };
        var rows = FuelStudy.Compare(NaturalGasMixtures.TypicalNaturalGas, s).Cases;
        foreach (var a in rows)
        {
            Assert.True(a.Error == null, a.Name + a.Error);
            Assert.Equal(s.ShaftW / 18e6, a.FuelKgS, 10);
            Assert.Equal(a.RecoveredW, (700 - a.StackK) * 5000, 5);
        }
        Assert.Equal(rows[1].TrimW, rows[2].TrimW + rows[2].RecoveredW, 5);
        Assert.True(rows[4].RecoveredW > rows[4].PreheatW && rows[4].PreheatW > 0);
    }

    [Fact]
    public void NoAreaAndNoPressureHeadGiveNoCredit()
    {
        var study = FuelStudy.Compare(NaturalGasMixtures.TypicalNaturalGas,
            Design with { AreaM2 = 0, InletPa = 4.2e6 });
        foreach (var a in study.Cases)
        {
            Assert.Null(a.Error);
            Assert.Equal(0, a.ElectricW);
            Assert.Equal(0, a.RecoveredW);
            Assert.Equal(study.Cases[0].FuelKgS, a.FuelKgS);
        }
    }

    [Fact]
    public void RejectsBadBudgetsAndNeverRanksInfeasiblePoints()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        foreach (var bad in new[] { Design with { InletPa = 4e6 }, Design with { ShaftW = 0 },
                     Design with { AreaM2 = -1 }, Design with { U = double.NaN }, Design with { GeneratorEfficiency = 1.01 } })
            Assert.ThrowsAny<ArgumentException>(() => FuelStudy.Compare(gas, bad));
        Assert.All(FuelStudy.Compare(gas, Design with { DewMarginK = 300 }).Cases,
            a => Assert.NotNull(a.Error));
    }
    [Fact]
    public void PreheatAndRecoveryAreDifferentEffects()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        var basis = Design with { BackPressurePa = 0 };
        var study = FuelStudy.Compare(gas, basis);
        var hotter = FuelStudy.Compare(gas, basis with { TargetK = 350 });
        Assert.Equal(Design.InletK, study.MinimumPreheatK);
        Assert.Equal(study.Cases[0].FuelKgS, study.Cases[3].FuelKgS);
        Assert.True(hotter.Cases[3].FuelKgS > 0 && hotter.Cases[3].FuelKgS < study.Cases[3].FuelKgS);
        var path = study.Cases[0].Path;
        Assert.Equal(path[0].EnthalpyJPerKg, path[5].EnthalpyJPerKg, 4);
        Assert.Equal(Design.DeliveryPa, path.Last().PressurePa);
        Assert.Equal(Design.TargetK, path.Last().TemperatureK);
    }

    [Fact]
    public void DewConstraintCanRequireUpstreamHeat()
    {
        var s = Design with { DewMarginK = 45, AreaM2 = 4 };
        var study = FuelStudy.Compare(NaturalGasMixtures.TypicalNaturalGas, s);
        Assert.NotNull(study.Cases[1].Error);
        Assert.Null(study.Cases[3].Error);
        Assert.True(study.MinimumPreheatK > s.InletK && study.MinimumPreheatK <= study.Cases[3].PreheatK);
        Assert.Null(study.Cases.Last().Error);
    }
}
