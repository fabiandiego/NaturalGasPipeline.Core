using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression.Tests;

public class DriveDesignTests
{
    private static readonly DesignRequest Request = new(75, 7e6, 288.15, 8.75e6);
    private static readonly CompressorOption Duty = new(1, null, Array.Empty<StageDesign>(), 9000, 2e6, 2.2e6);

    [Fact]
    public void ParallelDuctsCloseMassAndEqualHead()
    {
        var result = DriveDesign.ParallelExhaust(12, 4, 16);
        Assert.Equal(8, result.MainKgS, 10);
        Assert.Equal(4, result.RecoveryKgS, 10);
        Assert.Equal(256, result.DropPa, 10);
        Assert.Throws<ArgumentException>(() => DriveDesign.ParallelExhaust(1, 0, 2));
        Assert.Throws<ArgumentException>(() => DriveDesign.ParallelExhaust(1, 2, double.NaN));
    }

    [Fact]
    public void WithoutFuelOnlyElectricRemainsAvailable()
    {
        var sheets = DriveDesign.Size(NaturalGasMixtures.TypicalNaturalGas, Request, Duty, null);
        var electric = sheets[0].Values.ToDictionary(v => v.Label, v => v.Value);
        Assert.Equal(3, electric["Compressor / motor speed"], 9);
        Assert.Equal(Duty.ShaftW, electric["Geared grid demand"] * .96 * .98, 6);
        Assert.Empty(sheets[1].Values);
        Assert.Empty(sheets[2].Values);
        Assert.Throws<ArgumentException>(() => DriveDesign.Size(NaturalGasMixtures.TypicalNaturalGas,
            Request, Duty, null, new DriveCriteria(HubRatio: 1)));
    }

