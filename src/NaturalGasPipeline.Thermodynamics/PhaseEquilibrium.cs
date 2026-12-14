using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Numerics;
using UnitsNet;

namespace NaturalGasPipeline.Thermodynamics;

/// <summary>Absolute Pa, K, vapor fractions (mol/mol and kg/kg). Phase mole fractions follow
/// positive feed entries in order. An absent phase has an empty composition.</summary>
public sealed record PhaseFlash(double PressurePa, double TemperatureK, double VaporFraction,
    double VaporMassFraction, IReadOnlyList<double> LiquidComposition, IReadOnlyList<double> VaporComposition);

/// <summary>Dry hydrocarbon VLE screening, PR76, constant binary interactions (unspecified pairs zero).
/// Two Wilson-seeded stability trials. No water, solids, LLE or critical-region guarantee.</summary>
public sealed class PhaseEquilibrium
{
    private const double R = PhysicalConstants.MolarGasConstant;
    private readonly GasComponent[] components;
    private readonly double[] feed;
    private readonly double[,] interaction;
    /// <summary>Specific enthalpy J/kg and entropy J/(kg K) relative to ideal feed at 298.15 K,
    /// 101325 Pa. Ideal Cp in J/(kg K) must be supplied as a constant for this temperature interval.
    /// PR departures and ideal entropy of separation included. Use only with the same model for inversion.</summary>
    public (double EnthalpyJPerKg, double EntropyJPerKgK) Caloric(double pressurePa, double temperatureK, double idealCpJPerKgK)
        => Properties(Flash(pressurePa, temperatureK), idealCpJPerKgK);

    private (double H, double S) Properties(PhaseFlash state, double cp)
    {
        double p = state.PressurePa, t = state.TemperatureK;
        double r = R / components.Sum(c => c.MoleFraction * c.MolarMass.KilogramsPerMole);
        if (!(cp > r && double.IsFinite(cp))) throw new ArgumentOutOfRangeException(nameof(cp));
        var eos = new Isotherm(this, p, t);
        double h = cp * (t - 298.15);
        double s = cp * Math.Log(t / 298.15) - r * Math.Log(p / 101325);
        void Add(IReadOnlyList<double> x, double fraction, bool vapor)
        {
            if (fraction == 0) return;
            var phase = eos.Phase(x.ToArray(), vapor);
            double separation = 0;
            for (int i = 0; i < feed.Length; i++)
                if (x[i] > 0) separation += x[i] * Math.Log(x[i] / feed[i]);
            h += fraction * r * t * phase.H;
            s += fraction * r * (phase.S - separation);
        }
        Add(state.LiquidComposition, 1 - state.VaporFraction, false);
        Add(state.VaporComposition, state.VaporFraction, true);
        return (h, s);
    }

    /// <summary>PR flash at absolute Pa and J/kg on Caloric basis with constant ideal Cp J/(kg K).
    /// Supply a valid single- or two-phase temperature bracket in K.</summary>
    public PhaseFlash FlashPH(double pressurePa, double enthalpyJPerKg, double idealCpJPerKgK,
        double lowerK, double upperK)
        => Invert(pressurePa, enthalpyJPerKg, idealCpJPerKgK, lowerK, upperK, false);

    /// <summary>PR flash at absolute Pa and J/(kg K) on Caloric basis with constant ideal Cp J/(kg K).
    /// Supply a valid single- or two-phase temperature bracket in K.</summary>
    public PhaseFlash FlashPS(double pressurePa, double entropyJPerKgK, double idealCpJPerKgK,
        double lowerK, double upperK)
        => Invert(pressurePa, entropyJPerKgK, idealCpJPerKgK, lowerK, upperK, true);

    private PhaseFlash Invert(double p, double target, double cp, double lo, double hi, bool entropy)
    {
        double Error(PhaseFlash state)
        {
            var values = Properties(state, cp);
            return (entropy ? values.S : values.H) - target;
        }
        double tolerance = entropy ? 1e-5 : 1e-3;
        var left = Flash(p, lo);
        var right = Flash(p, hi);
        if (!(lo < hi && Error(left) <= 0 && Error(right) >= 0))
            throw new ArgumentException("Caloric target must be bracketed by the given temperatures.");
        for (int i = 0; i < 55; i++)
        {
            double mid = (lo + hi) / 2;
            var state = Flash(p, mid);
            double error = Error(state);
            if (Math.Abs(error) <= tolerance) return state;
            if (error < 0) { lo = mid; left = state; }
            else { hi = mid; right = state; }
        }
        if (feed.Length == 1 && left.VaporFraction == 0 && right.VaporFraction == 1 &&
            p < components[0].CriticalPressure.Pascals)
        {
            double fraction = -Error(left) / (Error(right) - Error(left));
            var split = new PhaseFlash(p, lo, fraction, fraction, left.LiquidComposition, right.VaporComposition);
            if (Math.Abs(Error(split)) <= tolerance) return split;
        }
        throw new InvalidOperationException("PR caloric inversion failed to meet residual tolerance.");
    }


