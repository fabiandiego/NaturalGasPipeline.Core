# Preliminary drives and radial expander · 7B and 7C

## Workflow

1. Obtain compressor shaft demand, reserve and speed from the selected dry
   compressor train. Site rating includes the specified reserve once.
2. Read **Electric drive** independently of fuel availability. Direct motor
   input is shaft demand divided by motor efficiency. The geared alternative
   uses a synchronous motor at grid Hz divided by pole pairs (rev/s), and
   divides required motor output by gear efficiency before sizing the motor.
   The reported speed ratio is compressor speed divided by motor speed.
3. For the other sheets use the [phase 6 comparison](FUEL_STUDY.md) on that
   shaft demand. **Case C** is a deliberate design scenario with a downstream
   recuperator. It need not win the energy comparison. Compare turbine fuel
   consumption against case A where feasible. Both cases must deliver the same
   process work. Do not subtract generator output from mechanical load.
4. An unavailable sheet has an empty value list and a reason. Check pressure
   budget, heat demand, phase warnings, shaft duty and wheel assumptions before
   proceeding. A missing fuel circuit should leave the electric option usable.

## Radial inflow expander

Use SI, absolute pressure, dry single-phase gas and one adiabatic stage.
Stagnation states are in the stationary frame. Positive whirl points in the
direction of rotation. The radial inlet velocity listed is its inward magnitude.
The nozzle angle is measured from the positive tangent towards the inward radius.
The design uses continuity and the Euler work relation as in Dixon and Hall,
*Fluid Mechanics and Thermodynamics of Turbomachinery*, 7th edition, chapter 8
(radial inflow turbines). These are engineering balances. The following ratios
are **illustrative input assumptions** in DriveCriteria and need sensitivity
checks, independent of the compressor's geometry.

- Use AGA8 to compute the ideal head at the required expander discharge
  pressure (minimum turbine delivery plus downstream fuel loss). The ideal jet
  velocity is the square root of twice this head in J/kg. The inlet wheel
  speed U is 0.68 times this velocity. The actual stagnation enthalpy drop
  divided by U gives absolute inlet whirl when outlet whirl is zero.
- Set inlet radial and discharge axial speeds to 0.25 U and 0.35 U. Reconstruct
  both static states on the corresponding stagnation isentropes by subtracting
  local kinetic energy. The ideal converging stator occupies the pressure
  interval from supply down to the expander delivery pressure. The exit
  static state uses a lower search bound of half its total pressure. Assume
  ideal exit diffusion. Reject an unbracketed solution, wet static states,
  nozzle Mach at least one, or transonic relative entry or exit tip flow.
  The phase check inherits the [PR screening limits](PHASE_EQUILIBRIUM.md).
- Nozzle free area is kg/s divided by static density and absolute inlet speed.
  Use an open fraction of 0.95 for wheel passages. Discharge hub/tip diameter
  ratio is 0.40 and exit tip/inlet diameter ratio is 0.65. Solve outlet annulus
  continuity for the exit tip diameter, then recover inlet diameter D. Inlet
  height follows continuity over the effective cylindrical area, π D b × 0.95.
  Wheel speed is U/(π D) rev/s. Torque equals shaft W divided by angular
  velocity in rad/s.
- Direct generator output uses the case C electromechanical efficiencies.
  Electrical rating applies the same project reserve fraction as the compressor.
  A reduction gear imposes another efficiency penalty on electrical output.
  The assumed gear efficiency is 0.98, motor efficiency 0.96, frequency 50 Hz,
  one pole pair. Converter losses are outside the quoted gross outputs.

Very small gas flows can imply millimetre passages and hundreds of thousands
of rpm. Check manufacturability, shaft strength, bearing limits, generator
speed, seal leakage, tip clearance and matching before selection. No blade
count, stress certification, high-speed gearing feasibility or map is inferred.

## Gas turbine work split and exhaust

The [simple Brayton model](BRAYTON.md) uses the requested ambient K, default
ambient pressure 101325 Pa and fixed firing temperature. Allocate enough gross
turbine power to the gas generator to supply the air compressor through the
common shaft efficiency. Divide this gross work by exhaust capacity rate W/K
to obtain the temperature drop ahead of the free turbine. The remaining drop
times capacity rate and shaft efficiency must reproduce compressor shaft W
within a relative tolerance of 1e-6. This is a work split at one point.
It does not predict spool matching, interstage pressure, internal speeds,
humidity correction, rotor dynamics or manufacturer ISO rating.