    [Fact]
    public void SingleWheelAndTwoShaftCycleCloseAgainstPhaseSix()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        var fuel = FuelStudy.Compare(gas, new FuelStudySettings(2e6, 7e6, 288.15, 4e6, 320) { AreaM2 = .2 });
        var c = fuel.Cases[2];
        var sheets = DriveDesign.Size(gas, Request, Duty, fuel);
        Assert.All(sheets, sheet => Assert.True(sheet.Values.Count > 0, sheet.Note));
        var turbine = sheets[1].Values.ToDictionary(v => v.Label, v => v.Value);
        Assert.Equal(Duty.ShaftW, turbine["Power turbine shaft"], 6);
        Assert.Equal(c.AirKgS + c.FuelKgS, turbine["Exhaust"], 10);
        Assert.Equal(c.ExhaustKgS * 1150 * (1350 - c.ExhaustK) * .98,
            turbine["Air compressor"] + turbine["Power turbine shaft"], 6);
        var wheel = sheets[2].Values.ToDictionary(v => v.Label, v => v.Value);
        double speed = wheel["Wheel speed"];
        Assert.Equal(c.ExpanderW, wheel["Wheel torque"] * 2 * Math.PI * speed, 7);
        Assert.Equal(c.ExpanderW, c.FuelKgS * wheel["Inlet whirl"] * wheel["Inlet tip speed"] * .96, 4);
        Assert.Equal(wheel["Inlet tip speed"], Math.PI * speed * wheel["Wheel diameter"], 7);
        Assert.Equal(4e6, wheel["Delivery pressure"]);
        Assert.InRange(wheel["Nozzle Mach"], .01, 1);
        Assert.True(wheel["Geared generator output"] < c.ElectricW);
        var invalid = DriveDesign.Size(gas, Request, Duty, fuel, new DriveCriteria(SpeedRatio: .1));
        Assert.Empty(invalid[2].Values);
        Assert.NotEmpty(invalid[1].Values);
    }

    [Fact]
    public void ParallelRecoveryClosesPressureHeatAndShaftDuty()
    {
        var request = Request with { Drive = new DriveCriteria(MainResistance:4, RecoveryResistance:16) };
        var report = EquipmentDesign.Calculate(NaturalGasMixtures.TypicalNaturalGas, request);
        var sheet = report.Sheets.Single(x => x.Name == "Parallel exhaust");
        Assert.NotEmpty(sheet.Values);
        double V(string key) => sheet.Values.Single(x => x.Label == key).Value;
        Assert.Equal(V("Equal pressure loss"),4*Math.Pow(V("Main flow"),2),3);
        Assert.Equal(V("Equal pressure loss"),16*Math.Pow(V("Recovery flow"),2),3);
        Assert.Equal(V("Recovery"),1150*V("Recovery flow")*(V("Hot inlet")-V("Branch outlet")),5);
        Assert.True(V("Trim") >= 0);
        Assert.Equal(V("Recovery"),1150*(V("Recovery flow")+V("Main flow"))*(V("Hot inlet")-V("Mixed stack")),5);
    }

    [Fact]
    public void DirectAndWheelLimitsAreIndependentAndInclusive()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        var fuel = FuelStudy.Compare(gas, new FuelStudySettings(2e6, 7e6, 288.15, 4e6, 320) { AreaM2 = .2 });
        EquipmentSheet Size(DriveCriteria criteria) => DriveDesign.Size(gas, Request, Duty, fuel, criteria)[2];
        var basis = Size(new());
        Assert.StartsWith("Unverified", basis.Note);
        Assert.True(basis.RequiresReview);
        double Get(string key) => basis.Values.Single(x => x.Label == key).Value;
        double n = Get("Wheel speed"), h = Get("Blade height"), d = Get("Wheel diameter");
        var limits = new DriveCriteria { MaxWheelRevS = n, MaxGeneratorRevS = n, MinWheelM = d,
            MinBladeM = h, ClearanceM = h / 32, MaxClearanceRatio = 1.0 / 32 };
        Assert.False(Size(limits).RequiresReview);
        var geared = Size(limits with { MaxGeneratorRevS = n / 2 });
        Assert.StartsWith("Rejected direct", geared.Note);
        Assert.DoesNotContain(geared.Values, x => x.Label == "Direct generator output");
        Assert.Contains(geared.Values, x => x.Label == "Geared generator output");
        var slow = Size(limits with { MaxWheelRevS = n / 2 });
        Assert.Contains("no diameter", slow.Note);
        Assert.Equal(2 * d, slow.Values.Single(x => x.Label == "Required minimum inlet diameter").Value, 10);
        foreach (var sheet in new[] { slow, Size(limits with { MinWheelM = 2*d }),
            Size(limits with { MinBladeM = 2*h }), Size(limits with { ClearanceM = h/16 }) })
        {
            Assert.StartsWith("Rejected wheel", sheet.Note);
            Assert.DoesNotContain(sheet.Values, x => x.Unit == "W");
            Assert.True(sheet.RequiresReview);
        }
        foreach (var invalid in new[] { limits with { MaxWheelRevS = double.NaN },
            limits with { MinWheelM = 0 }, limits with { ClearanceM = null },
            limits with { MaxClearanceRatio = 1 }, limits with { ClearanceM = -1 } })
            Assert.Empty(Size(invalid).Values);
    }

    [Fact]
    public void SearchPreservesCaseCAndRecomputesContinuityAtLowerSpeed()
    {
        var gas = NaturalGasMixtures.TypicalNaturalGas;
        var fuel = FuelStudy.Compare(gas, new FuelStudySettings(2e6, 7e6, 288.15, 4e6, 320) { AreaM2 = .2 });
        var c = fuel.Cases[2];
        var basis = DriveDesign.Size(gas, Request, Duty, fuel)[2].Values.ToDictionary(x => x.Label, x => x.Value);
        double n = basis["Wheel speed"], h = basis["Blade height"];
        var bounds = new DriveCriteria
        {
            MaxWheelRevS = n / 2, MaxGeneratorRevS = n / 3, MinBladeM = h * .8,
            MinWheelM = basis["Wheel diameter"], ClearanceM = .04 * h, MaxClearanceRatio = .05,
            MinRadialRatio = .05, MinExitTipRatio = .2
        };
        var sheets = DriveDesign.Size(gas, Request, Duty, fuel, bounds);
        Assert.StartsWith("Rejected wheel", sheets[2].Note);
        var alternative = sheets[3];
        Assert.False(alternative.RequiresReview, alternative.Note);
        double V(string key) => alternative.Values.Single(x => x.Label == key).Value;
        Assert.InRange(V("Wheel speed"), n / 3 * .999999, n / 3);
        Assert.True(V("Blade height") >= .8 * h);
        Assert.InRange(V("Gap / height"), 0, .05);
        Assert.InRange(V("Radial velocity ratio"), .05, .25);
        Assert.InRange(V("Exit tip ratio"), .2, .65);
        Assert.Equal(c.FuelKgS, V("Inlet static density") * Math.PI * V("Wheel diameter") *
            V("Blade height") * V("Inlet radial velocity") * bounds.OpenFraction, 10);
        Assert.Equal(c.ExpanderW, V("Wheel torque") * 2 * Math.PI * V("Wheel speed"), 7);
        Assert.Equal(c.ElectricW, V("Direct generator output"));
        Assert.Equal(Request.FuelDeliveryPa, V("Delivery pressure"));
        Assert.True(V("Inlet trials") > 1);

        EquipmentSheet Search(DriveCriteria input) => DriveDesign.Size(gas, Request, Duty, fuel, input)[3];
        var rejected = Search(bounds with { MinRadialRatio = .25 });
        Assert.Contains("No passing sample", rejected.Note);
        Assert.DoesNotContain(rejected.Values, x => x.Unit == "W");
        Assert.Contains("conflicts", Search(bounds with { MinExitTipRatio = .4 }).Note);
        foreach (var invalid in new[] { bounds with { MinRadialRatio = null }, bounds with { MinExitTipRatio = 0 },
            bounds with { MinRadialRatio = double.NaN }, bounds with { MinRadialRatio = .26 } })
            Assert.Empty(Search(invalid).Values);
    }
}
