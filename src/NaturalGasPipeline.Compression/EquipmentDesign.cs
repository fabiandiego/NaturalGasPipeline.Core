using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression;

/// <summary>Dry centrifugal compressor. Stationary-frame total flange states (Pa absolute, K)
/// with negligible approach/exit velocity, positive delivered kg/s. Illustrative search
/// criteria are editable assumptions, never manufacturer limits. See EQUIPMENT_DESIGN.md.</summary>
public sealed record DesignRequest(double MassKgS, double InletPa, double InletK, double OutletPa)
{
    public int MaxStages { get; init; } = 6;
    public int? FixedStages { get; init; }
    public double? IntercoolK { get; init; }
    public double PolytropicEfficiency { get; init; } = .82;
    public double MechanicalEfficiency { get; init; } = .98;
    public double FlowCoefficient { get; init; } = .3;
    public double WorkCoefficient { get; init; } = 5;
    public double MinRpm { get; init; } = 1000;
    public double MaxRpm { get; init; } = 30000;
    public double MaxTipMS { get; init; } = 380;
    public double MaxMach { get; init; } = 1;
    public double MaxOutletK { get; init; } = 430;
    public double MinDiameterM { get; init; } = .1;
    public double MaxDiameterM { get; init; } = 2;
    public double DriverMargin { get; init; } = .1;
    public double AllowableShearPa { get; init; } = 40e6;
    public double AmbientK { get; init; } = 288.15;
    public double CoolerTargetK { get; init; } = 303.15;
    public double? FuelSupplyPa { get; init; }
    public double? FuelSupplyK { get; init; }
    public double FuelDeliveryPa { get; init; } = 4e6;
    public double FuelTargetK { get; init; } = 320;
    public double FuelAreaM2 { get; init; } = .2;
    public double FuelLossPa { get; init; } = 200000;
    public double BackPressurePa { get; init; } = 1000;
    public double FuelU { get; init; } = 40;
    public double StackMinimumK { get; init; } = 420;
    public double ExpanderEfficiency { get; init; } = .8;
    public double ExpanderMechanicalEfficiency { get; init; } = .96;
    public double GeneratorEfficiency { get; init; } = .95;
    public double DewMarginK { get; init; } = 3;
    public double? MeasuredLhvJPerKg { get; init; }

    /// <summary>Design cycle at real shaft W, absolute Pa, K and installed area m².
    /// The auxiliary sheet and the fuel balance must use the same boundary.</summary>
    internal FuelStudySettings FuelSettings(double shaftW) =>
        new(shaftW, FuelSupplyPa ?? InletPa, FuelSupplyK ?? InletK, FuelDeliveryPa, FuelTargetK)
        {
            AreaM2 = FuelAreaM2, LossPa = FuelLossPa, BackPressurePa = BackPressurePa,
            Cycle = new BraytonCycle(AmbientK: AmbientK), U = FuelU, StackMinimumK = StackMinimumK,
            IsentropicEfficiency = ExpanderEfficiency, MechanicalEfficiency = ExpanderMechanicalEfficiency,
            GeneratorEfficiency = GeneratorEfficiency, DewMarginK = DewMarginK,
            MeasuredLhvJPerKg = MeasuredLhvJPerKg, MaxPreheatK = Math.Max(390, FuelSupplyK ?? InletK)
        };

    public StageGeometry Geometry { get; init; } = new();
    public AuxiliaryInputs Auxiliaries { get; init; } = new();
    public DriveCriteria Drive { get; init; } = new();
    public StageDistribution Distribution { get; init; }
}

public enum StageDistribution { EqualRatio, EqualWork, CommonDiameter }

/// <summary>Geometry assumptions. Flow area fraction, diametric ratios, velocity
/// ratios to tip speed, slip fraction of tip speed, thickness m, density kg/m³.
/// Optional loss coefficients require a calibrated set on the stated velocity bases.</summary>
public sealed record StageGeometry(double OpenFraction = .94, double HubEyeRatio = .45,
    double InletVelocityRatio = .30, double ExitVelocityRatio = .20, double SlipFactor = .9,
    double DiffuserRatio = 1.6, double CollectorVelocityRatio = .15, int BladeCount = 15,
    double BladeThicknessM = .002, double RotorDensityKgM3 = 7800, double PoissonRatio = .3,
    double? DiskStressLimitPa = null, StageLosses? Losses = null);

/// <summary>Dimensionless dissipated head coefficients based respectively on mean
/// relative eye speed, relative exit speed, absolute exit speed and collector speed.
/// No default loss set. Supply calibrated nonnegative values together.</summary>
public sealed record StageLosses(double Incidence, double Passage, double Diffusion, double Collector);

