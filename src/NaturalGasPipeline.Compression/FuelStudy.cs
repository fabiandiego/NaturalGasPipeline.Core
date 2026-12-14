using NaturalGasPipeline.Thermodynamics;
using static NaturalGasPipeline.Compression.FuelRecoverySettings;

namespace NaturalGasPipeline.Compression;

/// <summary>Steady dry fuel, SI. Absolute Pa, K, W, m², U in W/(m² K).
/// LossPa is common downstream resistance. BackPressurePa is added on the hot side
/// only when a recovery unit is installed. Efficiencies are fractions.</summary>
public sealed record FuelStudySettings(double ShaftW, double InletPa, double InletK,
    double DeliveryPa, double TargetK)
{
    public double AreaM2 { get; init; } = 1.5;
    public double U { get; init; } = 40;
    public double LossPa { get; init; } = 200000;
    public double StackMinimumK { get; init; } = 420;
    public double IsentropicEfficiency { get; init; } = .8;
    public double MechanicalEfficiency { get; init; } = .96;
    public double GeneratorEfficiency { get; init; } = .95;
    public double BackPressurePa { get; init; } = 1000;
    public double DewMarginK { get; init; } = 3;
    public double MaxPreheatK { get; init; } = 390;
    public double? MeasuredLhvJPerKg { get; init; }
    public double? FixedEfficiency { get; init; }
    public double ExhaustK { get; init; } = 700;
    public double ExhaustCapacityWPerK { get; init; } = 5000;
    public BraytonCycle Cycle { get; init; } = new();
    public double ReferenceK { get; init; } = 298.15;
    public FuelObjective Objective { get; init; } = FuelObjective.NetInput;
    public double ElectricityPerJ { get; init; }
    public double FuelPerJ { get; init; }
    public double HeatPerJ { get; init; }

    internal void Validate()
    {
        new FuelExchanger(U, AreaM2, LossPa).Validate();
        foreach (double x in new[] { ShaftW, InletPa, InletK, DeliveryPa, TargetK, StackMinimumK,
                     MaxPreheatK, ReferenceK, MeasuredLhvJPerKg ?? 1, ExhaustK, ExhaustCapacityWPerK })
            if (!double.IsFinite(x) || x <= 0) throw new ArgumentException("Expected positive finite SI inputs.");
        foreach (double x in new[] { IsentropicEfficiency, MechanicalEfficiency, GeneratorEfficiency, FixedEfficiency ?? 1 })
            if (!(x > 0 && x <= 1)) throw new ArgumentException("Efficiency outside (0,1].");
        foreach (double x in new[] { BackPressurePa, DewMarginK, ElectricityPerJ, FuelPerJ, HeatPerJ })
            if (!double.IsFinite(x) || x < 0) throw new ArgumentException("Negative or nonfinite loss, margin or price.");
        if (Objective == FuelObjective.Cost && FuelPerJ == 0)
            throw new ArgumentException("Specify fuel price per J for cost optimization.");
        if (InletPa < DeliveryPa + LossPa || MaxPreheatK < InletK || StackMinimumK < TargetK ||
            Cycle is null || !Enum.IsDefined(typeof(FuelObjective), Objective))
            throw new ArgumentException("Check pressure budget, temperature bounds, objective and cycle.");
    }
}

public enum FuelObjective { NetInput, Electricity, Fuel, ExternalHeat, Efficiency, PressureExergyLoss, Cost }

/// <summary>Dry AGA8 state in flow order, absolute Pa, K, J/(kg K) and J/kg.</summary>
public sealed record FuelStatePoint(string Location, double PressurePa, double TemperatureK,
    double EntropyJPerKgK, double EnthalpyJPerKg);

/// <summary>SI design point. Error excludes a case from ranking. Fixed efficiency
/// has no cycle air/exhaust mass or cycle closure. Exergy loss covers the regulator
/// or expander only. Net input charges trim at its thermal duty.</summary>
public sealed record FuelAlternative(string Name, string? Error = null)
{
    public IReadOnlyList<FuelStatePoint> Path { get; init; } = Array.Empty<FuelStatePoint>();
    public double FuelKgS { get; init; }
    public double AirKgS { get; init; }
    public double ExhaustKgS { get; init; }
    public double ExhaustK { get; init; }
    public double StackK { get; init; }
    public double OutletPa { get; init; }
    public double OutletK { get; init; }
    public double PreheatK { get; init; }
    public double ExpanderW { get; init; }
    public double ElectricW { get; init; }
    public double RecoveredW { get; init; }
    public double PreheatW { get; init; }
    public double TrimW { get; init; }
    public double NetInputW { get; init; }
    public double HeatResidualW { get; init; }
    public double CycleResidualW { get; init; }
    public double MassResidualKgS { get; init; }
    public double AreaM2 { get; init; }
    public double PreheatAreaM2 { get; init; }
    public double Co2KgS { get; init; }
    public double Efficiency { get; init; }
    public double ExergyLossW { get; init; }
    public double? DewPointK { get; init; }
    public bool OutsideNormalRange { get; init; }
}

