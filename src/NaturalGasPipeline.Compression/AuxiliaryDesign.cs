using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression;

/// <summary>SI design assumptions for dry steady service. Defaults are illustrative, not equipment data.
/// Optional fields require project or supplier input. Coefficients and efficiencies dimensionless unless stated.</summary>
public sealed record AuxiliaryInputs
{
    public double PipeVelocityMS { get; init; } = 12;
    public double? PipeFrictionFactor { get; init; }
    public double AirCoolerU { get; init; } = 30;
    public double AirRiseK { get; init; } = 10;
    public double FanDropPa { get; init; } = 200;
    public double FanEfficiency { get; init; } = .65;
    public double MotorEfficiency { get; init; } = .95;
    public double? FanDiameterM { get; init; }
    public double? FanFaceMS { get; init; }
    public double? SeparatorKMS { get; init; }
    public double? LiquidDensityKgM3 { get; init; }
    public double? LiquidFlowM3S { get; init; }
    public double? RetentionS { get; init; }
    public double? FilterFaceMS { get; init; }
    public double? CartridgeAreaM2 { get; init; }
    public double? FilterCapacityKg { get; init; }
    public double? CapturedDustKgS { get; init; }
    public double? ValveDropPa { get; init; }
    public double? ValveXT { get; init; }
    public double? RecuperatorTubeOuterM { get; init; }
    public double? RecuperatorTubeLengthM { get; init; }
}

/// <summary>Preliminary station auxiliary sheets with independent diagnostics. See docs/AUXILIARY_DESIGN.md.</summary>
public static class AuxiliaryDesign
{
    private static double Require(double? x, string name)
    {
        if (x is double value && value > 0 && double.IsFinite(value)) return value;
        throw new ArgumentException($"Specify positive finite {name}.");
    }

    private static DesignValue Input(string label, double value, string unit) => new(label, value, unit, "Assumption");

