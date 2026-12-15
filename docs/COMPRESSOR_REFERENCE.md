# Phase 7 — HECC specific work cross-check

[Medic et al., High Efficiency Centrifugal Compressor for Rotorcraft Applications,
NASA/CR-2014-218114/REV1, October 2017](https://ntrs.nasa.gov/citations/20180001471)
provides a measured air-stage point. Use the revised report and its printed page numbering.

| Source | Quantity used |
| --- | --- |
| §8.2.2, Table 5, p. 86, measured column | 100% corrected speed, 0.012 in clearance, total pressure ratio 4.68, total polytropic efficiency 0.855, work factor 0.81 |
| Fig. 57, p. 50 | Rig design reference of 14.7 psia (101352.93 Pa absolute), 59 °F (288.15 K), 21789 rpm |
| Table 2 | Impeller exit shroud diameter 16.998 in (0.4317492 m) |
| Fig. 165 | Approximate design inlet corrected flow 11 lbm/s (4.98951607 kg/s) |

Treat the design reference as standard day for the corrected speed and flow.
The inlet during the test was suppressed. Table 5's 3 lbm/s is **exit**
corrected flow and cannot be substituted for inlet flow. This reduction
compares specific work and does not reconstruct the raw rig shaft power.

1. Supply only the measured pressure ratio and efficiency to the single-stage
   thermodynamic calculation at the reference inlet. Use a dry binary air
   approximation (79% nitrogen, 21% oxygen by mole). The design search bounds
   are widened for this test alone to admit a high-work wheel.
2. Independently compute the rig reference speed from the published dimensions,
   U₂ = π × 0.4317492 m × (21789/60) s⁻¹ = 492.5694 m/s.
   The measured work factor gives Δh₀ = 0.81 U₂² = **196.526 kJ/kg**.
   Neither the rig speed nor work factor enters the solver.
3. Compare the stage enthalpy rise before mechanical losses with this reference.
   Run `dotnet test tests/NaturalGasPipeline.Compression.Tests -c Release --filter FullyQualifiedName~CompressorReferenceTests`.

Core gives 195.905 kJ/kg (−0.316%). Use the detailed console logger to reproduce both values.

The ±2% regression band is an engineering consistency check. It allows for
rounded work factor (about ±0.62% alone), reference reduction and simplified
air composition. It does not represent a reported uncertainty. The measured
ratios share underlying measurements with the work factor, so this is a
cross-check of thermodynamic integration and conventions only. Air and the
hot outlet exceed AGA8 normal limits. The test requires the composition
warning and ignores Reynolds number (Lee viscosity is for natural gas),
auxiliaries and fuel. Wheel geometry, losses, efficiency prediction, surge,
choke and high-pressure natural gas performance remain unvalidated.