public sealed record FuelComparison(FuelProperties Properties, double LhvJPerKg, IReadOnlyList<FuelAlternative> Cases)
{
    /// <summary>Lowest dry expander inlet K within the specified preheat range,
    /// before checking heat availability. Null when no feasible path was found.</summary>
    public double? MinimumPreheatK { get; init; }
}

/// <summary>Compare steady dry-gas conditioning paths at equal shaft demand and fuel delivery state.</summary>
public static class FuelStudy
{
    /// <summary>SI inputs. The prescribed delivery enthalpy permits direct cycle closure.
    /// Exhaust goes first to the upstream heater then to the downstream heater.
    /// F searches area allocations in steps of 10% including both endpoints.</summary>
    public static FuelComparison Compare(GasMixture gas, FuelStudySettings settings)
    {
        if (gas is null || settings is null) throw new ArgumentNullException(gas is null ? nameof(gas) : nameof(settings));
        settings.Validate();
        var properties = FuelProperties.Calculate(gas);
        var study = new Study(gas, settings, properties);
        var rows = new List<FuelAlternative>
        {
            study.Run("A · Valve", false, 0, false),
            study.Run("B · Expander", true, 0, false),
            study.Run("C · Reheat", true, 0, true),
            study.Run("D · Preheat", true, 1, true),
            study.Run("E · Split", true, .5, true)
        };
        var options = rows.ToList();
        if (settings.AreaM2 > 0)
            for (int i = 1; i < 10; i++)
                if (i != 5) options.Add(study.Run($"Split {10*i}% upstream", true, i / 10d, true));

        double Score(FuelAlternative a) => settings.Objective switch
        {
            FuelObjective.Electricity => -a.ElectricW,
            FuelObjective.Fuel => a.FuelKgS,
            FuelObjective.ExternalHeat => a.TrimW,
            FuelObjective.Efficiency => -a.Efficiency,
            FuelObjective.PressureExergyLoss => a.ExergyLossW,
            FuelObjective.Cost => a.FuelKgS * study.Lhv * settings.FuelPerJ +
                a.TrimW * settings.HeatPerJ - a.ElectricW * settings.ElectricityPerJ,
            _ => a.NetInputW
        };
        var best = options.Where(a => a.Error == null).OrderBy(Score).ThenBy(a => a.NetInputW).FirstOrDefault();
        rows.Add(best == null ? new FuelAlternative("F", "No feasible configuration.")
            : best with { Name = "F · " + best.Name });
        return new FuelComparison(properties, study.Lhv, rows.AsReadOnly()) { MinimumPreheatK = study.MinimumPreheat() };
    }

    private sealed class Study
    {
        private readonly FuelStudySettings s;
        private readonly FuelProperties properties;
        private readonly Aga8DetailModel model;
        private readonly PhaseEquilibrium phases;
        private readonly double outletPa;
        private readonly Dictionary<double, double?> dew = new();
        private readonly Dictionary<(double, double), double> vapor = new();
        public double Lhv => s.MeasuredLhvJPerKg ?? properties.LhvJPerKg;

        public Study(GasMixture gas, FuelStudySettings settings, FuelProperties props)
        {
            s = settings;
            properties = props;
            outletPa = s.DeliveryPa + s.LossPa;
            model = new Aga8DetailModel(gas);
            phases = new PhaseEquilibrium(gas);
        }

        /// <summary>Dry fuel check at absolute Pa and K. A missing dew branch is
        /// never interpreted as a known positive margin.</summary>
        private void Dry(double p, double t)
        {
            double Quality(double k)
            {
                if (!vapor.TryGetValue((p,k), out double value))
                    vapor[(p,k)] = value = phases.Flash(p,k).VaporFraction;
                return value;
            }
            if (!(t > s.DewMarginK && Quality(t) >= 1 - 1e-10 && Quality(t - s.DewMarginK) >= 1 - 1e-10))
                throw new InvalidOperationException($"Wet fuel or insufficient dew margin at {p/1e6:F3} MPa(a), {t:F2} K.");
        }

        /// <summary>Molar work J/mol and ideal discharge K for expansion to absolute Pa.</summary>
        (double drop, double idealK) Expansion(double t, double p, bool expand)
        {
            if (!expand || p == s.InletPa) return (0, t);
            var a = State(model, t, s.InletPa);
            double ideal = Solve(model, p, a.Entropy, t, true);
            double dh = s.IsentropicEfficiency * (a.Enthalpy - State(model, ideal, p).Enthalpy);
            if (dh < 0) throw new InvalidOperationException("Negative expansion work.");
            return (dh, ideal);
        }

