using NaturalGasPipeline.Thermodynamics;
using UnitsNet;

namespace NaturalGasPipeline.Compression.Tests;

public class CompressorReferenceTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper output;
    public CompressorReferenceTests(Xunit.Abstractions.ITestOutputHelper output) => this.output = output;
    // NASA/CR-2014-218114/REV1. See docs/COMPRESSOR_REFERENCE.md for the
    // standard-day reduction and the limits of this out-of-range air check.
    [Fact]
    public void HeccMeasuredPressureAndEfficiencyReproduceSpecificWorkWithinTwoPercent()
    {
        var nitrogen = StandardGasComponents.Nitrogen;
        nitrogen.MoleFraction = .79;
        var oxygen = new GasComponent
        {
            Name = "Oxygen", MoleFraction = .21,
            MolarMass = MolarMass.FromKilogramsPerMole(.0319988),
            CriticalTemperature = Temperature.FromKelvins(154.58),
            CriticalPressure = Pressure.FromPascals(5.043e6),
            AcentricFactor = .0222
        };
        var air = new GasMixture { Components = { nitrogen, oxygen } };
        const double inletPa = 14.7 * 6894.757293168;
        var request = new DesignRequest(11 * .45359237, inletPa, 288.15, 4.68 * inletPa)
        {
            FixedStages = 1, PolytropicEfficiency = .855,
            // Relax only the test's search bounds. The generated wheel is not the NASA rotor.
            MaxOutletK = 550, MaxTipMS = 700, MaxMach = 2, MaxRpm = 60000
        };
        var report = EquipmentDesign.Calculate(air, request);
        var candidate = Assert.Single(report.Candidates);
        Assert.True(candidate.Rejection == null, candidate.Rejection);
        Assert.Contains(report.Warnings, w => w.Contains("AGA8 composition outside normal range"));
        var stage = Assert.Single(candidate.Stages);

        // Independent of the request's psi and the solver's calculated tip speed.
        const double rigTipMS = Math.PI * (16.998 * .0254) * (21789d / 60);
        const double measuredWorkJPerKg = .81 * rigTipMS * rigTipMS;
        output.WriteLine($"HECC Core {stage.WorkJPerKg:F3} J/kg, reference {measuredWorkJPerKg:F3} J/kg, deviation {stage.WorkJPerKg/measuredWorkJPerKg - 1:P3}");
        Assert.InRange(stage.WorkJPerKg, .98 * measuredWorkJPerKg, 1.02 * measuredWorkJPerKg);
    }
}
