# Phase 6 · Fuel conditioning study

Use `FuelStudy.Compare(gas, new FuelStudySettings(2440915, 7e6, 288.15, 4e6, 320))`
for approximately the F5 shaft load (W), supply Pa absolute and K, minimum
delivery Pa absolute and target K. Dashboard and Unity use the unrounded load.
The study sizes a single driver. Existing [F5](STATION_GRAPH.md) duties remain
available independently. No catalogue or machine map is needed.

## Boundary and closure

- [Fuel properties](FUEL_PROPERTIES.md) give dry PCI (LHV) at 25 °C. A measured
  J/kg override must be on that basis. CO₂ flow includes incoming CO₂.
- Specified delivery fixes sensible enthalpy relative to 298.15 K and 101325 Pa.
  [Brayton](BRAYTON.md) solves the coupled air, fuel and shaft balance directly
  at that state. It supplies exhaust temperature and capacity rate. Fixed
  efficiency instead uses W/(efficiency × LHV) and user exhaust K and W/K.
  In that mode cycle and air flow diagnostics are unavailable (NaN). Changes
  in backpressure have no effect on a prescribed efficiency.
- At fixed delivery temperature the turbine gets the same sensible enthalpy
  from recovery or external heating. With unchanged backpressure only trim and
  power export change. To investigate hotter delivery, vary TargetK and compare
  the resulting fuel, trim and exported power. No burner efficiency is presumed.
- Discharge Pa = delivery Pa + common downstream loss Pa. Preheater pressure
  drop is neglected. The common loss acts isenthalpically before the second
  heater. A throttles at constant enthalpy. B–E use AGA8 isentropic enthalpy
  drop times isentropic efficiency. Shaft and electric efficiencies are applied
  successively. Expansion exergy loss is T₀ times entropy generation plus
  mechanical loss (T₀ = 298.15 K by default). It excludes generator losses,
  chemical exergy and the rest of the plant.
- C assigns all area downstream, D upstream and E half to each position.
  Gas leaving the turbine passes first through the upstream recovery unit,
  then the downstream unit. Only installed recovery cases incur extra exhaust
  backpressure. Both use the [finite exchanger](FUEL_EXCHANGER.md) integral.
  The stack floor bounds cold targets to avoid a temperature cross. Upstream
  heating is limited to avoid overshooting delivery after expansion. Available
  heat is limited by the stack and by LHV input less shaft duty. External trim
  supplies the remaining heat. The heat residual checks exhaust cooling plus
  trim against fuel enthalpy change plus gas expansion work.
- [PR flash](PHASE_EQUILIBRIUM.md) screens actual temperatures and the same
  states reduced by the requested dew margin. Checkpoints include the supply,
  four pressure steps at the specified overall expansion efficiency, lumped
  loss and heated outlets. MinimumPreheatK bisects for a dry inlet to 0.0001 K
  assuming a monotone dry transition within the preheat bounds. It precedes
  surface and exhaust limits. Null indicates no bracket. This discrete screen
  cannot certify a continuous path, water dew point or hydrate safety.
- F ranks feasible A–E and intermediate upstream area shares in 10% steps.
  The default minimizes fuel LHV rate + trim − electric output, all W.
  Alternatives maximize electric output or (shaft + electric)/(LHV rate + trim),
  or minimize turbine fuel, trim, pressure exergy loss or variable energy cost.
  Cost weights are in the same currency per J, output power earns a credit.
  This search covers a discrete set of designs at fixed area and delivery.
  It does not optimize a continuous bypass or an entire pipeline.

## Verification

Run `dotnet test -c Release`. FuelStudyTests checks closure, fixed efficiency,
hotter delivery, minimum dry preheat, zero area and pressure head, infeasible
budgets and exclusions. See the linked model notes for independent checks and
unresolved validation. Design studies need measured phase data, fitted binary
interactions and turbine performance evidence before claiming plant savings.
