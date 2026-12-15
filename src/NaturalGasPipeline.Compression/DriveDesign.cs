using NaturalGasPipeline.Thermodynamics;
using static NaturalGasPipeline.Compression.FuelRecoverySettings;

namespace NaturalGasPipeline.Compression;

/// <summary>Illustrative design choices for a single radial inflow wheel and alternate drives.
/// Ratios are dimensionless. Speeds are rev/s, frequency Hz. No inferred vendor limits.</summary>
public sealed record DriveCriteria(double SpeedRatio = .68, double RadialRatio = .25,
    double AxialRatio = .35, double HubRatio = .4, double ExitTipRatio = .65,
    double OpenFraction = .95, double MotorEfficiency = .96, double GearEfficiency = .98,
    double MotorFrequencyHz = 50, int PolePairs = 1, double? MainResistance = null,
    double? RecoveryResistance = null)
{
    /// <summary>Lower search bound for inward inlet velocity / inlet tip speed, dimensionless.</summary>
    public double? MinRadialRatio { get; init; }
    /// <summary>Lower search bound for exit tip / inlet diameter, dimensionless. Supply both bounds.</summary>
    public double? MinExitTipRatio { get; init; }
    /// <summary>Maximum wheel operating frequency, rev/s.</summary>
    public double? MaxWheelRevS { get; init; }
    /// <summary>Maximum generator rotor frequency, rev/s, direct coupling only.</summary>
    public double? MaxGeneratorRevS { get; init; }
    /// <summary>Minimum inlet wheel diameter, m.</summary>
    public double? MinWheelM { get; init; }
    /// <summary>Minimum inlet blade height, m.</summary>
    public double? MinBladeM { get; init; }
    /// <summary>Running tip gap at the inlet, m. Requires MaxClearanceRatio.</summary>
    public double? ClearanceM { get; init; }
    /// <summary>Maximum gap divided by inlet blade height, dimensionless, between zero and one.</summary>
    public double? MaxClearanceRatio { get; init; }
}

/// <summary>Positive exhaust flows in kg/s with equal parallel losses in Pa.</summary>
public sealed record ExhaustSplit(double MainKgS, double RecoveryKgS, double DropPa);

/// <summary>Steady preliminary phase 7B/C sheets. Uses phase 6 case C at compressor shaft demand.</summary>
public static class DriveDesign
{
    /// <summary>Low Mach exhaust ducts with common endpoints, no fan. Coefficients
    /// are Pa/(kg/s)² at the operating densities. Recompute the cycle and heat
    /// exchanger with the new loss and branch flow before claiming any savings.</summary>
    public static ExhaustSplit ParallelExhaust(double exhaustKgS, double mainResistance, double recoveryResistance)
    {
        if (!(exhaustKgS > 0 && mainResistance > 0 && recoveryResistance > 0 &&
              double.IsFinite(exhaustKgS + mainResistance + recoveryResistance)))
            throw new ArgumentException("Positive flow and two finite positive resistances required.");
        double a = Math.Sqrt(mainResistance), b = Math.Sqrt(recoveryResistance);
        double main = exhaustKgS * (b / (a + b));
        double recovery = exhaustKgS * (a / (a + b));
        double drop = mainResistance * main * main;
        if (!(main > 0 && recovery > 0 && drop > 0 && double.IsFinite(drop)))
            throw new ArithmeticException("Unrepresentable exhaust split.");
        return new(main, recovery, drop);
    }

    /// <summary>Dry fuel, SI, absolute pressure. Motor, turbine and generator options
    /// are mutually exclusive alternatives within each service. See DRIVE_DESIGN.md.</summary>
    public static IReadOnlyList<EquipmentSheet> Size(GasMixture gas, DesignRequest request,
        CompressorOption selected, FuelComparison? fuel) => Size(gas, request, selected, fuel, request.Drive);

