# Baseline: Ruby and TAP

Report of 2026-12-25, updated 2026-12-26 for decision D-09. Step 2 of the [order of work](ROADMAP.md#order-of-work-decision-of-2026-12-23).
Engine physics: `ab2b131`, unchanged. Tests: `ProjectBaselineTests`, `RealisticCasesTests`.
Source IDs: [catalogue](references/catalogue.md). Project cards: [projects.md](references/projects.md).

## Result

Neither case is validated. The Ruby and TAP cases used bare-steel roughness
(0.0457 mm) until decision D-09 changed it to 0.010 mm, assumed for a coated line.

- **Ruby.** With 0.0457 mm the case gave the three built stations but needed
  59.4 MW of shaft power, and those stations have 39.4 MW available under site
  conditions. Limited to that power, the model could not move the design flow to Malin.
  With 0.010 mm it can, and the power falls to 42.5 MW, but the minimum-count method
  proposes two stations. The assumed minimum suction of 800 psig controls that count.
- **TAP.** The initial capacity needs no station between Kipoi and Fier, as built.
  At 20 bcm/y the model gives two or three stations, depending on roughness and
  wall, against two planned.
- **Internal roughness is the assumption that matters most.** Both lines are
  coated and no source opened gives their roughness.

## Assumed in every run

Isothermal at 15 °C, AGA8 DETAIL, Colebrook–White, k = 1.28, shaft efficiency
0.80 × 0.98, approximate terrain, 1 km steps. No fuel withdrawal. Pressures are absolute
unless marked otherwise. Gas compositions are those of the shipped cases.

Roughness values: 0.0457 mm is bare steel, used by the cases before D-09. 0.010 mm
(the shipped cases now) and 0.005 mm are the former and current design values of Gassco for coated export pipelines (FLOW-05).
They come from other pipelines, so they are a sensitivity, not Ruby or TAP data.

## Ruby

Flow 1.5 Bcf/d, 1440 psig at Opal and at each discharge, wall 0.600 in.

### Shipped case against the project

| Quantity | Published | Before D-09, 0.0457 mm | Now, 0.010 mm |
|---|---|---|---|
| Intermediate stations | 3 (PROJ-01) | 3 | 2 |
| Wildcat Hills | MP 172.5 = km 277.6 (PROJ-01) | km 271.0 (−6.6 km) | First station: km 348.5 |
| Wieland Flat | MP 330.3 = km 531.6 (PROJ-01) | km 493.4 (−38.2 km) | Second station: km 662.6 |
| Desert Valley | MP 476.4 = km 766.7 (PROJ-01) | km 762.2 (−4.5 km) | — |
| Shaft power, total | 39.4 MW at site; 65.7 MW ISO (PROJ-01) | 59.4 MW (+51 % of site power) | 42.5 MW (+8 %) |

The minimum suction pressure (800 psig) is assumed and controls the count. With
0.010 mm, 700 to 900 psig give two stations and 1000 psig gives three.
Power available at site is a limit, not a measured duty, so a valid result must be
below it. The ISO rating is not a limit at these sites.

### Stations fixed at their published mileposts

Every station discharges at 1440 psig. Suction and delivery pressures are results,
so the assumed minimum suction no longer matters.

| Roughness | Wall | Wildcat Hills | Wieland Flat | Desert Valley | Total | Malin |
|---|---|---|---|---|---|---|
| *Site power (PROJ-01)* | | *12.5 MW* | *20.1 MW* | *6.8 MW* | *39.4 MW* | |
| 0.0457 mm | 0.600 in | 20.8 | 24.0 | 15.8 | 60.6 | 5.71 MPa |
| 0.010 mm | 0.600 in | 13.8 | 17.4 | 11.1 | 42.3 | 6.83 MPa |
| 0.005 mm | 0.600 in | 12.2 | 15.8 | 9.9 | 37.9 | 7.11 MPa |
| 0.005 mm | 0.541 in | 11.9 | 15.5 | 9.7 | 37.1 | 7.16 MPa |

### The same stations limited to their site power

| Roughness | Total shaft power | Pressure at Malin |
|---|---|---|
| 0.0457 mm | — | The flow does not arrive |
| 0.010 mm | 39.3 MW | 5.60 MPa |
| 0.005 mm | 34.8 MW | 6.27 MPa |

The delivery pressure at Malin was not found in the sources opened. The shipped
case assumes 5.62 MPa. Wall thickness in the published range changes the total
power by about 2 %; roughness changes it by about 60 %.

## TAP, Kipoi to Fier

48 in, 95 barg at Kipoi, published maximum flow of 1,350,000 standard m³/h (PROJ-04),
which is 18 % above the annual average used by the shipped case. The run stops at
ACS03, km 759, where the line becomes 36 in (PROJ-06). The shipped route ends at km 765.

### 10 bcm/y

No intermediate station in any run, as built.

| Roughness | Wall | Arrival at ACS03 | Published station inlet (PROJ-08) |
|---|---|---|---|
| 0.0457 mm | 17.5 mm | 6.38 MPa | 59 bar |
| 0.0457 mm | 21.0 mm | 6.25 MPa | 59 bar |
| 0.010 mm | 17.5 mm | 7.09 MPa | 59 bar |
| 0.005 mm | 17.5 mm | 7.27 MPa | 59 bar |

The calculated arrival is 0.35 to 1.37 MPa above the published inlet if that is absolute.
The source does not say whether 59 bar is gauge or absolute, nor whether it is a
design minimum or an operating value. This is not yet an error measurement.

### 20 bcm/y

Twice the maximum flow, 5.9 MPa required at ACS03, minimum station count, equal ratios.

| Roughness | Wall | Stations | Positions | Shaft power |
|---|---|---|---|---|
| *Planned (PROJ-04, PROJ-05)* | | *2: Serres, Bilisht* | *Bilisht near the border, about km 550* | *160 MW running (100 + 60)* |
| 0.0457 mm | 17.5 mm | 3 | km 172, 365, 515 | 85.9 MW |
| 0.0457 mm | 21.0 mm | 3 | km 175, 369, 521 | 91.9 MW |
| 0.010 mm | 17.5 mm | 2 | km 241, 465 | 66.3 MW |
| 0.005 mm | 17.5 mm | 2 | km 231, 447 | 55.0 MW |

The shipped case at 20 bcm/y uses the annual average flow and 5.0 MPa at Fier. It
gives one station with 0.010 mm (30.3 MW) and gave two with 0.0457 mm. The planned power is an ISO-class rating
from the 2013 design. It is a ceiling, not a duty. TAP has since replaced the
Bilisht turbines with electric units (PROJ-09, PROJ-10).

The second station falls about 85 to 105 km before Bilisht in the two-station runs.
No kilometre point for Serres was found.

## What this does not measure

Fuel, temperature, head-station power, steel mass and cost were not compared.
The PROJ sources were read through extracted text; tables and drawings were not
inspected as images. Terrain is approximate, and its effect was not measured.

## Open

1. Roughness, design suction pressure and Malin delivery pressure of Ruby. FERC
   docket CP09-54 should hold the flow diagrams; they were not available.
2. Meaning of the 59 bar at ACS03, and the kilometre point of Serres.
3. Surveyed terrain for both routes.
4. Station fuel and route temperature. A [first sensitivity](NON_ISOTHERMAL_ROUTE.md#ruby-sensitivity)
   uses assumed soil and heat-transfer values; Ruby's own are missing.

**Decided (D-09):** the shipped Ruby and TAP cases use 0.010 mm, labelled as assumed.
Medgaz and the synthetic cases keep 0.0457 mm.