    /// <summary>Dry stationary gas. Pa absolute, K, kg/s and W. Inlet devices are screened
    /// at compressor suction properties without altering the hydraulic network.</summary>
    public static IReadOnlyList<EquipmentSheet> Size(GasMixture gas, DesignRequest request,
        CompressorOption selected, FuelComparison? fuel)
    {
        var sheets = new List<EquipmentSheet>();
        var a = request.Auxiliaries ?? throw new ArgumentNullException(nameof(request.Auxiliaries));
        var model = new Aga8DetailModel(gas);
        var inlet = FuelRecoverySettings.State(model, request.InletK, request.InletPa);
        double rho = inlet.MolarMassGramsPerMole * inlet.DensityMolPerLitre;
        double q = Require(request.MassKgS, "mass flow (kg/s)") / rho;
        void Add(string name, Func<List<DesignValue>, string> compute)
        {
            var values = new List<DesignValue>();
            try
            {
                string note = compute(values);
                if (values.Any(v => !double.IsFinite(v.Value)))
                    throw new ArithmeticException("Nonfinite sizing result.");
                sheets.Add(new(name, values.AsReadOnly(), note));
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                sheets.Add(new(name, Array.Empty<DesignValue>(), "Unavailable. " + ex.Message));
            }
        }

        Add("Air cooler", rows => Cooler(rows, model, gas, request, request.OutletPa, selected.OutletK, request.CoolerTargetK));
        if (request.IntercoolK is double intercool)
            foreach (var stage in selected.Stages.Take(selected.Stages.Count - 1))
                Add($"Intercooler {stage.Number}", rows => Cooler(rows, model, gas, request, stage.OutletPa, stage.OutletK, intercool));
        Add("Fuel recuperator C", rows => Recovery(rows, model, request, selected, fuel));

        Add("Process piping", rows =>
        {
            double speed = Require(a.PipeVelocityMS, "line speed (m/s)");
            rows.Add(Input("Velocity limit", speed, "m/s"));
            if (a.PipeFrictionFactor.HasValue)
                rows.Add(Input("Darcy factor", Require(a.PipeFrictionFactor, "Darcy factor"), "1"));
            void Bore(string tag, Aga8Properties state)
            {
                double density = state.MolarMassGramsPerMole * state.DensityMolPerLitre;
                double bore = Math.Sqrt(4 * request.MassKgS / (Math.PI * density * speed));
                rows.Add(new(tag + " minimum ID", bore, "m"));
                rows.Add(new(tag + " limiting Mach", speed / state.SpeedOfSound, "1"));
                if (a.PipeFrictionFactor is double f)
                    rows.Add(new(tag + " local gradient", f * density * speed * speed / (2 * bore), "Pa/m"));
            }
            Bore("Suction", inlet);
            Bore("Discharge", FuelRecoverySettings.State(model, selected.OutletK, request.OutletPa));
            return "Velocity screen before cooling. Local friction only if Darcy factor supplied. Check pressure loss and wall separately.";
        });

        Add("Vertical separator", rows =>
        {
            double k = Require(a.SeparatorKMS, "Souders–Brown K (m/s)");
            double liquid = Require(a.LiquidDensityKgM3, "liquid density (kg/m³)");
            if (liquid <= rho) throw new ArgumentException("Liquid must be denser than gas.");
            double velocity = k * Math.Sqrt((liquid - rho) / rho);
            double section = q / velocity;
            rows.Add(Input("K", k, "m/s"));
            rows.Add(Input("Liquid density", liquid, "kg/m³"));
            rows.Add(new("Gas density", rho, "kg/m³"));
            rows.Add(new("Maximum superficial velocity", velocity, "m/s"));
            rows.Add(new("Gas section", section, "m²"));
            rows.Add(new("Minimum ID", Math.Sqrt(4 * section / Math.PI), "m"));
            if (a.LiquidFlowM3S.HasValue || a.RetentionS.HasValue)
            {
                double flow = Require(a.LiquidFlowM3S, "liquid inflow (m³/s)");
                double time = Require(a.RetentionS, "residence time (s)");
                rows.Add(Input("Liquid inflow", flow, "m³/s"));
                rows.Add(Input("Residence time", time, "s"));
                rows.Add(new("Working holdup", flow * time, "m³"));
                rows.Add(new("Liquid height at minimum ID", flow * time / section, "m"));
            }
            return "Souders–Brown gas capacity at suction. Liquid data are independent of the dry-gas flow. No disengagement or head allowance.";
        });

        Add("Gas filter", rows =>
        {
            double face = Require(a.FilterFaceMS, "media face velocity (m/s)");
            rows.Add(Input("Media face limit", face, "m/s"));
            rows.Add(new("Effective area", q / face, "m²"));
            if (a.CartridgeAreaM2.HasValue)
            {
                double media = Require(a.CartridgeAreaM2, "cartridge media area (m²)");
                double count = Math.Ceiling(q / face / media);
                rows.Add(Input("Area per cartridge", media, "m²"));
                rows.Add(new("Cartridges", count, "1"));
                if (a.FilterCapacityKg.HasValue || a.CapturedDustKgS.HasValue)
                {
                    double capacity = Require(a.FilterCapacityKg, "capacity per cartridge (kg)");
                    double dust = Require(a.CapturedDustKgS, "total capture rate (kg/s)");
                    rows.Add(Input("Capacity per cartridge", capacity, "kg"));
                    rows.Add(Input("Captured dust", dust, "kg/s"));
                    rows.Add(new("Capacity-limited service time", count * capacity / dust, "s"));
                }
            }
            else if (a.FilterCapacityKg.HasValue || a.CapturedDustKgS.HasValue)
                throw new ArgumentException("Provide cartridge area for service time.");
            return "Actual suction volume. Check clean and terminal pressure losses against media curves.";
        });

        Add("Gas control valve", rows =>
        {
            double drop = Require(a.ValveDropPa, "valve pressure drop (Pa)");
            double xt = Require(a.ValveXT, "valve xT");
            double gamma = inlet.Cp / inlet.Cv;
            var (kv, choked) = ValveCapacity(q, rho, request.InletPa, drop, gamma, xt);
            rows.Add(Input("Pressure drop", drop, "Pa"));
            rows.Add(Input("xT", xt, "1"));
            rows.Add(new("Cp/Cv", gamma, "1"));
            rows.Add(new("Kv", kv, "m³/h"));
            rows.Add(new("Cv", kv / .865, "US gpm"));
            return (choked ? "Choked. " : "Subcritical. ") + "Turbulent gas at suction inlet, no attached fittings. Check rated capacity, opening and noise separately.";
        });
        return sheets.AsReadOnly();
    }

    /// <summary>IEC 60534-2-1 turbulent gas capacity, no attached fittings. Actual m³/s, kg/m³,
    /// absolute inlet Pa and differential Pa. Kv expressed in conventional m³/h at 1 bar water drop.</summary>
    public static (double Kv, bool Choked) ValveCapacity(double actualM3S, double densityKgM3,
        double inletPa, double dropPa, double gamma, double xT)
    {
        Require(actualM3S, "flow"); Require(densityKgM3, "density"); Require(inletPa, "pressure");
        Require(dropPa, "drop");
        if (!(dropPa < inletPa && gamma >= 1.08 && gamma <= 1.65 && xT > 0 && xT <= 1))
            throw new ArgumentException("Require drop below inlet, Cp/Cv in [1.08,1.65] and 0 < xT ≤ 1.");
        double limit = gamma / 1.4 * xT;
        double x = Math.Min(dropPa / inletPa, limit);
        double y = 1 - x / (3 * limit);
        double kv = 3600 * actualM3S / y * Math.Sqrt(densityKgM3 * 100 / (inletPa * x));
        return (Require(kv, "Kv"), x >= limit);
    }

