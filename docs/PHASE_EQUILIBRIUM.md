# Hydrocarbon phase screening (6B)

Use `new PhaseEquilibrium(gas, interactions)` with a dry feed. The solver snapshots
the component properties and binary parameters. The optional interaction database
uses symmetric pairs. Unspecified pairs use zero, including all pairs in the F5
screening example. Check names and fit or validate interactions for a project gas.
Water, hydrate and solid precipitation limits require separate models. The input
must resolve its heavy end adequately. In particular R1 lumps C5+ into n-butane.

## State calculations

- `Flash(P,T)` uses absolute Pa and K. The result includes vapor fractions on
  molar and mass bases. Compositions (mol/mol) retain the positive feed terms in
  their original order. An absent phase has an empty list.
- PR76 uses classical quadratic attraction mixing and linear co-volume mixing.
  The homogeneous state uses the outer root with lower Gibbs energy. Two Wilson
  initial guesses probe tangent-plane stability. Negative distance triggers
  a Rachford–Rice split with successive substitution of log fugacity ratios
  (tolerance 1e-9). Iteration failure throws. Two starts cannot guarantee global
  stability in complex mixtures. This solver assumes at most one liquid.
- A single root has no intrinsic phase label. Above the mole-weighted critical
  temperature we count it as vapor. Below it the screening convention labels
  molar volume above 3.95 times the PR co-volume as vapor-like. This labeling
  does not alter root selection, fugacities or the phase stability test.
- Sample `DewPointK(P)` and `BubblePointK(P)` over pressure to build the envelope.
  The 100–500 K scan (5 K steps followed by bisection) reports the highest
  resolved vapor boundary on cooling and lowest liquid boundary on heating.
  A mixture needs a two-phase sample. Null means unresolved, never proof of dry
  operation. Narrow retrograde pockets, internal crossings and critical points
  need dedicated continuation and validation. Test the actual path with Flash.
- `Caloric`, `FlashPH` and `FlashPS` use a **user-supplied constant ideal
  feed Cp** in J/(kg K) plus PR enthalpy and entropy departures, with the ideal
  entropy of separation. Their zero is the ideal feed at 298.15 K and 101325 Pa.
  Supply a temperature bracket and validate Cp over that range. Pure-component
  saturation uses a lever rule. Do not mix these J/kg or J/(kg K) targets with
  AGA8 values. The station can independently check an AGA8 state by P,T.

## Evidence and limits

The tests use approximate normal boiling temperatures from NIST Chemistry
WebBook (SRD 69, phase change data) at 101325 Pa with a 1 K screening tolerance:
[methane](https://webbook.nist.gov/cgi/cbook.cgi?ID=C74828&Mask=4) 111.66 K,
[ethane](https://webbook.nist.gov/cgi/cbook.cgi?ID=C74840&Mask=4) 184.55 K,
[propane](https://webbook.nist.gov/cgi/cbook.cgi?ID=C74986&Mask=4) 231.05 K
and [n-butane](https://webbook.nist.gov/cgi/cbook.cgi?ID=C106978&Mask=4) 272.66 K.
The R1 result at 4.2 MPa(a) is approximately 240.03 K dew and 192.10 K bubble.
These are regression values. Independent mixture VLE measurements remain
necessary before accepting a design margin. Tests also check component
conservation, a pure-fluid latent heat interval and caloric round trips.

Methods: Peng and Robinson (1976), DOI 10.1021/i160057a011.
Michelsen (1982), DOI 10.1016/0378-3812(82)85001-2 and
10.1016/0378-3812(82)85002-4.