    /// <summary>Screen an alternative design at fixed compressor shaft power W and speed rpm.</summary>
    public static IReadOnlyList<EquipmentSheet> Size(GasMixture gas, DesignRequest request,
        CompressorOption selected, FuelComparison? fuel, DriveCriteria d)
    {
        if (d is null || gas is null || request is null || selected is null ||
            !(selected.ShaftW > 0 && selected.Rpm > 0 && selected.RatingW >= selected.ShaftW &&
              double.IsFinite(selected.RatingW + selected.Rpm)) || selected.Rejection != null)
            throw new ArgumentException("A feasible positive compressor duty and drive criteria are required.");
        if (new[] { d.SpeedRatio, d.RadialRatio, d.AxialRatio, d.HubRatio, d.ExitTipRatio,
            d.OpenFraction, d.GearEfficiency, d.MotorEfficiency }.Any(x => !(x > 0 && x <= 1)) ||
            d.HubRatio == 1 || d.ExitTipRatio == 1 || d.PolePairs < 1 ||
            !(d.MotorFrequencyHz > 0 && double.IsFinite(d.MotorFrequencyHz)))
            throw new ArgumentException("Invalid wheel ratios, efficiency, pole count or frequency.");
        double motorSpeed = d.MotorFrequencyHz / d.PolePairs;
        double ratio = selected.Rpm / (60 * motorSpeed);
        var sheets = new List<EquipmentSheet>
        {
            new("Electric drive", new DesignValue[]
            {
                new("Motor efficiency", d.MotorEfficiency, "1", "Assumption"),
                new("Gear efficiency", d.GearEfficiency, "1", "Assumption"),
                new("Direct electric demand", selected.ShaftW / d.MotorEfficiency, "W"),
                new("Direct shaft rating", selected.RatingW, "W"),
                new("Grid frequency", d.MotorFrequencyHz, "Hz", "Assumption"),
                new("Pole pairs", d.PolePairs, "1", "Assumption"),
                new("Synchronous speed", motorSpeed, "rev/s"),
                new("Compressor / motor speed", ratio, "1"),
                new("Geared motor rating", selected.RatingW / d.GearEfficiency, "W"),
                new("Geared grid demand", selected.ShaftW / (d.MotorEfficiency * d.GearEfficiency), "W")
            }, "Direct speed-controlled motor or geared synchronous motor. Ratings include the requested shaft margin.")
        };

        const string turbine = "Gas turbine";
        const string wheel = "Radial expander and generator";
        var c = fuel?.Cases.ElementAtOrDefault(2);
        if (fuel == null || c == null || c.Error != null)
        {
            string reason = "Unavailable. " + (c?.Error ?? "No phase 6 case C.");
            sheets.Add(new(turbine, Array.Empty<DesignValue>(), reason) { RequiresReview = true });
            sheets.Add(new(wheel, Array.Empty<DesignValue>(), reason) { RequiresReview = true });
            return sheets;
        }
        void Add(string name, Func<EquipmentSheet> calculate)
        {
            try
            {
                var result = calculate();
                if (result.Values.Any(v => !double.IsFinite(v.Value)))
                    throw new ArithmeticException("Nonfinite equipment state.");
                sheets.Add(result);
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException)
            {
                sheets.Add(new(name, Array.Empty<DesignValue>(), "Unavailable. " + e.Message) { RequiresReview = true });
            }
        }
        Add(turbine, () =>
        {
            var cycle = new BraytonCycle(AmbientK: request.AmbientK);
            double t2 = cycle.AmbientK * (1 + (Math.Pow(cycle.PressureRatio, cycle.AirR / cycle.AirCp) - 1)
                / cycle.CompressorEfficiency);
            double internalW = c.AirKgS * cycle.AirCp * (t2 - cycle.AmbientK);
            double capacity = c.ExhaustKgS * cycle.ExhaustCp;
            double splitK = cycle.FiringK - internalW / (capacity * cycle.ShaftEfficiency);
            double freeW = capacity * (splitK - c.ExhaustK) * cycle.ShaftEfficiency;
            if (!(internalW > 0 && freeW > 0 && Math.Abs(freeW - selected.ShaftW) <= 1e-6 * selected.ShaftW))
                throw new InvalidOperationException("Case C must match the preliminary Brayton cycle and shaft duty.");
            var rows = new List<DesignValue>
            {
                new("Air", c.AirKgS, "kg/s"), new("Fuel", c.FuelKgS, "kg/s"),
                new("Exhaust", c.ExhaustKgS, "kg/s"), new("Compressor outlet", t2, "K"),
                new("Air compressor", internalW, "W"), new("Gas generator gross", internalW / cycle.ShaftEfficiency, "W"),
                new("Power turbine inlet", splitK, "K"), new("Exhaust temperature", c.ExhaustK, "K"),
                new("Power turbine shaft", freeW, "W"), new("Direct shaft speed", selected.Rpm / 60, "rev/s"),
                new("Direct torque", freeW * 60 / (2 * Math.PI * selected.Rpm), "N·m"),
                new("Required site rating", selected.RatingW, "W"),
                new("Site reserve", selected.RatingW - selected.ShaftW, "W"),
                new("Shaft / fuel LHV", freeW / (fuel.LhvJPerKg * c.FuelKgS), "1"),
                new("Specific fuel", c.FuelKgS / freeW, "kg/J"),
                new("Cycle residual", c.CycleResidualW, "W")
            };
            var valve = fuel.Cases[0];
            if (valve.Error == null) rows.Add(new("Fuel change vs valve", c.FuelKgS - valve.FuelKgS, "kg/s"));
            return new(turbine, rows, "Case C. Idealized two-shaft work allocation with common shaft efficiency. Site rating is a requirement, not an ISO nameplate.");
        });
        if (d.MainResistance.HasValue || d.RecoveryResistance.HasValue)
            Add("Parallel exhaust", () => Bypass(gas, request, selected, fuel, c, d));
        Add(wheel, () => Radial(wheel, gas, request, c, d, motorSpeed));
        if (d.MinRadialRatio.HasValue || d.MinExitTipRatio.HasValue)
        {
            const string alternative = "Radial wheel alternative";
            Add(alternative, () => Radial(alternative, gas, request, c, d, motorSpeed, search: true));
        }
        return sheets;
    }

