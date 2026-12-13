using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression;

/// <summary>
/// Steady adiabatic fuel expansion followed by indirect, isobaric heating.
/// Pressures in Pa absolute, temperatures in K, efficiencies in (0,1].
/// Exhaust capacity rate is mass flow times mean specific heat (W/K) at
/// this duty. The stack floor must be at least the fuel delivery target.
/// Assumes dry single-phase gas throughout. No phase or hydrate prediction.
/// </summary>
public sealed record FuelRecoverySettings(
    double InletPressurePa, double OutletPressurePa, double InletTemperatureK,
    double IsentropicEfficiency, double MechanicalEfficiency, double TargetTemperatureK,
    double ExhaustTemperatureK, double MinimumStackTemperatureK, double ExhaustCapacityRateWPerK)
{
    /// <summary>Balance a gas driver (W, kg/s) with exported shaft work and heat rates in W.</summary>
    internal FuelRecoveryDuty Calculate(DriverDuty driver, double shaftW, GasMixture fuel)
    {
        Validate();
        if (fuel is null) throw new ArgumentNullException(nameof(fuel));
        fuel.ValidateComposition();
        var model = new Aga8DetailModel(fuel);
        var inlet = State(model, InletTemperatureK, InletPressurePa);
        double idealK = InletTemperatureK;
        double outletK = InletTemperatureK;
        double drop = 0;
        if (OutletPressurePa < InletPressurePa)
        {
            idealK = Solve(model, inlet.Entropy, InletTemperatureK, entropy: true);
            double idealH = State(model, idealK, OutletPressurePa).Enthalpy;
            drop = IsentropicEfficiency * (inlet.Enthalpy - idealH);
            if (drop < 0) throw new InvalidOperationException("Negative expansion work. Check fuel states.");
            outletK = Solve(model, inlet.Enthalpy - drop, idealK, entropy: false);
        }

        if (TargetTemperatureK < outletK - 1e-7)
            throw new ArgumentException("Fuel target below expander outlet requires cooling.");
        double targetH = State(model, TargetTemperatureK, OutletPressurePa).Enthalpy;
        double molPerS = driver.FuelMassFlow.KilogramsPerSecond * 1000 / inlet.MolarMassGramsPerMole;
        double exported = molPerS * drop * MechanicalEfficiency;
        double demand = molPerS * Math.Max(0, targetH - (inlet.Enthalpy - drop));
        double input = (double)driver.InputPower.Watts;
        double available = ExhaustCapacityRateWPerK * (ExhaustTemperatureK - MinimumStackTemperatureK);
        // Never credit more heat than the stack permits or the turbine rejects.
        double recovered = Math.Min(demand, Math.Min(available, Math.Max(0, input - shaftW)));
        double trim = demand - recovered;
        double stack = ExhaustCapacityRateWPerK == 0 ? ExhaustTemperatureK :
            ExhaustTemperatureK - recovered / ExhaustCapacityRateWPerK;
        double useful = shaftW + exported;
        if (!double.IsFinite(useful) || !double.IsFinite(input + demand) || !double.IsFinite(stack))
            throw new OverflowException("Fuel recovery exceeds the supported numerical range.");

        bool outside = !model.CompositionWithinNormalRange(out _) ||
            InletPressurePa > Aga8DetailModel.NormalRangeMaximumPressurePascals ||
            new[] { InletTemperatureK, idealK, outletK, TargetTemperatureK }.Any(t =>
                t < Aga8DetailModel.NormalRangeMinimumTemperatureKelvins ||
                t > Aga8DetailModel.NormalRangeMaximumTemperatureKelvins);
        return new FuelRecoveryDuty(driver, outletK, exported, recovered, trim, stack,
            input == 0 ? 0 : useful / (input + trim),
            input == 0 ? 0 : useful / (input + demand), outside);
    }

    /// <summary>
    /// Invert AGA8 entropy (J/mol/K) or enthalpy (J/mol) at fixed outlet pressure.
    /// Newton slopes are Cp/T or Cp. Limit each temperature step to 5% to follow
    /// the stable gas branch. Return K only on convergence.
    /// </summary>
    private double Solve(Aga8DetailModel model, double target, double t, bool entropy)
    {
        for (int i = 0; i < 80; i++)
        {
            var state = State(model, t, OutletPressurePa);
            double step = entropy ? (target - state.Entropy) * t / state.Cp :
                (target - state.Enthalpy) / state.Cp;
            if (Math.Abs(step) <= 1e-9) return t;
            t += Math.Clamp(step, -0.05 * t, 0.05 * t);
        }
        throw new InvalidOperationException("AGA8 expander outlet temperature did not converge.");
    }

    /// <summary>Stable gas state at K and Pa absolute. AGA8 uses kPa and molar SI properties.</summary>
    private static Aga8Properties State(Aga8DetailModel model, double t, double p)
    {
        var state = model.Properties(t, p / 1000);
        if (!(state.DPdD > 0 && state.Cp > 0 && state.Cv > 0 && state.DensityMolPerLitre > 0)
            || !double.IsFinite(state.Cp) || !double.IsFinite(state.Entropy) || !double.IsFinite(state.Enthalpy))
            throw new InvalidOperationException("Invalid AGA8 fuel state. Check single-phase operation.");
        return state;
    }

    private void Validate()
    {
        static void Positive(double value, string name)
        {
            if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(name);
        }
        Positive(InletPressurePa, nameof(InletPressurePa));
        Positive(OutletPressurePa, nameof(OutletPressurePa));
        Positive(InletTemperatureK, nameof(InletTemperatureK));
        Positive(TargetTemperatureK, nameof(TargetTemperatureK));
        Positive(ExhaustTemperatureK, nameof(ExhaustTemperatureK));
        Positive(MinimumStackTemperatureK, nameof(MinimumStackTemperatureK));
        Positive(IsentropicEfficiency, nameof(IsentropicEfficiency));
        Positive(MechanicalEfficiency, nameof(MechanicalEfficiency));
        if (OutletPressurePa > InletPressurePa)
            throw new ArgumentException("Fuel outlet pressure exceeds inlet pressure.");
        if (IsentropicEfficiency > 1 || MechanicalEfficiency > 1)
            throw new ArgumentException("Expander efficiencies must not exceed one.");
        if (MinimumStackTemperatureK < TargetTemperatureK || ExhaustTemperatureK < MinimumStackTemperatureK)
            throw new ArgumentException("Require exhaust temperature >= minimum stack temperature >= fuel target.");
        if (!double.IsFinite(ExhaustCapacityRateWPerK) || ExhaustCapacityRateWPerK < 0)
            throw new ArgumentOutOfRangeException(nameof(ExhaustCapacityRateWPerK));
    }
}

/// <summary>
/// Steady fuel train. Outlet is before heating. Temperatures in K and powers in W.
/// Useful efficiency is combined shaft output divided by LHV input plus external
/// heating duty. Baseline uses the same expander with all heat supplied externally.
/// Both fractions are reported as zero when off. Check fuel pressure energy separately
/// when comparing stations with different supplies. OutsideNormalRange flags AGA8 extrapolation.
/// </summary>
public sealed record FuelRecoveryDuty(DriverDuty Driver, double OutletTemperatureK, double ExpanderPowerW,
    double RecoveredHeatW, double ExternalHeatW, double StackTemperatureK, double UsefulEfficiency,
    double BaselineEfficiency, bool OutsideNormalRange);
