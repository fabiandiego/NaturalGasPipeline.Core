# Connected stations · Phase 5

The Unity station document supplies directed connections, component fields
and hydraulic lengths. Core owns the process topology, solver and energy balance.
The supported network is a single train or two positive-flow branches between
lossless headers. Solve for delivery pressure or required inlet pressure at
fixed delivered mass flow. Pressures are absolute Pa, temperatures K, power W
and flow kg/s. Use dry gas and verify single-phase conditions independently.

## Process

- StationProcessGraph.Trace follows ports independently of drawing order and
  rejects shared ports, extra pipes, cycles and incomplete trains. The caller
  validates the catalog port directions and medium first.
- SeriesSystem orders each pipe and device. A filter/separator is an isothermal
  dry-gas loss at a specified operating point. No liquid or dust loading is
  predicted. Open isolation, check and control valves use explicit pressure
  losses at the specified flow. Closed valves reject positive flow. Reverse
  pressure calculation retains forward flow. Relief or recycle is unsupported.
- Each GPA or centrifugal machine uses a single equivalent polytropic stage.
  Optional shaft limits are available power at operating conditions. ISO
  ratings are not automatically derated. Coolers use specified outlet K and ΔP.
- ParallelStationTrains balances header pressures by bisection. The suction
  and return legs remain common pipes. Identical gases mix at constant Cp.
  Neither arbitrary meshes nor compressor maps or surge are solved.

## Fuel and power

StationEnergyCircuit accepts a single connected path from the suction node
through the expander and recuperator to the turbine. Only the compressor on
its shaft sets turbine load. Its exhaust feeds the recuperator without mixing.
Station-wide driver estimates must be off to prevent double counting.
A stand-alone GPA uses its own operating efficiency. Mixed electric and
thermal drive totals are unsupported. Bare compressors report shaft loads only.

The suction stream splits **before** the common process pipe. Required supply
equals delivered process flow plus fuel. All fuel ports carry the same flow.
The compressor duty and driver LHV efficiency set fuel demand, so the fixed
delivery problem is sequential. This does not re-solve an upstream pipeline.
Auxiliary links are ideal. The recuperator includes the specified pressure
loss and external trim from [phase 4](FUEL_EXCHANGER.md). Expansion work is
exported. Compare AGA8 fuel enthalpy rise against exhaust cooling plus trim.
The balance covers the fuel heater, not combustion chemistry or a heat balance
for isothermal pipes. Exhaust capacity rate and temperature are supplied inputs.

## Acceptance

Use Dashboard Q4 and the synthetic **F5 Connected station** in Unity with
the R1 gas. Compare every process pressure, shaft power, supply, fuel and
heat balance. Repeat with the outlet pressure prescribed. Increasing exchanger
area reduces external heat at fixed fuel flow. Disconnecting any of the five
energy links or closing the process valve must prevent calculation.