    /// <summary>Re-solve case C at fixed shaft W and delivery K for low Mach parallel
    /// exhaust ducts without a fan. Resistances in Pa/(kg/s)² replace the full-line loss.</summary>
    private static EquipmentSheet Bypass(GasMixture gas, DesignRequest r, CompressorOption selected,
        FuelComparison fuel, FuelAlternative c, DriveCriteria d)
    {
        if (d.MainResistance is not double main || d.RecoveryResistance is not double branch || r.FuelAreaM2 <= 0)
            throw new ArgumentException("Supply both positive resistances and installed area.");
        var settings = r.FuelSettings(selected.ShaftW);
        var model = new Aga8DetailModel(gas);
        var cycle = settings.Cycle;
        double molKg = 1000 / model.MolarMassGramsPerMole;
        var target = State(model, r.FuelTargetK, r.FuelDeliveryPa);
        double sensible = (target.Enthalpy - State(model,298.15,101325).Enthalpy) * molKg;
        double loss = 0;
        for (int iteration = 0; iteration < 80; iteration++)
        {
            var duty = cycle.Solve(selected.ShaftW, fuel.LhvJPerKg, fuel.Properties.AirKgPerKg, sensible, loss);
            var split = ParallelExhaust(duty.ExhaustKgS, main, branch);
            if (Math.Abs(loss - split.DropPa) > 1e-5)
            {
                loss = split.DropPa;
                continue;
            }
            double capacity = split.RecoveryKgS * cycle.ExhaustCp;
            if (duty.ExhaustK < settings.StackMinimumK)
                throw new InvalidOperationException("Exhaust below recovery floor.");
            var cold = c.Path.Single(x => x.Location == "Pressure loss");
            double h = State(model, cold.TemperatureK, cold.PressurePa).Enthalpy;
            double flow = duty.FuelKgS * molKg;
            double demand = Math.Max(0, flow * (target.Enthalpy - h));
            var heater = new FuelRecoverySettings(settings.InletPa, cold.PressurePa, cold.TemperatureK,
                settings.IsentropicEfficiency, settings.MechanicalEfficiency, r.FuelTargetK,
                duty.ExhaustK, settings.StackMinimumK, capacity);
            double available = Math.Min(capacity * (duty.ExhaustK - settings.StackMinimumK),
                Math.Max(0,duty.FuelKgS*fuel.LhvJPerKg-selected.ShaftW));
            double heat = heater.RateHeater(new FuelExchanger(settings.U,r.FuelAreaM2,0),model,
                c.OutletPa,cold.TemperatureK,h,flow,demand,Math.Min(available,demand)).Watts;
            double electric = c.ElectricW * duty.FuelKgS / c.FuelKgS;
            double net = duty.FuelKgS*fuel.LhvJPerKg + demand - heat - electric;
            return new("Parallel exhaust", new DesignValue[]
            {
                new("Main resistance",main,"Pa/(kg/s)²","Required"),
                new("Recovery resistance",branch,"Pa/(kg/s)²","Required"),
                new("Main flow",split.MainKgS,"kg/s"), new("Recovery flow",split.RecoveryKgS,"kg/s"),
                new("Equal pressure loss",loss,"Pa"), new("Fuel",duty.FuelKgS,"kg/s"),
                new("Hot inlet",duty.ExhaustK,"K"), new("Branch outlet",duty.ExhaustK-heat/capacity,"K"),
                new("Mixed stack",duty.ExhaustK-heat/(duty.ExhaustKgS*cycle.ExhaustCp),"K"),
                new("Recovery",heat,"W"), new("Trim",demand-heat,"W"), new("Electric",electric,"W"),
                new("Net demand",net,"W"), new("Saving vs full-flow C",c.NetInputW-net,"W")
            }, "Case C with parallel exhaust. Constant resistance, fixed U and dry gas. No induced draft fan.");
        }
        throw new InvalidOperationException("Parallel exhaust and turbine did not converge.");
    }