For a separate exhaust layout study, DriveDesign.ParallelExhaust accepts
positive kg/s and two measured or independently calculated branch resistances
in Pa/(kg/s)². With common endpoints, constant operating densities, low Mach
numbers and no fan, each pressure drop equals its resistance times squared
branch mass flow. Continuity and equal head give the split directly. For
12 kg/s and resistances 4 and 16, expect 8 and 4 kg/s at 256 Pa. Set both
DriveCriteria resistances to request a parallel exhaust sheet. The solver
repeats the Brayton shaft balance and equal-pressure split until pressure
changes by at most 0.00001 Pa (80 iterations). Branch capacity uses only its
flow. Recompute case C heating, electrical export and trim at that fuel rate.
Both pressure losses are replaced by the common duct loss relative to ambient.
Assume fixed U, stationary resistance coefficients and no induced draft fan.
Saving means full-flow C net demand less parallel net demand. Validate both
resistances and U for the actual flow regime before application.

Run `dotnet test tests/NaturalGasPipeline.Compression.Tests -c Release --filter FullyQualifiedName~DriveDesignTests`.
Tests check power and torque closure, electric and geared alternatives, pressure
delivery, invalid wheel assumptions, unavailable fuel and the two-duct balance.

## Wheel and direct coupling limits

Supply operating limits in DriveCriteria. MaxWheelRevS and MaxGeneratorRevS
use revolutions per second. MinWheelM and MinBladeM bound inlet diameter D
and blade height b in metres. ClearanceM is a running inlet gap in metres
and MaxClearanceRatio is the permitted gap divided by b, strictly between
0 and 1. Supply both clearance fields or neither. Positive finite limits
are inclusive. They are project inputs independent of any performance map.

At fixed inlet velocities and density, D ≥ U/(π nmax) with the tighter
of the wheel and direct generator speeds. Continuity fixes D b. Thus
D ≤ D₀ b₀ / max(bmin, gap / ratio) when a height constraint exists.
D must also exceed the exit tip diameter. These are necessary bounds.
Changing D requires a new exit triangle, relative Mach and loss check.

Missing limits leave a provisional output marked **Unverified**. A wheel
violation retains required geometry, torque and pressure for diagnosis
and suppresses output powers on the wheel sheet. A direct generator
violation alone retains the geared estimate. Invalid inputs leave an
unavailable sheet. The sheet flag RequiresReview propagates into the report.
The independent F6 thermodynamic study and parallel exhaust calculation
remain hypothetical. Do not book their export as a verified saving.
A pass covers supplied bounds only. Verify overspeed, bearings, leakage,
rotor dynamics, gearbox and generator separately.

## Optional single-stage search

Both MinRadialRatio and MinExitTipRatio activate a separate **Radial wheel
alternative** sheet. Supply positive dimensionless lower bounds up to the
starting ratios (defaults 0.25 and 0.65 respectively). A single bound is
an input error. Without either bound only the original wheel is evaluated.

Keep case C total states, efficiency, inlet peripheral speed U, axial speed,
exit annulus and mass flow fixed. Select the smallest inlet D at least as
large as the original and the project minimum, satisfying the wheel and
direct generator speed ceilings. Enforce subsonic exit relative velocity
by requiring D > U Dexit / sqrt(a² − Caxial²), with static exit sound speed a.
The minimum exit ratio caps D at Dexit / MinExitTipRatio. For any fixed
inlet velocity triangle this choice maximizes inlet blade height.

Sample inward velocity divided by U from its initial value down to the
specified minimum in 12 equal intervals including endpoints. Recompute
static pressure, density, phase and Mach numbers at each trial. Keep the
first sample satisfying all supplied bounds. If none pass, retain rejection
diagnostics and withhold generation. A search failure applies only to the
sampled family. An incomplete set of project limits remains unverified.
The original wheel and alternative are mutually exclusive. Never sum their
outputs. Re-evaluate incidence, losses, leakage and mechanical feasibility
before using a new triangle. This search does not predict efficiency gains.
