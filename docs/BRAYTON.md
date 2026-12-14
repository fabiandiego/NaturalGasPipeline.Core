# Preliminary gas turbine balance (phase 6E)

BraytonCycle.Solve sizes an open, simple gas turbine for a fixed positive
shaft demand. This is a steady design point. A zero-load or idle state is
outside the model. The same cycle at a different specified output scales
the mass flows at fixed temperatures. It does not predict part-load control.

All temperatures are total temperatures in K and pressures are absolute Pa.
The exhaust backpressure input is a positive or zero increment above ambient.
Air and products are calorically perfect with separate constant Cp and R
in J/(kg K). The illustrative defaults assume a 12:1 compressor, 1350 K
firing temperature and a 4% pressure loss in the combustor. Air Cp/R values
are 1005/287 and exhaust values are 1150/290. These assumptions require
sensitivity checks before selecting machinery. Product heat capacity and R
do not respond to changing composition. No bleed, cooling air, dissociation,
auxiliary power, maps or pressure losses outside the specified ones are included.

## Reproducing the balance

Use T_out,s / T_in = (P_out / P_in)^(R/Cp) on each adiabatic machine.
Divide the ideal compression temperature rise by compressor efficiency and
multiply the ideal expansion drop by turbine efficiency. The turbine inlet
pressure equals compressor delivery pressure times one minus fractional
combustor loss. Exhaust pressure equals ambient plus backpressure.

Take the 298.15 K LHV convention with water vapor in the products. Supply
fuel sensible enthalpy in J/kg on a compatible reference. For air exiting
the compressor and products entering the turbine, h2 and h3 respectively
are Cp times the temperature difference from 298.15 K. The fuel-to-air
mass ratio for complete combustion is

    f = (h3 - h2) / (combustion efficiency × LHV + fuel sensible enthalpy - h3)

The combustion loss is unrecovered heat. Reject oxygen-deficient mixtures
using the supplied stoichiometric air requirement. Apply shaft efficiency
to gross turbine power before subtracting air compressor work. Divide shaft
demand by the resulting net work per kg of air to size the streams.

EnergyResidualW checks ambient air sensible energy plus fuel LHV and sensible
energy against shaft delivery, combustion and shaft losses and exhaust
sensible energy, all in W. LhvEfficiency excludes fuel preheat from its
denominator. Always include external heating and heat recovery separately
when comparing whole stations. Do not credit an exhaust heat saving twice.

## Verification scope

BraytonCycleTests includes an analytic ideal-gas case with pressure ratio 16
and R/Cp = 0.25, giving a factor of two in absolute temperatures. It also
checks closure under preheat and backpressure, insufficient air and
non-positive work. This checks equations, not accuracy against a specific
turbine. Independent machine data are still required for rating.
