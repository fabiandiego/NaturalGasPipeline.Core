# Equipment design · Phase 7

Use `EquipmentDesign.Calculate(gas, new DesignRequest(75, 7e6, 288.15, 8.75e6))`
for a dry 75 kg/s compressor between 7 and 8.75 MPa absolute at 15 °C.
The applications use actual branch flow and local flange conditions, so the
F5 machine sees less than the 7 MPa station supply. No catalogue or map is
required. Do not feed the design back into the operating case without a new
hydraulic calculation. See [station topology](STATION_GRAPH.md),
[drivers and expansion](DRIVE_DESIGN.md) and [cooling and auxiliaries](AUXILIARY_DESIGN.md).

## Workflow and numerical checks

1. Set process duty and limits. Defaults are illustrative study choices.
   AGA8 uses total states at the machine flanges with negligible pipe kinetic
   energy. This differs from the original station mean-Z, fixed-k calculation.
2. Enumerate 1 to MaxStages (at most 20), or specify FixedStages. EqualRatio
   uses equal pressure ratios. CommonDiameter also keeps wheel diameters equal.
   EqualWork solves for intermediate pressures on the continuous uncooled
   constant-efficiency path, using bracketed Newton steps on molar enthalpy.
   IntercoolK is a maximum interstage target with no pressure loss.
3. For each stage integrate dh = v dp / ηp using RK4 on log pressure.
   dT/dln(p) = p[μJT + v/(Cp ηp)]. Internally use kPa, L/mol and J/(mol K)
   for the AGA8 terms. Step doubling stops at 1e-7 K between refinements.
   Compare the integral head ηp Δh with the Schultz endpoint estimate
   Δhs × LM(p₁v₁,p₂v₂)/LM(p₁v₁,p₂v₂s), using the logarithmic mean LM.
   Shaft W = kg/s × sum of stage Δh in J/kg divided by mechanical efficiency.
4. Calculate alternatives on one common shaft. Read Rejection before any
   numerical fields. Only candidates within 0.001% of the lowest feasible
   shaft demand compete on stage count. A null Selected is an explicit failure.
   Inspect warnings and unavailable sheets even when the compressor passed.
5. Size electric and thermal drives separately. Case C of the [fuel study](FUEL_STUDY.md)
   uses the new shaft load with upstream fuel takeoff. The downstream
   recuperator is a specified scenario, independent of the F6 optimum. If the
   fuel branch fails, the electric alternative remains available. No power
   credit is applied to the process compressor.

## Geometry and frame

N is in rev/s. At the first stage use actual suction Q in m³/s, φ = Q/(ND³)
and ψ = Δh/(ND)², giving D = (ψ Q²/(φ² Δh))^0.25. For the other wheels
hold N and ψ, except in CommonDiameter where ψ varies. Recompute φ per wheel.
Specific speed and diameter use angular speed, Q and polytropic head.
Tip speed U = πND. Tip Mach uses suction sound speed. Eye relative Mach uses
the shroud radius and local static sound speed. Check both against MaxMach.
Reynolds uses U, D and the Lee gas viscosity at suction for hydrocarbon gas.

Zero prewhirl gives Cu₂ = Δh/U by Euler. Cm₁ and Cm₂ are specified fractions
of U. Static states use h = h₀ − C²/2 at fixed entropy, solved with dh = v dp.
Use continuity at the eye annulus with the specified hub/eye diameter ratio.
Measure blade angles from the negative tangent towards positive meridional
velocity. At the RMS eye radius use atan2(Cm₁,Umean). For backswept discharge
use atan2(Cm₂,σU−Cu₂) where σ is a supplied slip factor. Exit area fraction is
the smaller of the user limit and 1 − Zt/(πD sin β₂), with blade count Z and
normal thickness t. Exit width follows from continuity at static density.
The ideal vaneless diffuser estimate scales both velocity components inversely
with diameter. The return or volute area assumes the specified collector speed.
Neither result includes detailed vane, scroll or return-bend design.

The optional loss closure uses calibrated coefficients times half the square
of mean eye relative, exit relative, exit absolute and collector speeds,
respectively. Iterate ηp = 1 − sum(losses)/Δh with half damping until the
efficiency difference is under 1e-8. This lumps mechanisms and replaces the
prescribed efficiency. It does not predict each loss independently.
No universal correlation for a particular rotor is assumed.

Rated pure torsion gives d = [16 T(1+margin)/(π τallow)]^(1/3).
Compare this to each hub. The uniform solid disk center stress proxy
(3+ν)ρU²/8 excludes bore and blades. No shaft deflection, fatigue, thrust,
bearing or critical-speed certification is implied. PR screening at flange,
eye and exit states cannot establish phase stability throughout every passage.

## Evidence

- Dixon and Hall, *Fluid Mechanics and Thermodynamics of Turbomachinery*,
  7th ed., chapters 2 and 7, for similarity, Euler and centrifugal stage
  principles. The dimensional conventions above govern the software inputs.
- Schultz, J. M. (1962), *The Polytropic Analysis of Centrifugal Compressors*,
  J. Eng. Power 84(1), 69–82. The endpoint comparison is a diagnostic.
- [AGA8 and viscosity checks](STATUS.md), [PR limits](PHASE_EQUILIBRIUM.md).
- EquipmentDesignTests exercises the low-pressure ideal-gas limit, reversible
  isentrope, energy, torque, continuity, three distributions, cooling, loss
  iteration and rejection. DriveDesignTests and AuxiliaryDesignTests cover
  secondary balances. R1 is a regression case, not an experimental wheel test.

Before equipment selection verify slip, metal angles, stresses, shaft dynamics,
clearances, surge and choke against independent design data. Detailed rotor
mass, manufacturing geometry, CFD and project compliance remain outside this
screening calculation. No API 617 conformance or commercial guarantee is claimed.
