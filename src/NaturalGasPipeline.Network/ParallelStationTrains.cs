using NaturalGasPipeline.Core.Flow;
using UnitsNet;

namespace NaturalGasPipeline.Network
{
    public static class ParallelStationTrains
    {
        /// <summary>
        /// Balances two steady, positive-flow trains with monotone pressure losses,
        /// fixed compression ratios and prescribed temperatures. The supplied header
        /// pressure is absolute (Pa), inlet temperature is in K and flow is in kg/s.
        /// Bisection matches the opposite header to within 0.001 Pa.
        /// </summary>
        public static (SeriesSolution First, SeriesSolution Second) Solve(
            SeriesSystem first, SeriesSystem second, bool forward,
            Pressure pressure, Temperature inletTemperature, MassFlow totalFlow)
        {
            if (!double.IsFinite(totalFlow.KilogramsPerSecond) || totalFlow.KilogramsPerSecond <= 0)
                throw new ArgumentOutOfRangeException(nameof(totalFlow));
            double total = totalFlow.KilogramsPerSecond;
            double low = 0;
            double high = total;
            for (int iteration = 0; iteration < 64; iteration++)
            {
                double split = low + (high - low) / 2;
                if (split <= low || split >= high)
                {
                    break;
                }

                SeriesSolution? a = Evaluate(first, split);
                SeriesSolution? b = Evaluate(second, total - split);
                if (a == null && b == null)
                {
                    throw new InvalidOperationException("The requested flow exceeds the combined capacity of the two trains.");
                }

                // An overloaded branch needs less flow. For feasible trials the
                // residual increases with the first train's flow in either mode.
                if (a == null)
                {
                    high = split;
                    continue;
                }

                if (b == null)
                {
                    low = split;
                    continue;
                }

                double residual = forward
                    ? b.OutletPressure.Pascals - a.OutletPressure.Pascals
                    : a.InletPressure.Pascals - b.InletPressure.Pascals;
                if (Math.Abs(residual) <= 0.001)
                {
                    return (a, b);
                }

                if (residual > 0) high = split;
                else low = split;
            }

            throw new InvalidOperationException("Could not balance two positive train flows. Check the pressure ratios, pipe losses and total flow.");

            SeriesSolution? Evaluate(SeriesSystem train, double flow)
            {
                var rate = MassFlow.FromKilogramsPerSecond(flow);
                try
                {
                    return forward
                        ? train.SolveForward(pressure, inletTemperature, rate)
                        : train.SolveBackward(pressure, inletTemperature, rate);
                }
                catch (FlowCapacityExceededException)
                {
                    return null;
                }
                catch (ArgumentOutOfRangeException error) when (forward &&
                    error.ParamName?.StartsWith("pressure after ", StringComparison.Ordinal) == true)
                {
                    // A fixed cooler drop would consume all remaining pressure.
                    return null;
                }
            }
        }
    }
}