    /// <summary>Single radial stage. Axial exit, no exit swirl, ideal stator and exit
    /// recovery. Positive inlet whirl along rotation. Areas normal to velocity in m²,
    /// absolute Pa, K, actual m/s and J/kg. Only dry subsonic converging stators.</summary>
    private static EquipmentSheet Radial(string name, GasMixture gas, DesignRequest request,
        FuelAlternative c, DriveCriteria d, double synchronous, bool search = false)
    {
        double p0 = request.FuelSupplyPa ?? request.InletPa;
        if (!(c.FuelKgS > 0 && c.ExpanderW > 0 && c.OutletPa < p0 &&
            Math.Abs(c.OutletPa - request.FuelLossPa - request.FuelDeliveryPa) < 1))
            throw new InvalidOperationException("No positive expansion or inconsistent turbine pressure budget.");
        var aga = new Aga8DetailModel(gas);
        var pr = new PhaseEquilibrium(gas);
        var inlet = State(aga, c.PreheatK, p0);
        var outlet = State(aga, c.OutletK, c.OutletPa);
        double kgMol = inlet.MolarMassGramsPerMole / 1000;
        var ideal = State(aga, Solve(aga, c.OutletPa, inlet.Entropy, c.PreheatK, true), c.OutletPa);
        double c0 = Math.Sqrt(2 * (inlet.Enthalpy - ideal.Enthalpy) / kgMol);
        double u = d.SpeedRatio * c0;
        double work = (inlet.Enthalpy - outlet.Enthalpy) / kgMol;
        double whirl = work / u;
        double axial = d.AxialRatio * u;

        // Static state from stagnation h,s. Both roots must be on the stable dry branch.
        (double p, double rho, double sound) Static(Aga8Properties total, double pa, double k, double speed, double low)
        {
            double h = total.Enthalpy - .5 * speed * speed * kgMol;
            double high = pa;
            for (int i = 0; i < 50; i++)
            {
                double mid = (low + high) / 2;
                double t = Solve(aga, mid, total.Entropy, k, true);
                var state = State(aga, t, mid);
                if (Math.Abs(state.Enthalpy - h) <= 1e-7)
                {
                    if (pr.Flash(mid, t).VaporFraction < 1 - 1e-10)
                        throw new InvalidOperationException("Two-phase static state.");
                    return (mid, state.DensityMolPerLitre * state.MolarMassGramsPerMole, state.SpeedOfSound);
                }
                if (state.Enthalpy > h) high = mid;
                else low = mid;
            }
            throw new InvalidOperationException("Static state outside isentropic pressure bracket.");
        }
        var b = Static(outlet, c.OutletPa, c.OutletK, axial, .5 * c.OutletPa);
        double exit = Math.Sqrt(4 * c.FuelKgS / (Math.PI * b.rho * axial * d.OpenFraction * (1 - d.HubRatio * d.HubRatio)));
        double diameter = exit / d.ExitTipRatio;
        if (search)
        {
            if (!(d.MinRadialRatio > 0 && d.MinRadialRatio <= d.RadialRatio &&
                  d.MinExitTipRatio > 0 && d.MinExitTipRatio <= d.ExitTipRatio))
                throw new ArgumentException("Supply both positive search minima within their starting ratios.");
            // Fixed U and exit annulus. The smallest allowed D maximizes inlet height.
            double ceiling = Math.Min(d.MaxWheelRevS ?? double.PositiveInfinity,
                d.MaxGeneratorRevS ?? double.PositiveInfinity);
            diameter = Math.Max(diameter, Math.Max(d.MinWheelM ?? 0, u / (Math.PI * ceiling)));
            if (!(axial < b.sound))
                throw new InvalidOperationException("Axial exit velocity alone reaches sonic speed.");
            double sonicDiameter = u * exit / Math.Sqrt((b.sound - axial) * (b.sound + axial));
            // Strict subsonic exit. Step above equality, also guarding speed-limit rounding.
            if (diameter <= sonicDiameter || u / (Math.PI * diameter) > ceiling)
                diameter = Math.Max(diameter, sonicDiameter) * (1 + 1e-15);
            if (!(diameter <= exit / d.MinExitTipRatio.Value && double.IsFinite(diameter)))
                throw new InvalidOperationException("Speed, exit Mach or minimum diameter conflicts with the minimum exit tip ratio.");
        }
        double speed = u / (Math.PI * diameter);
        double exitRatio = exit / diameter;
        double relOut = Math.Sqrt(axial * axial + Math.Pow(u * exitRatio, 2)) / b.sound;
        if (!(relOut < 1))
            throw new InvalidOperationException("Transonic exit at the requested diameter.");

        // Static inlet density changes with radial velocity. Re-solve each trial.
        (double p, double rho, double mach, double relative, double height) Inlet(double velocity)
        {
            double nozzle = Math.Sqrt(whirl * whirl + velocity * velocity);
            if (!(nozzle < c0 && work > 0))
                throw new InvalidOperationException("Stator consumes the available head. Change speed or radial ratio.");
            var state = Static(inlet, p0, c.PreheatK, nozzle, c.OutletPa);
            double relative = Math.Sqrt(velocity * velocity + Math.Pow(whirl - u, 2)) / state.sound;
            if (!(nozzle < state.sound && relative < 1))
                throw new InvalidOperationException("Transonic nozzle or rotor inlet exceeds this design model.");
            return (state.p, state.rho, nozzle / state.sound, relative,
                c.FuelKgS / (state.rho * Math.PI * diameter * velocity * d.OpenFraction));
        }
        const int intervals = 12;
        int trials = 0;
        double radialRatio = d.RadialRatio;
        (double p, double rho, double mach, double relative, double height) a;
        while (true)
        {
            trials++;
            bool last = !search || trials > intervals || radialRatio == d.MinRadialRatio;
            try
            {
                a = Inlet(radialRatio * u);
                if (last || (!(a.height < d.MinBladeM) && !(d.ClearanceM / a.height > d.MaxClearanceRatio)))
                    break;
            }
            catch (InvalidOperationException) when (!last)
            {
                // A lower inlet speed can recover a dry subsonic state.
            }
            double lower = d.MinRadialRatio!.Value;
            radialRatio = trials >= intervals ? lower : d.RadialRatio - (d.RadialRatio - lower) * trials / intervals;
        }
        double radial = radialRatio * u;
        double nozzleSpeed = Math.Sqrt(whirl * whirl + radial * radial);
        double height = a.height;
        var rows = new List<DesignValue>
        {
            new("Wheel / ideal speed", d.SpeedRatio, "1", "Assumption"),
            new("Ideal jet speed", c0, "m/s"), new("Inlet tip speed", u, "m/s"),
            new("Inlet whirl", whirl, "m/s"), new("Inlet radial velocity", radial, "m/s"),
            new("Nozzle angle from tangent", Math.Atan2(radial, whirl), "rad"),
            new("Nozzle Mach", a.mach, "1"), new("Relative inlet Mach", a.relative, "1"),
            new("Inlet static density", a.rho, "kg/m³"),
            new("Radial velocity ratio", radialRatio, "1"), new("Exit tip ratio", exitRatio, "1"),
            new("Relative exit tip Mach", relOut, "1"), new("Nozzle static pressure", a.p, "Pa"),
            new("Nozzle free area", c.FuelKgS / (a.rho * nozzleSpeed), "m²"),
            new("Wheel diameter", diameter, "m"), new("Blade height", height, "m"),
            new("Exit tip diameter", exit, "m"), new("Exit hub diameter", exit * d.HubRatio, "m"),
            new("Wheel speed", speed, "rev/s"), new("Wheel torque", c.ExpanderW / (2 * Math.PI * speed), "N·m"),
            new("Delivery pressure", c.OutletPa - request.FuelLossPa, "Pa")
        };
        if (search)
        {
            rows.Add(new("Minimum radial ratio", d.MinRadialRatio!.Value, "1", "Limit"));
            rows.Add(new("Minimum exit tip ratio", d.MinExitTipRatio!.Value, "1", "Limit"));
            rows.Add(new("Inlet trials", trials, "1"));
        }
        var failures = new List<string>();
        double? gapRatio = d.ClearanceM / height;
        if (d.ClearanceM.HasValue != d.MaxClearanceRatio.HasValue || d.MaxClearanceRatio >= 1)
            throw new ArgumentException("Supply running clearance and maximum gap/height together, with ratio below one.");

        void Limit(string label, double? limit, string unit, bool violated)
        {
            if (limit is not double value) return;
            if (!(value > 0 && double.IsFinite(value)))
                throw new ArgumentException(label + " must be positive and finite.");
            rows.Add(new(label, value, unit, "Limit"));
            if (violated) failures.Add(label);
        }
        Limit("Maximum wheel speed", d.MaxWheelRevS, "rev/s", speed > d.MaxWheelRevS);
        Limit("Minimum wheel diameter", d.MinWheelM, "m", diameter < d.MinWheelM);
        Limit("Minimum blade height", d.MinBladeM, "m", height < d.MinBladeM);
        Limit("Maximum gap / height", d.MaxClearanceRatio, "1", gapRatio > d.MaxClearanceRatio);
        bool wheelRejected = failures.Count > 0;
        Limit("Maximum direct generator speed", d.MaxGeneratorRevS, "rev/s", speed > d.MaxGeneratorRevS);
        if (d.ClearanceM is double gap)
        {
            if (!(gap > 0 && double.IsFinite(gap)))
                throw new ArgumentException("Running clearance must be positive and finite.");
            rows.Add(new("Running clearance", gap, "m", "Assumption"));
            rows.Add(new("Gap / height", gap / height, "1"));
        }

        // At fixed inlet triangle U = pi D n and D b is constant by continuity.
        // Necessary bounds only. Changing D also changes exit relative Mach.
        double minD = Math.Max(d.MinWheelM ?? 0, u / (Math.PI *
            Math.Min(d.MaxWheelRevS ?? double.PositiveInfinity, d.MaxGeneratorRevS ?? double.PositiveInfinity)));
        double minHeight = Math.Max(d.MinBladeM ?? 0, (d.ClearanceM / d.MaxClearanceRatio) ?? 0);
        if (minD > 0) rows.Add(new("Required minimum inlet diameter", minD, "m"));
        if (minHeight > 0)
        {
            double maxD = diameter * height / minHeight;
            rows.Add(new("Maximum diameter from blade height", maxD, "m"));
            if (failures.Count > 0 && (maxD < minD || maxD <= exit))
                failures.Add("no diameter satisfies these limits at fixed inlet velocities and exit diameter");
        }
        if (!wheelRejected)
        {
            rows.Add(new("Shaft output", c.ExpanderW, "W"));
            rows.Add(new("Wheel / synchronous speed", speed / synchronous, "1"));
            rows.Add(new("Geared generator output", c.ElectricW * d.GearEfficiency, "W"));
            if (failures.Count == 0)
            {
                rows.Add(new("Direct generator output", c.ElectricW, "W"));
                rows.Add(new("Required electrical rating", c.ElectricW * (1 + request.DriverMargin), "W"));
            }
        }
        bool complete = d.MaxWheelRevS.HasValue && d.MaxGeneratorRevS.HasValue &&
            d.MinWheelM.HasValue && d.MinBladeM.HasValue && gapRatio.HasValue;
        string status = failures.Count > 0
            ? "Rejected " + (wheelRejected ? "wheel" : "direct coupling") + ". " + string.Join(", ", failures) + "."
            : complete ? "Within supplied limits." : "Unverified. Missing wheel, clearance or direct drive limits.";
        if (search) status += failures.Count > 0
            ? " No passing sample at this diameter."
            : " First passing sample at minimum diameter. Fixed case C efficiency. Recheck losses and incidence.";
        return new(name, rows, status + " Case C. Geared drive is unverified. Gross outputs exclude electronics.")
            { RequiresReview = !complete || failures.Count > 0 };
    }
}
