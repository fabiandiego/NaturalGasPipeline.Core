# Station auxiliaries · 7D and 7E

Run `EquipmentDesign.Calculate` with `DesignRequest.Auxiliaries` to obtain
one sheet per service. A missing input produces an unavailable sheet for
that service. Values marked **Assumption** are design choices to replace
with project criteria. Treat all pressures as absolute Pa except losses.
These calculations do not modify the station layout or update the hydraulic
network. Validate the gas composition, dew margin and AGA8 range separately.

## Heat and power

- For each interstage cooler and the final gas cooler use compressor discharge
  K, pressure Pa and the corresponding target. The positive heat duty in W
  is mass flow times the AGA8 enthalpy decrease, neglecting gas pressure drop.
  A target at or above the inlet needs no cooling. The outlet is screened by
  [PR flash](PHASE_EQUILIBRIUM.md). A temperature cross or wet outlet rejects
  dry sizing. The sampled counterflow integral is
  `UA = ∫ n Cp(T) dT / (T − Tair)`, using mol/s and J/(mol K). Air warms in
  proportion to heat received. Composite Simpson integration doubles resolution
  to a relative UA change below 1e-7, with at most 1024 intervals.
- Divide UA by the specified overall U for effective surface, m². This gives
  a counterflow reference. A real finned crossflow bank needs a correction
  and verification of coefficients, fouling, air resistance and fin efficiency.
  Defaults of 30 W/(m² K), 10 K air rise, 200 Pa air resistance and efficiencies
  0.65 fan and 0.95 motor are illustrative. Dry inlet air uses Brayton defaults
  at 101325 Pa. Fan electrical input is actual inlet volume flow times air
  resistance divided by both efficiencies. Optional disk diameter and gross
  face speed determine a minimum integer fan count by continuity.
- Fuel recuperator sizing uses [option C](FUEL_STUDY.md) conditions and
  [the phase 4 area integral](FUEL_EXCHANGER.md) for full trim replacement.
  The current resistance and cycle point stay fixed. Recalculate both after
  resizing. When specified, bare tube count rounds up area divided by outside
  circumference times active length. `AuxiliaryDesign.TubeU` separately
  computes outside U from user film coefficients, wall and fouling resistances
  per Incropera et al., *Fundamentals of Heat and Mass Transfer*, sections on
  radial conduction and heat exchangers. No film or material is inferred.

## Process hardware

- Actual volume Q is mass flow divided by AGA8 density. Suction and discharge
  minimum bore is sqrt(4Q/(πv)) at a specified velocity limit (illustrative
  12 m/s). Optional Darcy f gives a local gradient fρv²/(2D). Verify the
  chosen nominal bore, fittings, changes of state and mechanical pressure limits.
- A vertical separator uses Souders and Brown, *Design of Fractionating
  Columns. I. Entrainment and Capacity*, 1934, DOI 10.1021/ie50289a025.
  Specify service-specific K in m/s and liquid density. The gas section is
  Q divided by K sqrt((ρL − ρG)/ρG). Independent liquid flow and residence
  time determine working holdup. This excludes headroom, droplet capture,
  internals and slug allowance. The dry gas solver predicts no liquid loading.
- Filter area is Q divided by allowable media face speed. Optional cartridge
  media area gives a count rounded up. Total rated dirt capacity divided by
  total captured mass per second bounds service duration at constant load.
  Obtain clean and terminal pressure losses independently from media curves.
- A gas control valve uses the turbulent compressible relation from IEC
  60534-2-1:2011, with no attached fittings (Fp = 1). Evaluate at compressor
  suction as a reference inlet. Enter valve drop Pa and pressure ratio factor
  xT. Use x = min(ΔP/P, xT·γ/1.4) and Y = 1 − x/(3·xT·γ/1.4), with γ = Cp/Cv
  limited to 1.08–1.65. For actual m³/s, kg/m³ and Pa, conventional
  Kv = 3600 Q sqrt(100ρ/(Px))/Y and Cv ≈ Kv/0.865. These conventional
  capacity units are explicit exceptions to internal SI. Verify the flow
  regime, valve characteristic, fittings, travel, acoustics and selected
  hardware separately. This screen does not establish IEC compliance.

See AuxiliaryDesignTests for independent dimensional and conservation
checks, critical-flow saturation, missing inputs and an infeasible approach.