public sealed record DesignValue(string Label, double Value, string Unit, string Kind = "Calculated");
public sealed record EquipmentSheet(string Name, IReadOnlyList<DesignValue> Values, string Note)
{
    public bool RequiresReview { get; init; }
}
public sealed record DesignReport(DesignRequest Request, IReadOnlyList<CompressorOption> Candidates,
    CompressorOption? Selected, IReadOnlyList<EquipmentSheet> Sheets, IReadOnlyList<string> Warnings);

/// <summary>Whole train on one shaft. CoolingW is interstage heat removed, excluding final cooler.
/// Do not use numerical results when Rejection is set.</summary>
public sealed record CompressorOption(int StageCount, string? Rejection, IReadOnlyList<StageDesign> Stages,
    double Rpm = 0, double ShaftW = 0, double RatingW = 0, double TorqueNm = 0,
    double ShaftDiameterM = 0, double OutletK = 0, double HeadJPerKg = 0, double CoolingW = 0);

/// <summary>SI per wheel. Total absolute Pa, K. Actual suction volume in m³/s.
/// Absolute circumferential velocity is positive with rotation. Relative blade
/// angles (rad) measured from the negative tangent towards the meridional direction.</summary>
public sealed record StageDesign(int Number, double InletPa, double OutletPa, double InletK,
    double OutletK, double FlowM3S, double HeadJPerKg, double WorkJPerKg, double DiameterM,
    double TipMS, double Mach, double Phi, double Psi, double WidthM, double EyeM, double HubM,
    double Cu2MS, double Cm2MS, double InletAngleRad, double OutletAngleRad, double DiffuserM,
    double VoluteAreaM2, double Cm1MS, double RelativeMach, double ExitDensityKgM3,
    double Reynolds, double SchultzHeadJPerKg, double DiskStressPa, double DiffuserRecoveryPa,
    double Efficiency, double InletEntropyJPerKgK, double OutletEntropyJPerKgK, double ExitOpenFraction);

/// <summary>Catalogue-independent sizing from local duty. Failed secondary design
/// calculations leave the compressor result available with a diagnostic.</summary>
public static class EquipmentDesign
{
    /// <summary>Evaluate positive-flow dry gas trains with absolute SI flange conditions.
    /// Rank by shaft power (0.001% equivalence band), then stage count.</summary>
    public static DesignReport Calculate(GasMixture gas, DesignRequest request)
    {
        if (gas is null) throw new ArgumentNullException(nameof(gas));
        if (request is null) throw new ArgumentNullException(nameof(request));
        var designer = new CentrifugalDesign(gas, request);
        var cases = new List<CompressorOption>();
        var warnings = new List<string>();
        var sheets = new List<EquipmentSheet>();
        int last = request.FixedStages ?? request.MaxStages;
        for (int n = request.FixedStages ?? 1; n <= last; n++) cases.Add(designer.Evaluate(n));
        var feasible = cases.Where(c => c.Rejection == null).ToArray();
        if (feasible.Length == 0)
        {
            warnings.Add("No feasible train. Review the rejection for each stage count.");
            return new(request, cases, null, sheets, warnings);
        }
        double best = feasible.Min(c => c.ShaftW);
        var selected = feasible.First(c => c.ShaftW <= best * 1.00001);
        warnings.AddRange(designer.Warnings(selected));
        sheets.AddRange(designer.Sheets(selected));

        FuelComparison? fuel = null;
        void TrySection(string name, Action build)
        {
            try { build(); }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                warnings.Add(name + ": " + ex.Message);
            }
        }
        TrySection("Fuel", () =>
        {
            var settings = request.FuelSettings(selected.ShaftW);
            fuel = FuelStudy.Compare(gas, settings);
            if (fuel.Cases[2].Error is string error) warnings.Add("F6 C: " + error);
            if (fuel.Cases.Any(c => c.OutsideNormalRange)) warnings.Add("Fuel outside AGA8 normal range.");
        });
        TrySection("Drive", () =>
        {
            foreach (var sheet in DriveDesign.Size(gas, request, selected, fuel))
            {
                sheets.Add(sheet);
                if (sheet.RequiresReview)
                    warnings.Add(sheet.Name + ": " + sheet.Note);
            }
        });
        TrySection("Auxiliaries", () => sheets.AddRange(AuxiliaryDesign.Size(gas, request, selected, fuel)));
        return new(request, cases.AsReadOnly(), selected, sheets.AsReadOnly(), warnings.AsReadOnly());
    }
}