    public PhaseEquilibrium(GasMixture gas, BinaryInteractionDatabase? interactions = null)
    {
        if (gas is null) throw new ArgumentNullException(nameof(gas));
        gas.ValidateComposition();
        double total = gas.TotalMoleFraction();
        if (!double.IsFinite(total)) throw new ArgumentException("Invalid composition.");
        components = gas.Components.Where(c => c.MoleFraction > 0).Select(c => new GasComponent
        {
            Name = c.Name, CriticalPressure = c.CriticalPressure, CriticalTemperature = c.CriticalTemperature,
            AcentricFactor = c.AcentricFactor, MolarMass = c.MolarMass, MoleFraction = c.MoleFraction / total
        }).ToArray();
        feed = components.Select(c => c.MoleFraction).ToArray();
        interaction = new double[feed.Length, feed.Length];
        for (int i = 0; i < feed.Length; i++)
        {
            var c = components[i];
            if (c.Name.Equals("Water", StringComparison.OrdinalIgnoreCase) ||
                !double.IsFinite(c.CriticalPressure.Pascals + c.CriticalTemperature.Kelvins +
                    c.MolarMass.KilogramsPerMole + c.AcentricFactor))
                throw new ArgumentException("PR screening requires dry gas and finite component data.");
            for (int j = 0; j < feed.Length; j++)
                interaction[i,j] = interactions?.Get(c.Name, components[j].Name) ?? 0;
        }
    }

    /// <summary>Isothermal flash at absolute Pa and K. A single supercritical gas counts as vapor.</summary>
    public PhaseFlash Flash(double pressurePa, double temperatureK)
    {
        if (!(pressurePa > 0 && temperatureK > 0 && double.IsFinite(pressurePa + temperatureK)))
            throw new ArgumentOutOfRangeException(nameof(pressurePa), "Require positive finite absolute Pa and K.");
        int n = feed.Length;
        var eos = new Isotherm(this, pressurePa, temperatureK);
        var reference = eos.Phase(feed, null);
        var logK = components.Select(c => Math.Log(c.CriticalPressure.Pascals / pressurePa)
            + 5.373 * (1 + c.AcentricFactor) * (1 - c.CriticalTemperature.Kelvins / temperatureK)).ToArray();
        var trial = new double[n];

        // Michelsen's unnormalised trial mole numbers. A negative tangent-plane
        // distance proves instability even before the stationary point converges.
        bool Unstable(bool vapor)
        {
            for (int i = 0; i < n; i++)
                trial[i] = feed[i] * Math.Exp(vapor ? logK[i] : -logK[i]);
            for (int iter = 0; iter < 240; iter++)
            {
                double sum = trial.Sum();
                for (int i = 0; i < n; i++) trial[i] /= sum;
                var phase = eos.Phase(trial, vapor);
                double distance = 0, error = 0;
                for (int i = 0; i < n; i++)
                {
                    double diff = reference.LogPhi[i] - phase.LogPhi[i];
                    distance += trial[i] * (Math.Log(trial[i] / feed[i]) - diff);
                    double next = feed[i] * Math.Exp(diff);
                    error = Math.Max(error, Math.Abs(next - trial[i] * sum));
                    trial[i] = next;
                }
                if (distance < -1e-10)
                {
                    for (int i = 0; i < n; i++)
                        logK[i] = (vapor ? 1 : -1) * Math.Log(trial[i] / feed[i]);
                    return true;
                }
                if (error < 1e-10) return false;
            }
            throw new InvalidOperationException("PR stability trial failed to converge.");
        }

        if (n == 1 || (!Unstable(false) && !Unstable(true)))
        {
            var z = (double[])feed.Clone();
            var empty = Array.Empty<double>();
            return reference.Vapor ? new(pressurePa, temperatureK, 1, 1, empty, z)
                : new(pressurePa, temperatureK, 0, 0, z, empty);
        }

        var x = new double[n];
        var y = new double[n];
        var k = new double[n];
        double RachfordRice(double v)
        {
            double sum = 0;
            for (int i = 0; i < n; i++)
                sum += feed[i] * (k[i] - 1) / ((1 - v) + v * k[i]);
            return sum;
        }
        for (int iter = 0; iter < 300; iter++)
        {
            for (int i = 0; i < n; i++) k[i] = Math.Exp(logK[i]);
            double lo = 0, hi = 1;
            if (RachfordRice(0) <= 0) hi = 0;
            else if (RachfordRice(1) >= 0) lo = 1;
            else for (int j = 0; j < 52; j++)
            {
                double mid = (lo + hi) / 2;
                if (RachfordRice(mid) > 0) lo = mid;
                else hi = mid;
            }
            double beta = (lo + hi) / 2;
            for (int i = 0; i < n; i++)
            {
                x[i] = feed[i] / ((1 - beta) + beta * k[i]);
                y[i] = k[i] * x[i];
            }
            double sx = x.Sum(), sy = y.Sum();
            for (int i = 0; i < n; i++) { x[i] /= sx; y[i] /= sy; }
            var liquid = eos.Phase(x, false);
            var vapor = eos.Phase(y, true);
            double error = 0, mw = 0, mwV = 0;
            for (int i = 0; i < n; i++)
            {
                double next = liquid.LogPhi[i] - vapor.LogPhi[i];
                error = Math.Max(error, Math.Abs(next - logK[i]));
                logK[i] = next;
                mw += feed[i] * components[i].MolarMass.KilogramsPerMole;
                mwV += y[i] * components[i].MolarMass.KilogramsPerMole;
            }
            if (error < 1e-9 && beta > 0 && beta < 1)
                return new(pressurePa, temperatureK, beta, beta * mwV / mw, x, y);
        }
        throw new InvalidOperationException("PR phase split failed to converge.");
    }

