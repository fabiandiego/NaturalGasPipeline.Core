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
}