    /// <summary>Unfinned cylindrical tube, steady positive film coefficients W/(m² K), diameters m,
    /// wall conductivity W/(m K), fouling resistances m² K/W. Returns outside U in W/(m² K).</summary>
    public static double TubeU(double insideM, double outsideM, double wallK, double insideH,
        double outsideH, double insideFouling = 0, double outsideFouling = 0)
    {
        Require(insideM, "ID"); Require(outsideM, "OD"); Require(wallK, "conductivity");
        Require(insideH, "inner film"); Require(outsideH, "outer film");
        if (!(outsideM > insideM && insideFouling >= 0 && outsideFouling >= 0))
            throw new ArgumentException("Check tube diameters and fouling resistances.");
        double ratio = outsideM / insideM;
        return Require(1 / (1 / outsideH + outsideFouling + outsideM * Math.Log(ratio) / (2 * wallK)
            + ratio * (insideFouling + 1 / insideH)), "overall coefficient");
    }

    /// <summary>Dry AGA8 gas at constant absolute Pa cooling from hot K to target K.
    /// Counterflow equivalent, prescribed U, ideal dry inlet air and constant air Cp.</summary>
    private static string Cooler(List<DesignValue> rows, Aga8DetailModel model, GasMixture gas,
        DesignRequest request, double pressure, double hot, double target)
    {
        var a = request.Auxiliaries;
        Require(hot, "hot inlet K"); Require(target, "cooler target K");
        if (hot <= target)
        {
            rows.Add(new("Required cooling", 0, "W"));
            return "No cooling needed to stay at or below target.";
        }
        double ambient = Require(request.AmbientK, "ambient temperature K");
        double rise = Require(a.AirRiseK, "air temperature rise K");
        double u = Require(a.AirCoolerU, "cooler U");
        if (target <= ambient || hot <= ambient + rise) throw new ArgumentException("Air temperature cross.");
        if (new PhaseEquilibrium(gas).Flash(pressure, target).VaporFraction < 1 - 1e-10)
            throw new InvalidOperationException("Wet cooler outlet. Specify a dry target.");
        var cold = FuelRecoverySettings.State(model, target, pressure);
        double h = FuelRecoverySettings.State(model, hot, pressure).Enthalpy;
        double molS = request.MassKgS * 1000 / cold.MolarMassGramsPerMole;
        double duty = Require((h - cold.Enthalpy) * molS, "cooling duty W");
        var air = new BraytonCycle(AmbientK: ambient);
        double airKgS = duty / (air.AirCp * rise);
        double volume = airKgS * air.AirR * ambient / air.AmbientPa;
        if (!(a.FanEfficiency > 0 && a.FanEfficiency <= 1 && a.MotorEfficiency > 0 && a.MotorEfficiency <= 1))
            throw new ArgumentException("Invalid fan or motor efficiency.");
        double power = volume * Require(a.FanDropPa, "air resistance Pa") / a.FanEfficiency / a.MotorEfficiency;

        // Follow hot gas from its outlet to inlet, with the opposing air warming along that coordinate.
        double min = double.PositiveInfinity;
        double Integrand(double t)
        {
            var state = FuelRecoverySettings.State(model, t, pressure);
            double approach = t - ambient - rise * (state.Enthalpy - cold.Enthalpy) / (h - cold.Enthalpy);
            if (!(approach > 0)) throw new InvalidOperationException("Internal temperature cross.");
            min = Math.Min(approach, min);
            return molS * state.Cp / approach;
        }
        double span = hot - target;
        double trap = span * (Integrand(target) + Integrand(hot)) / 2;
        double last = double.NaN, ua = 0;
        for (int n = 2; n <= 1024; n *= 2)
        {
            double step = span / n, odd = 0;
            for (int i = 1; i < n; i += 2) odd += Integrand(target + step * i);
            double next = trap / 2 + step * odd;
            ua = (4 * next - trap) / 3;
            if (Math.Abs(ua - last) < 1e-7 * ua) break;
            if (n == 1024) throw new InvalidOperationException("Cooler UA did not converge.");
            last = ua;
            trap = next;
        }
        rows.Add(new("Required cooling", duty, "W"));
        rows.Add(new("Conductance", ua, "W/K"));
        rows.Add(Input("Overall U", u, "W/(m² K)"));
        rows.Add(new("Effective area", ua / u, "m²"));
        rows.Add(new("Minimum sampled approach", min, "K"));
        rows.Add(Input("Inlet air pressure", air.AmbientPa, "Pa"));
        rows.Add(Input("Air Cp", air.AirCp, "J/(kg K)"));
        rows.Add(Input("Air rise", rise, "K"));
        rows.Add(new("Air mass flow", airKgS, "kg/s"));
        rows.Add(new("Inlet air flow", volume, "m³/s"));
        rows.Add(Input("Air resistance", a.FanDropPa, "Pa"));
        rows.Add(Input("Fan efficiency", a.FanEfficiency, "1"));
        rows.Add(Input("Motor efficiency", a.MotorEfficiency, "1"));
        rows.Add(new("Fan electrical input", power, "W"));
        if (a.FanDiameterM.HasValue || a.FanFaceMS.HasValue)
        {
            double d = Require(a.FanDiameterM, "fan diameter m");
            double speed = Require(a.FanFaceMS, "fan disk face velocity m/s");
            rows.Add(Input("Fan diameter", d, "m"));
            rows.Add(Input("Gross face velocity", speed, "m/s"));
            rows.Add(new("Fans", Math.Ceiling(volume * 4 / (Math.PI * d * d * speed)), "1"));
        }
        return "Counterflow equivalent, no gas pressure loss. Verify crossflow correction, fouling, air resistance and fin performance.";
    }