        /// <summary>Minimum upstream K for a dry expander path, including the
        /// downstream pressure loss. Bracket from an already feasible hot state.</summary>
        public double? MinimumPreheat()
        {
            if (!vapor.TryGetValue((s.InletPa, s.InletK), out var quality) || quality < 1 - 1e-10)
                return null;
            bool Feasible(double t)
            {
                try
                {
                    Dry(s.InletPa, s.InletK);
                    Dry(s.InletPa, t);
                    double h = State(model, t, s.InletPa).Enthalpy;
                    for (int i = 1; i <= 4; i++)
                    {
                        double p = s.InletPa + (outletPa - s.InletPa) * i / 4;
                        var step = Expansion(t, p, true);
                        double k = Solve(model, p, h - step.drop, step.idealK, false);
                        Dry(p, k);
                        if (i == 4) Dry(s.DeliveryPa, Solve(model, s.DeliveryPa, h - step.drop, k, false));
                    }
                    return true;
                }
                catch (Exception e) when (e is InvalidOperationException or ArgumentException or ArithmeticException or NotSupportedException)
                {
                    return false;
                }
            }
            double lo = s.InletK, hi = s.MaxPreheatK;
            if (Feasible(lo)) return lo;
            if (!Feasible(hi)) return null;
            for (int i = 0; i < 50 && hi - lo > .0001; i++)
            {
                double mid = (hi + lo) / 2;
                if (Feasible(mid)) hi = mid;
                else lo = mid;
            }
            return hi;
        }

        /// <summary>Size a controlled recovery train with fixed installed area split (fraction upstream).</summary>
        public FuelAlternative Run(string name, bool expand, double split, bool recovery)
        {
            try { return Point(name, expand, split, recovery && s.AreaM2 > 0); }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException or ArithmeticException or NotSupportedException)
            {
                return new FuelAlternative(name, e.Message);
            }
        }

