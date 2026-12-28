# Station design roadmap

Decision of 2026-12-14. The [connected station](STATION_GRAPH.md) is the
phase 5 baseline. See the [phase 6 study](FUEL_STUDY.md) for implemented scope and limits. [Phase 7 preliminary sizing](EQUIPMENT_DESIGN.md) covers the compressor, driver and auxiliary sheets. [Phase 9](NON_ISOTHERMAL_ROUTE.md) has started in Core. Phases 8 and 10–12 remain planned.

## Engineering workflow

1. **Design** (primary). Derive preliminary equipment specifications from gas
   composition, delivered mass flow, suction state, required discharge pressure,
   ambient conditions and project limits. Run with an empty commercial catalogue
   and no manufacturer maps. Report missing design assumptions explicitly.
2. **Selection**. Use the resulting datasheets to shortlist existing equipment.
   Report unmet requirements even when no machine matches. Preserve the design.
3. **Rating**. Use machine data and maps to check an identified candidate at
   design and off-design conditions. Flag operation outside the documented range.

Today, MinimumShaftPowerPlacement requires a catalogue. Keep this option for
selection. A design study must be able to compare duties independently of
available products. Never insert a fictitious catalogue entry to satisfy the API.

## Design deliverable

Each equipment datasheet distinguishes specified conditions, assumptions,
calculated requirements and optional vendor data. Record units, reference states,
sources, validity ranges and uncertainty or sensitivity for empirical inputs.
Use absolute Pa, K, kg/s and W in Core. Distinguish suction volume flow at actual
conditions from standard volume flow. Show feasible alternatives and binding
constraints. If the duty cannot be met, identify the violated limits.

For a centrifugal compressor, report pressure ratio, polytropic head (J/kg),
shaft power, discharge temperature, stages, preliminary impeller diameters (m),
speed (rev/s, displayed as rpm), tip speed (m/s), Mach number, torque (N·m)
and required driver rating with the margin stated separately. Define the flow
and loading coefficient conventions. Duty alone does not determine a unique
speed and diameter. Check each option against explicit aerodynamic and mechanical
bounds. A preliminary design is not a manufacturer performance guarantee.

## Milestones and acceptance

| Phase | Deliverable and check |
|---|---|
| 6 | Derive LHV and HHV from composition using ISO 6976 with stated reference conditions. Validate hydrocarbon dew point and phase equilibrium. Flag or reject wet expansion outside model scope. Compare throttling, expansion, exhaust recovery and optimized operation at equal delivered duty. |
| 7A | Produce compressor alternatives and datasheets without a machine ID. Verify shaft power against torque and angular velocity. |
| 7B | Size the turboexpander and generator. Check outlet state, shaft and electrical power, and minimum turbine fuel pressure after losses. |
| 7C | Size the gas turbine and estimate air flow, fuel, exhaust flow and temperature. Reconcile cycle output with shaft demand and the phase 6 heat balance. |
| 7D | Size recuperators and air coolers. Check required area, thermal conductance, fan power, temperature approach and pressure losses. |
| 7E | Size separators, filters and valves. Verify capacity, pressure loss and critical flow limits where applicable. |
| 8 | Solve and optimize connected trains, headers, bypass and recycle. Verify mass and energy residuals and diagnose infeasible networks. |
| 9 | Couple stations to the non-isothermal route. Reconcile inlet supply with all fuel withdrawals and delivery. |
| 10 | Match commercial equipment and verify off-design limits with documented maps. Test the no-match case. |
| 11 | Complete [mechanical review](MECHANICS_REVIEW.md) and evaluate investment, operating costs and emissions against a common baseline. |
| 12 | Validate against independent cases, publish engineering reports and manuals, and release the steady-state simulator. |

### Order of work (decision of 2026-12-23)

Phase numbers stay as identifiers. The remaining work follows this order:

1. **Continuity.** Purpose, decisions and references in the repositories; open
   defects from the Unity PR #10 review; .NET checks for Unity in CI.
2. **Baseline** (start of phase 12). Sourced project cards and a measured error
   report, beginning with Ruby and TAP. First report: [BASELINE.md](BASELINE.md).
3. **Phase 9.** Non-isothermal route, fuel withdrawals, and library stations
   assigned to route nodes. Core evaluates a layout, and places stations by
   methods 1 and 2, with [heat exchange and fuel](NON_ISOTHERMAL_ROUTE.md). The station
   library, methods 3 to 5 under the same conditions and both front ends remain.
4. **Phase 11.** Investment, operating cost and emissions, using station designs
   without requiring a commercial catalogue. Includes the choice of pipe diameter.
5. **Phase 10**, then **phase 8**, then the rest of **phase 12**.

Phase 11 follows phase 9 because energy cost depends on route temperature and fuel.

## Phase 6 comparison boundary

Hold gas composition, suction state, process delivery and minimum turbine fuel
pressure fixed. Derive expander outlet pressure by adding downstream losses.
Report fuel mass flow, exported power, recovered heat and external heating
separately. Do not count recovered heat twice. With fixed shaft duty, LHV and
driver efficiency, changing exchanger area alone leaves turbine fuel flow
unchanged. Retain this phase 5 regression. Claim a fuel saving only when a
validated model accounts for the turbine response or displaced heater fuel.
Keep assumed exhaust conditions explicit until phase 7C supplies cycle results.

Implement and test the physics in Core first. Reproduce reference results in
Dashboard, then integrate the same Core revision in Unity and check the HTML
preview. Update the manual and record outstanding validation evidence.