    /// <summary>Recover option C heat up to the delivery target. Full-duty surface in m² using the F6
    /// segmented AGA8 integral with exhaust capacity W/K, fixed losses and stack minimum K.</summary>
    private static string Recovery(List<DesignValue> rows, Aga8DetailModel model, DesignRequest r,
        CompressorOption selected, FuelComparison? fuel)
    {
        if (fuel == null || fuel.Cases.Count < 3) throw new ArgumentException("Fuel study required.");
        var c = fuel.Cases[2];
        if (c.Error != null) throw new ArgumentException(c.Error);
        var cold = c.Path.Single(x => x.Location == "Pressure loss");
        var state = FuelRecoverySettings.State(model, cold.TemperatureK, cold.PressurePa);
        double molS = c.FuelKgS * 1000 / state.MolarMassGramsPerMole;
        var basis = r.FuelSettings(selected.ShaftW);
        double capacity = Require(c.ExhaustKgS * basis.Cycle.ExhaustCp, "Brayton exhaust capacity W/K");
        double demand = c.RecoveredW + c.TrimW;
        rows.Add(new("Total heating duty", demand, "W"));
        rows.Add(Input("Installed area", c.AreaM2, "m²"));
        rows.Add(Input("Overall U", basis.U, "W/(m² K)"));
        rows.Add(new("Installed heat recovery", c.RecoveredW, "W"));
        rows.Add(new("Auxiliary heat", c.TrimW, "W"));
        rows.Add(Input("Fuel pressure loss", r.FuelLossPa, "Pa"));
        rows.Add(Input("Minimum stack", basis.StackMinimumK, "K"));
        if (demand > Math.Min(capacity * (c.ExhaustK - basis.StackMinimumK), c.FuelKgS * fuel.LhvJPerKg - selected.ShaftW))
            return "Full recovery infeasible at stack or cycle limit. Retain external heating.";
        var hx = new FuelRecoverySettings(basis.InletPa, cold.PressurePa, cold.TemperatureK,
            basis.IsentropicEfficiency, basis.MechanicalEfficiency, r.FuelTargetK,
            c.ExhaustK, basis.StackMinimumK, capacity);
        double surface = hx.RateHeater(new FuelExchanger(basis.U, double.MaxValue, 0), model,
            c.OutletPa, cold.TemperatureK, state.Enthalpy, molS, demand, demand).Duty.RequiredAreaM2
            ?? throw new InvalidOperationException("Unresolved area.");
        rows.Add(new("Full recovery area", surface, "m²"));
        rows.Add(new("Full recovery UA", surface * basis.U, "W/K"));
        rows.Add(new("Full recovery stack", c.ExhaustK - demand / capacity, "K"));
        var a = r.Auxiliaries;
        if (a.RecuperatorTubeOuterM.HasValue || a.RecuperatorTubeLengthM.HasValue)
        {
            double od = Require(a.RecuperatorTubeOuterM, "tube OD m");
            double length = Require(a.RecuperatorTubeLengthM, "tube length m");
            rows.Add(Input("Tube OD", od, "m"));
            rows.Add(Input("Tube length", length, "m"));
            rows.Add(new("Bare tubes for full duty", Math.Ceiling(surface / (Math.PI * od * length)), "1"));
        }
        return "Counterflow C at current cycle conditions. Recheck both pressure losses after changing area.";
    }
}
