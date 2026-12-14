using NaturalGasPipeline.Thermodynamics;

namespace NaturalGasPipeline.Compression;

/// <summary>
/// Counterflow recuperator at one steady duty. Supply the overall coefficient in
/// W/(m² K), installed surface in m² and fuel pressure loss in Pa at this flow.
/// No geometry, fouling or exhaust backpressure is inferred.
/// </summary>
public sealed record FuelExchanger(double OverallCoefficientWPerM2K, double InstalledAreaM2, double FuelPressureDropPa)
{
    internal void Validate()
    {
        if (!double.IsFinite(OverallCoefficientWPerM2K) || OverallCoefficientWPerM2K <= 0)
            throw new ArgumentOutOfRangeException(nameof(OverallCoefficientWPerM2K));
        if (!double.IsFinite(InstalledAreaM2) || InstalledAreaM2 < 0)
            throw new ArgumentOutOfRangeException(nameof(InstalledAreaM2));
        if (!double.IsFinite(FuelPressureDropPa) || FuelPressureDropPa < 0)
            throw new ArgumentOutOfRangeException(nameof(FuelPressureDropPa));
    }
}

/// <summary>
/// Absolute expander discharge (Pa), fuel temperatures after the isenthalpic loss
/// and before external trim (K). Required area (m²) excludes trim. Null means the
/// available exhaust or turbine energy cannot meet the target at any area.
/// </summary>
public sealed record FuelExchangerDuty(double ExpanderOutletPressurePa, double HeaterInletTemperatureK,
    double HeaterOutletTemperatureK, double? RequiredAreaM2);

public sealed partial record FuelRecoverySettings
{
    /// <summary>
    /// Rate a controlled counterflow heater at constant fuel pressure (Pa absolute).
    /// Inputs use K, J/mol, mol/s and W. Integrate dA = n Cp(T) dT / (U ΔT)
    /// along the fuel stream with AGA8 Cp and constant exhaust capacity rate.
    /// The stack floor at or above the fuel target prevents a temperature cross.
    /// </summary>
    internal (double Watts, FuelExchangerDuty Duty) RateHeater(FuelExchanger unit, Aga8DetailModel model,
        double dischargePa, double inletK, double inletH, double molPerS, double demandW, double limitW)
    {
        if (!double.IsFinite(demandW)) throw new OverflowException("Nonfinite fuel heating demand.");
        if (limitW == 0)
            return (0, new FuelExchangerDuty(dischargePa, inletK, inletK, demandW == 0 ? 0 : null));

        // At the hot inlet the cold stream is leaving the exchanger. At a
        // colder point, exhaust has already delivered n * (h_out - h(T)).
        double Area(double outletK, double watts)
        {
            double Integrand(double t)
            {
                var state = State(model, t, OutletPressurePa);
                double transferred = Math.Clamp(molPerS * (state.Enthalpy - inletH), 0, watts);
                double delta = ExhaustTemperatureK - (watts - transferred) / ExhaustCapacityRateWPerK - t;
                if (!(delta > 0)) throw new InvalidOperationException("Nonpositive exchanger temperature approach.");
                return molPerS * state.Cp / (unit.OverallCoefficientWPerM2K * delta);
            }

            // Composite Simpson with nested grids. Only evaluate new midpoints.
            double width = outletK - inletK;
            double trapezoid = width * (Integrand(inletK) + Integrand(outletK)) / 2;
            double previous = double.NaN;
            for (int intervals = 2; intervals <= 1024; intervals *= 2)
            {
                double step = width / intervals;
                double odd = 0;
                for (int i = 1; i < intervals; i += 2)
                    odd += Integrand(inletK + i * step);
                double refined = trapezoid / 2 + odd * step;
                double area = (4 * refined - trapezoid) / 3;
                if (double.IsFinite(area) && Math.Abs(area - previous) <= 1e-8 * area)
                    return area;
                previous = area;
                trapezoid = refined;
            }
            throw new InvalidOperationException("Counterflow area integral did not converge.");
        }

        double upperK = limitW == demandW ? TargetTemperatureK :
            Solve(model, OutletPressurePa, inletH + limitW / molPerS, inletK, entropy: false);
        double maxArea = Area(upperK, limitW);
        double? required = limitW == demandW ? maxArea : null;
        double recovered = limitW;
        double outlet = upperK;
        if (unit.InstalledAreaM2 < maxArea)
        {
            // Increasing duty increases the integration interval and decreases
            // the local approach. Retain the feasible side of the bracket.
            outlet = inletK;
            recovered = 0;
            for (int i = 0; unit.InstalledAreaM2 > 0 && i < 55; i++)
            {
                double trial = (outlet + upperK) / 2;
                if (trial == outlet || trial == upperK) break;
                double watts = Math.Clamp(molPerS * (State(model, trial, OutletPressurePa).Enthalpy - inletH), 0, limitW);
                if (Area(trial, watts) > unit.InstalledAreaM2)
                    upperK = trial;
                else
                    (outlet, recovered) = (trial, watts);
            }
        }
        return (recovered, new FuelExchangerDuty(dischargePa, inletK, outlet, required));
    }
}
