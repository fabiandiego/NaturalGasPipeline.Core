# Non-isothermal route with fuel withdrawals · Phase 9

`NonIsothermalRouteSolver` (Network) evaluates a given station layout on a route
where the gas exchanges heat with its surroundings and turbine stations burn gas
taken from the line. `NonIsothermalStationPlacement` finds that layout under the same
conditions. Tests: `NonIsothermalRouteTests`, `NonIsothermalPlacementTests`, `ThermalModelTests`.
Sources: [catalogue](references/catalogue.md).

## Use

1. Describe the heat exchange: `new PipeHeatExchange(soilTemperature, K)`, K in W/(m·K),
   or `FromOverallCoefficient(soilTemperature, U, diameter)` with U in W/(m²·K).
   There is no default. K is a project input.
2. Define `StationEquipment`: compressor, driver and optional aftercooler
   temperature. Assign it to one or more nodes with `RouteStation` (D-02).
3. Call `SolveFromSupply` when the problem's flow enters at A, or
   `SolveForDelivery` when it must arrive at B.

To place stations instead, give one `StationEquipment` to `NonIsothermalStationPlacement`
and call `MaximumSpacing` (method 1) or `EqualRatio` (method 2, with a station count).
`RouteFlowBasis` states whether the flow is the supply or the delivery.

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
The differential equation is Eq. 19 of HEAT-02 plus the elevation term. HEAT-03
publishes a closed form for the same problem, but it has not been opened, so no
agreement with it is claimed.

Station, fuel taken from the suction before compression:

    ṁ_arriving = ṁ_compressed + ṁ_fuel      ṁ_fuel = P_shaft(ṁ_compressed)/(η·LHV)

Shaft power is proportional to flow at fixed pressures, so no iteration is needed.
An aftercooler only cools. Supply = delivery + every fuel withdrawal.

## Placement

Temperature and flow at a point depend on everything upstream, so the isothermal
backward march from B is not available. Each method searches on forward marches:

- **Method 1.** A station stands where the pressure falls to the minimum suction. The last
  discharge pressure is the root that delivers the target. If B would receive too
  little, the position of one more station at full discharge is the root instead.
- **Method 2.** For a trial common suction pressure, N stations are marched from A.
  The suction pressure is the root that delivers the target at B.

With a delivered design flow, the supply is updated until supply less fuel equals it.

## Verification

| Check | Result |
|---|---|
| Constant properties, flat pipe | Exponential decay reproduced within 1e-8 K |
| Very high K, gas at soil temperature | Isothermal planner reproduced within 1 Pa |
| K = 0, flat and ±800 m | h + g·z conserved within 1 J/kg |
| 1 km against 0.25 km steps | Within 0.002 K and 50 Pa over 120 km |
| Pipe energy residual | Below 0.01 % of the heat exchanged |
| Mass | Supply less fuel equals delivery within 1e-9 kg/s |
| Placement, gas at soil temperature, no fuel, 500 km with 400 m of relief | Isothermal methods 1 and 2 reproduced within 5 m, 200 Pa at each station and 20 Pa at B |

### Published case (HEAT-02)

A DN1400 line, 1383.6 mm inside and assumed horizontal: two operating cases, stretches of
177 km and 112 km, compared at 20 points with the paper's full numerical model.

**The printed coefficient does not reproduce the paper.** HEAT-02 gives an overall
linear coefficient U_L of 3.0 W/(m·K). Its Eqs. 3 and 14 define the heat loss as
U_L·(T − Ts) per metre, the same as K here. With that value our
temperatures end 3.9 to 5.0 °C too high. The paper's own ideal-gas results disagree with it
too. In case 1 they fall from 21.0 to 18.0 °C in 38 km over soil at 5.0 °C,
which means ṁ·cp/K = 183 km. With 711.9 kg/s and K = 3.0, cp would be about
770 J/(kg·K), roughly a third of the value for methane. The equations contain no
factor that explains the difference. The cause is unknown; only the authors could settle it.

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

Stations placed by the model instead: minimum count, equal ratios, 800 psig assumed minimum suction,
same assumptions, no aftercooler.

| Run | Stations | Positions | Shaft power | Fuel |
|---|---|---|---|---|
| [Isothermal](BASELINE.md), no fuel | 2 | km 348.5, 662.6 | 42.5 MW | — |
| K = 10 W/(m·K) | 2 | km 360.0, 678.5 | 45.1 MW | 2.62 kg/s |
| K = 3 W/(m·K) | 2 | km 381.3, 712.5 | 49.9 MW | 2.89 kg/s |

The count does not change. The stations move 12 to 50 km downstream because the gas
cools below soil temperature before the first one, and power rises by 6 to 17 %.

## Limits

- **Methods 3 to 5 are still isothermal**: minimum shaft power, annual cost and candidate
  sites. Their layouts can be evaluated here, but are not optimised for temperature or fuel.
- Placement uses the same equipment at every node.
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
