# Non-isothermal route with fuel withdrawals · Phase 9

`NonIsothermalRouteSolver` (Network) evaluates a given station layout on a route
where the gas exchanges heat with its surroundings and turbine stations burn gas
taken from the line. Tests: `NonIsothermalRouteTests`, `ThermalModelTests`.
Sources: [catalogue](references/catalogue.md).

## Use

1. Describe the heat exchange: `new PipeHeatExchange(soilTemperature, K)`, K in W/(m·K),
   or `FromOverallCoefficient(soilTemperature, U, diameter)` with U in W/(m²·K).
   There is no default. K is a project input.
2. Define `StationEquipment`: compressor, driver and optional aftercooler
   temperature. Assign it to one or more nodes with `RouteStation` (D-02).
3. Call `SolveFromSupply` when the problem's flow enters at A, or
   `SolveForDelivery` when it must arrive at B.

The result holds the pressure, temperature and flow profile, each station's duty,
fuel and cooler heat, and the mass and energy balances.

## Equations

Pipe, per metre, with kinetic energy neglected as in the pressure equation:

    cp·dT/dx = cp·μ·dP/dx − g·dz/dx − K·(T − Ts)/ṁ

This is the steady first law, d(h + g·z) = dq, with dh = cp·dT − cp·μ·dP. cp and the
Joule–Thomson coefficient μ come from AGA8 DETAIL (GAS-01). Within a step (1 km by
default) cp, μ and dP/dx are constant, so the equation integrates exactly:

    n  = K·L/(ṁ·cp)          B = μ·(P2 − P1) − g·Δz/cp
    T2 = T1 + [B − n·(T1 − Ts)]·(1 − e^−n)/n

The pressure drop comes from the existing segment model at the mean step
temperature. Both are iterated until T2 changes by less than 1e-7 K.
The derivation is our own. HEAT-03 publishes a closed form for the same problem,
but it has not been opened, so no agreement with it is claimed.

Station, fuel taken from the suction before compression:

    ṁ_arriving = ṁ_compressed + ṁ_fuel      ṁ_fuel = P_shaft(ṁ_compressed)/(η·LHV)

Shaft power is proportional to flow at fixed pressures, so no iteration is needed.
An aftercooler only cools. Supply = delivery + every fuel withdrawal.

## Verification

| Check | Result |
|---|---|
| Constant properties, flat pipe | Exponential decay reproduced within 1e-8 K |
| Very high K, gas at soil temperature | Isothermal planner reproduced within 1 Pa |
| K = 0, flat and ±800 m | h + g·z conserved within 1 J/kg |
| 1 km against 0.25 km steps | Within 0.002 K and 50 Pa over 120 km |
| Pipe energy residual | Below 0.01 % of the heat exchanged |
| Mass | Supply less fuel equals delivery within 1e-9 kg/s |

### Published case (HEAT-02)

A DN1400 line, 1383.6 mm inside and assumed horizontal: two operating cases, stretches of
177 km and 112 km, compared at 20 points with the paper's full numerical model.

**The printed coefficient does not reproduce the paper.** HEAT-02 gives an overall
linear coefficient of 3.0 W/(m·K). Read as heat lost per metre and kelvin, our
temperatures end 3.9 to 5.0 °C too high. The paper's own ideal-gas results disagree with that
reading too. In case 1 they fall from 21.0 to 18.0 °C in 38 km over soil at 5.0 °C,
which means ṁ·cp/K = 183 km. With 711.9 kg/s and K = 3.0, cp would be about
770 J/(kg·K), roughly a third of the value for methane. A factor of π in the paper's
definition would explain most of the difference, but the equation was not legible in the extracted
text. **Open.**

The test therefore fits K = 10.2 W/(m·K) to a single value, the temperature at
node 7 in case 1, and checks the rest:

| Quantity | Largest difference from the paper's model, 20 points |
|---|---|
| Temperature | 0.3 °C |
| Pressure | 0.05 MPa, 2.4 % of the pressure drop |

This checks the shape of the profile and its response to flow, length and soil
temperature. It does not check the absolute heat loss. The field data are printed by the
test. The authors fitted roughness and heat transfer to them, so
agreement with them would not validate this engine.

## Ruby sensitivity

Published station sites, 0.010 mm roughness, 1440 psig at each discharge, design
flow delivered at Malin. **Assumed:** K, soil and supply at 15 °C, turbine efficiency
0.36, compressor 0.80 × 0.98. No Ruby source gives them.

| Run | Shaft power | Fuel | Pressure at Malin |
|---|---|---|---|
| [Isothermal baseline](BASELINE.md), no fuel | 42.3 MW | — | 6.83 MPa |
| Gas held at soil temperature, with fuel | 43.2 MW | 2.51 kg/s | 6.83 MPa |
| K = 10 W/(m·K) | 44.0 MW | 2.55 kg/s | 6.78 MPa |
| K = 3 W/(m·K) | 46.0 MW | 2.67 kg/s | 6.51 MPa |
| K = 3 W/(m·K), aftercoolers at 30 °C | 44.5 MW | 2.58 kg/s | 6.72 MPa |

Fuel is about 0.7 % of the supply. Under these assumptions, temperature and fuel
raise the shaft power by 2 to 9 %, much less than the choice of roughness (about 60 %).

## Limits

- **Placement is still isothermal.** Methods 1 to 5 choose stations with the isothermal
  planner. This solver then evaluates that layout. It does not move stations or
  trim the last discharge pressure. Unmet criteria are warnings.
- **Compressor temperature.** `CompressorStage` uses ideal-gas relations with a
  constant k. In the Ruby runs its gas power exceeds the AGA8 enthalpy rise by 10 to
  12 %, equivalent to about 2 K at the discharge. `EnergyResidual` reports it for each station.
- One soil temperature and one K for the whole route. K is not derived from burial
  depth or soil conductivity.
- Dry single-phase gas. Hydrocarbon and water dew points are not checked along the route.
- Compression at A, and auxiliary, idle and heater fuel, are not included.
- Coolers have no pressure loss or fan power.
- The library file format and the assignment of a library station in the Equipment tab
  are still open (see [DECISIONS.md](DECISIONS.md)).