        /// <summary>Evaluate one steady package in SI. Thermal duty uses molar AGA8 enthalpy in J/mol.</summary>
        private FuelAlternative Point(string name, bool expand, double split, bool recovery)
        {
            Dry(s.InletPa, s.InletK);
            Dry(s.DeliveryPa, s.TargetK);
            var supply = State(model, s.InletK, s.InletPa);
            var target = State(model, s.TargetK, s.DeliveryPa);
            double molPerKg = 1000 / supply.MolarMassGramsPerMole;
            if (s.FixedEfficiency == null && s.DeliveryPa <= s.Cycle.AmbientPa * s.Cycle.PressureRatio * (1 - s.Cycle.CombustorLossFraction))
                throw new InvalidOperationException("Fuel delivery must exceed combustor pressure.");
            double sensible = (target.Enthalpy - State(model, 298.15, 101325).Enthalpy) * molPerKg;
            var cycle = s.FixedEfficiency.HasValue ? null : s.Cycle.Solve(s.ShaftW, Lhv,
                properties.AirKgPerKg, sensible, recovery ? s.BackPressurePa : 0);
            double fuel = cycle?.FuelKgS ?? s.ShaftW / (s.FixedEfficiency!.Value * Lhv);
            double flow = fuel * molPerKg;
            double hot = cycle?.ExhaustK ?? s.ExhaustK;
            if (recovery && hot < s.StackMinimumK)
                throw new InvalidOperationException("Exhaust below specified stack minimum.");
            double capacity = cycle?.ExhaustCapacityWPerK ?? s.ExhaustCapacityWPerK;
            double area = recovery ? s.AreaM2 : 0;
            double available = recovery ? Math.Min(Math.Max(0, capacity * (hot - s.StackMinimumK)),
                Math.Max(0, fuel * Lhv - s.ShaftW)) : 0;
            double exhaust = hot;

            // Limit upstream heating to avoid requiring a cooler after expansion.
            double limit = Math.Min(s.MaxPreheatK, s.StackMinimumK);
            double After(double t) => State(model, t, s.InletPa).Enthalpy - Expansion(t, outletPa, expand).drop;
            if (split * area <= 0 || limit <= s.InletK) limit = s.InletK;
            else if (After(limit) > target.Enthalpy)
            {
                double lo = s.InletK;
                for (int i = 0; i < 40; i++)
                {
                    double mid = (lo + limit) / 2;
                    if (After(mid) <= target.Enthalpy) lo = mid;
                    else limit = mid;
                }
                limit = lo;
            }

            (double q, double k) Heat(double p, double t, double h, double end, double surface)
            {
                double demand = flow * (State(model,end,p).Enthalpy - h);
                if (demand < -1e-5) throw new InvalidOperationException("Delivery target requires a cooler.");
                if (demand <= 0 || surface <= 0 || available <= 0) return (0, t);
                var hx = new FuelRecoverySettings(s.InletPa, p, t, s.IsentropicEfficiency,
                    s.MechanicalEfficiency, end, exhaust, s.StackMinimumK, capacity);
                var result = hx.RateHeater(new FuelExchanger(s.U, surface, 0), model, p, t, h, flow,
                    demand, Math.Min(available, demand));
                available -= result.Watts;
                exhaust -= result.Watts / capacity;
                return (result.Watts, result.Duty.HeaterOutletTemperatureK);
            }

            var pre = Heat(s.InletPa, s.InletK, supply.Enthalpy, limit, area * split);
            var inlet = State(model, pre.k, s.InletPa);
            var (work, idealK) = Expansion(pre.k, outletPa, expand);
            double outletH = inlet.Enthalpy - work;
            double outletK = Solve(model, outletPa, outletH, idealK, false);
            var path = new List<FuelStatePoint>();
            void Record(string name, double p, double t)
            {
                Dry(p, t);
                var state = State(model, t, p);
                path.Add(new FuelStatePoint(name, p, t, state.Entropy * molPerKg, state.Enthalpy * molPerKg));
            }
            Record("Supply", s.InletPa, s.InletK);
            Record("Preheat", s.InletPa, pre.k);
            for (int i = 1; i < 4; i++)
            {
                double p = s.InletPa + (outletPa - s.InletPa) * i / 4;
                var step = Expansion(pre.k, p, expand);
                Record("Expansion", p, Solve(model, p, inlet.Enthalpy - step.drop, step.idealK, false));
            }
            Record("Discharge", outletPa, outletK);
            if (!dew.TryGetValue(outletPa, out double? dewK)) dew[outletPa] = dewK = phases.DewPointK(outletPa);
            if (outletK < dewK + s.DewMarginK) throw new InvalidOperationException("Insufficient discharge dew margin.");
            double cold = Solve(model, s.DeliveryPa, outletH, outletK, false);
            Record("Pressure loss", s.DeliveryPa, cold);
            var post = Heat(s.DeliveryPa, cold, outletH, s.TargetK, area * (1 - split));
            Record("Reheat", s.DeliveryPa, post.k);
            Record("Delivery", s.DeliveryPa, s.TargetK);
            double trim = Math.Max(0, flow * (target.Enthalpy - outletH) - post.q);
            double shaft = flow * work * s.MechanicalEfficiency;
            double electric = shaft * s.GeneratorEfficiency;
            double input = fuel * Lhv + trim;
            double residual = flow * (target.Enthalpy - supply.Enthalpy + work) -
                (capacity * (hot - exhaust) + trim);
            double loss = flow * (work + s.ReferenceK * (State(model, outletK, outletPa).Entropy - inlet.Entropy)) - shaft;
            if (!double.IsFinite(input + residual + loss + electric) || loss < -1e-4 ||
                Math.Abs(residual) > 1e-6 * Math.Max(1, trim + pre.q + post.q))
                throw new InvalidOperationException("Fuel energy or exergy balance failed.");
            bool outside = !model.CompositionWithinNormalRange(out _) ||
                s.InletPa > Aga8DetailModel.NormalRangeMaximumPressurePascals ||
                new[] { s.InletK, pre.k, idealK, outletK, cold, s.TargetK }.Any(t =>
                    t < Aga8DetailModel.NormalRangeMinimumTemperatureKelvins ||
                    t > Aga8DetailModel.NormalRangeMaximumTemperatureKelvins);
            return new FuelAlternative(name)
            {
                Path = path.AsReadOnly(), FuelKgS = fuel, AirKgS = cycle?.AirKgS ?? double.NaN, ExhaustKgS = cycle?.ExhaustKgS ?? double.NaN,
                ExhaustK = hot, StackK = exhaust, OutletPa = outletPa, OutletK = outletK, DewPointK = dewK,
                PreheatK = pre.k, PreheatW = pre.q, RecoveredW = pre.q + post.q, TrimW = trim,
                ExpanderW = shaft, ElectricW = electric, NetInputW = input - electric, Efficiency = (s.ShaftW + electric) / input,
                HeatResidualW = residual, MassResidualKgS = cycle == null ? double.NaN : cycle.AirKgS + fuel - cycle.ExhaustKgS,
                CycleResidualW = cycle?.EnergyResidualW ?? double.NaN, Co2KgS = fuel * properties.Co2KgPerKg,
                AreaM2 = area, PreheatAreaM2 = area * split, ExergyLossW = Math.Max(0,loss), OutsideNormalRange = outside
            };
        }
    }
}
