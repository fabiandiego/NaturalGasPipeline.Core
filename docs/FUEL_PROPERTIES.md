# Fuel quality · Phase 6A

FuelProperties.Calculate(gas) uses dry mole fractions, combustion at 298.15 K
and real gas volume at 288.15 K and 101325 Pa. Pass 288.15 as the second
argument for the 15/15 °C basis. Keep measured LHV and its provenance separate.
Use only single-phase gases at the reference state. Wet fuel, unknown species,
inert-only streams, nonpositive oxygen demand and Z below 0.9 are rejected.
A Z check by itself does not establish phase stability.

For the ISO 6976:2016 calculation, use tabulated species masses and combustion
heats keyed by chemical identity, independent of rounded process EOS masses.
Mole-weight heats (kJ/mol) and masses (g/mol). Divide the former by the latter
and multiply by 10⁶ for J/kg. Multiply J/mol by P/(ZRT) for J/m³, with
R = 8.3144621 J/(mol K) and Z = 1 − (Σ xᵢ bᵢ)². Wobbe index divides each
volumetric heat by the square root of the relative density. Dry-air reference
mass is 28.96546 g/mol and Z is 0.999595.

Stoichiometry assumes complete combustion, dry air at 0.20946 mol O₂/mol,
and all sulfur converted to SO₂. Oxygen in the feed reduces air demand.
Co2KgPerKg counts all CO₂ leaving in the exhaust from fuel, including inlet
CO₂. FormedCo2KgPerKg counts only newly oxidized carbon. WaterKgPerKg is
water produced. These are theoretical yields, excluding ambient CO₂ and water.

## Evidence and limits

- Numerical data from [NeqSim, Equinor and contributors](https://github.com/equinor/neqsim/blob/a693641196a803f6812c5595ff88076753bd70fe/src/main/resources/data/ISO6976constants2016.csv),
  fields MolarMass, srtb15, Hinfmolar15/25 and Hsupmolar15/25.
  Source CSV SHA-256 dd8d5b867b4efb2225a3ab2b5573e2c7273969c75d7e979360cb0a464ef5f7a4.
- The eight-species 15/15 case reproduces the [NeqSim testCalculate3](https://github.com/equinor/neqsim/blob/a693641196a803f6812c5595ff88076753bd70fe/src/test/java/neqsim/standards/gasquality/Standard_ISO6976_2016_Test.java)
  HHV 38.95694693 MJ/m³ and both Wobbe indices. This checks implementation
  consistency with a shared data source.
- Independent [NIST methane measurement](https://webbook.nist.gov/cgi/cbook.cgi?ID=C74828&Mask=1)
  from Pittam and Pilcher (1972) gives 890.7 ± 0.4 kJ/mol gross.
- No licensed-table audit or propagation of composition uncertainty has been
  completed. Review these before custody-transfer use. No hydrogen-rich blend
  validation or special treatment of liquid components is claimed.