    /// <summary>Highest resolved dry-gas dew temperature (K) at absolute Pa, or null if unbracketed.</summary>
    public double? DewPointK(double pressurePa) => Boundary(pressurePa, true);

    /// <summary>Lowest resolved bubble temperature (K) at absolute Pa, or null if unbracketed.</summary>
    public double? BubblePointK(double pressurePa) => Boundary(pressurePa, false);

    // Scan 100–500 K. For a mixture require a two-phase bracket to avoid
    // reporting a continuous dense-fluid crossover as saturation.
    private double? Boundary(double p, bool dew)
    {
        double start = dew ? 500 : 100;
        double step = dew ? -5 : 5;
        double target = dew ? 1 : 0;
        double previous = Flash(p, start).VaporFraction;
        for (int j = 1; j <= 80; j++)
        {
            double b = start + step * j;
            double current = Flash(p, b).VaporFraction;
            if (previous == target && current != target &&
                (current > 0 && current < 1 || feed.Length == 1 && p < components[0].CriticalPressure.Pascals))
            {
                double a = b - step;
                for (int i = 0; i < 20; i++)
                {
                    double mid = (a + b) / 2;
                    if (Flash(p, mid).VaporFraction == target) a = mid;
                    else b = mid;
                }
                return (a + b) / 2;
            }
            previous = current;
        }
        return null;
    }

    // Dimensionless PR parameters at fixed P,T. Evaluate both outer roots
    // using the existing cubic solver by reflecting Z for the smaller root.
    private sealed class Isotherm
    {
        private readonly double[] bi;
        private readonly double[,] aij;
        private readonly double[,] daij;
        private readonly double[] row;
        private readonly bool abovePseudoCritical;

        internal Isotherm(PhaseEquilibrium owner, double p, double t)
        {
            var c = owner.components;
            int n = c.Length;
            var parameters = c.Select(i => new PengRobinsonParameters(i, Temperature.FromKelvins(t))).ToArray();
            bi = parameters.Select(i => i.B * p / (R * t)).ToArray();
            aij = new double[n,n];
            daij = new double[n,n];
            row = new double[n];
            abovePseudoCritical = t >= c.Sum(i => i.MoleFraction * i.CriticalTemperature.Kelvins);
            double Slope(int i) => -parameters[i].Kappa * Math.Sqrt(t / c[i].CriticalTemperature.Kelvins / parameters[i].Alpha);
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                aij[i,j] = (1 - owner.interaction[i,j]) * Math.Sqrt(parameters[i].A * parameters[j].A)
                    * p / (R * R * t * t);
                daij[i,j] = aij[i,j] * (Slope(i) + Slope(j)) / 2;
            }
        }

        internal (double[] LogPhi, bool Vapor, double H, double S) Phase(double[] x, bool? vapor)
        {
            double a = 0, b = 0, da = 0;
            for (int i = 0; i < x.Length; i++)
            {
                row[i] = 0;
                for (int j = 0; j < x.Length; j++)
                {
                    row[i] += x[j] * aij[i,j];
                    da += x[i] * x[j] * daij[i,j];
                }
                a += x[i] * row[i];
                b += x[i] * bi[i];
            }
            double q = a - 3 * b * b - 2 * b, r = b * (b * b + b - a);
            double high = CubicEquationSolver.LargestRealRoot(1, b - 1, q, r);
            double low = -CubicEquationSolver.LargestRealRoot(1, 1 - b, q, -r);
            double L(double z) => Math.Log((z + (1 + Math.Sqrt(2)) * b) /
                (z + (1 - Math.Sqrt(2)) * b)) / (2 * Math.Sqrt(2) * b);
            double G(double z) => z - 1 - Math.Log(z - b) - a * L(z);
            bool distinct = low > b && high - low > 1e-8;
            bool gas = distinct ? vapor ?? G(high) <= G(low) : abovePseudoCritical || high > 3.95 * b;
            double z = distinct && !gas ? low : high;
            if (!(z > b && a > 0 && b > 0)) throw new InvalidOperationException("Invalid PR root or mixing parameters.");
            var phi = new double[x.Length];
            double factor = L(z);
            for (int i = 0; i < x.Length; i++)
                phi[i] = bi[i] / b * (z - 1) - Math.Log(z - b) - (2 * row[i] - a * bi[i] / b) * factor;
            return (phi, gas, z - 1 + (da - a) * factor, Math.Log(z - b) + da * factor);
        }
    }
}
