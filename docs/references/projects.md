# Real projects used as benchmarks

One card per project. Each value carries its source. **Assumed** means that the
value was chosen for the model and is not evidence. Add missing data only from an
opened source. Cost comparisons need the same scope, currency and year.

"Unity manual ch. 10" marks values quoted there from the source named. They were
not opened again when this file was written (2026-12-23).

IDs such as PROJ-01 are in the [catalogue](catalogue.md). Rows with an ID were
opened on 2026-12-25. The comparison with the engine is in [BASELINE.md](../BASELINE.md).

## R3 · Ruby Pipeline (Opal, Wyoming – Malin, Oregon)

| Quantity | Value | Source | Checked 2026-12-23 |
|---|---|---|---|
| Length, diameter, capacity | 680 miles, 42 in, 1.5 Bcf/d | [EIA](https://www.eia.gov/todayinenergy/detail.php?id=2410) | Yes |
| Length used in the case | 675.2 miles in total: 672.6 mainline + 2.6 lateral. The FERC notice gives 675.2 mainline + 2.6 lateral | PROJ-01 §1 and Table 4.1-1; PROJ-03 | Yes, 2026-12-25; sources disagree |
| MAOP | 1440 psig, after further approval | [EIA](https://www.eia.gov/todayinenergy/detail.php?id=2410) | Yes |
| Wildcat Hills | MP 172.5; 2 × Solar Mars 100; 28,668 hp ISO, 16,787 hp at site | PROJ-01 §4.1.2.1, Table 4.1-2 | Yes, 2026-12-25 |
| Wieland Flat | MP 330.3; 2 × Solar Titan 130; 39,662 hp ISO, 27,004 hp at site | Same | Yes, 2026-12-25 |
| Desert Valley | MP 476.4; 1 × Solar Titan 130; 19,831 hp ISO, 9,090 hp at site | Same | Yes, 2026-12-25 |
| Intermediate stations, total | 88,161 hp ISO (65.7 MW); 52,881 hp at site (39.4 MW) | Sum of the three | Calculated |
| Head station, Roberson Creek | MP 5.7; 3 electric drives of 23,000 hp ISO, up to 69,000 hp | PROJ-01 §4.1.2.1 | Yes, 2026-12-25 |
| All compression | 160,500 hp. The four stations above add up to 157,161 hp | PROJ-03 | Yes, 2026-12-25; sources disagree |
| Wall and grade | 0.541–0.600 in, X70 (270 miles supplied by Berg) | PROJ-02 | Yes, 2026-12-25 |
| Design factor | 0.8 in some sections | PROJ-01 §4.1 | Yes, 2026-12-25 |
| Internal coating | Friction-reducing; roughness not given | [Midstream Business](https://www.midstreambusiness.com/exclusives/running-ruby-3685) | Yes |
| Pipe steel | 262,010 t (Welspun) + 175,000 t (Berg) | [Offshore Technology](https://www.offshore-technology.com/?p=240193) | Yes |
| Project cost | 3.55 or 3.65 billion USD; sources disagree | [NGI](https://www.naturalgasintel.com/ruby-begins-service-initial-flows-light/), [Midstream Business](https://www.midstreambusiness.com/exclusives/running-ruby-3685) | Yes |
| Wall 0.600 in (top of the published range), minimum suction 800 psig, gas, intermediate terrain | — | **Assumed** | — |

**Roughness.** The shipped case uses 0.010 mm, **assumed** for a coated line
(decision D-09, FLOW-05). It used 0.0457 mm, bare steel, until 2026-12-26. Runs of the published engine
(`8b1e9e2`, method 2, minimum count, η 0.80 × 0.98) give:

| Roughness | Stations | Shaft power |
|---|---|---|
| 0.0457 mm (before D-09) | 3 | 59.8 MW |
| 0.020 mm (sensitivity) | 2 | 57.0 MW |
| 0.010 mm (shipped case) | 2 | 42.8 MW |

Recalculated at `ab2b131`, the first and last rows give 59.4 MW and 42.5 MW. The
difference, below 1 %, was not traced.

With 0.0457 mm the count matched but the power exceeded the 39.4 MW available at site.
With 0.010 mm the power is close to it and the count is two instead of three. The case is **not
validated**. See [BASELINE.md](../BASELINE.md). The roughness of the coated pipe,
the design suction pressure and the Malin delivery pressure are still missing.

## R1 · Trans Adriatic Pipeline, onshore section (Kipoi – Fier)

| Quantity | Value | Source | Checked 2026-12-23 |
|---|---|---|---|
| Onshore length | Greece 550 km + Albania 215 km | [TAP key facts, 2016](https://www.greeknewsagenda.gr/wp-content/uploads/sites/2/2016/05/TAP_KeyFactsandFigures.pdf) | Yes |
| Length by section | Greece about 543 km, 548 km after rerouting; Albania to Fier about 203 km | PROJ-04 §2.2.1; PROJ-05 §4.2.1 | Yes, 2026-12-25 |
| Change of diameter | 48 in up to the Fier station; 36 in for the last 6 km onshore in Albania | PROJ-06 | Yes, 2026-12-25 |
| Maximum flow at 10 bcm/y | 1,350,000 standard m³/h; average 1,190,000 | PROJ-04 §2.1.3 | Yes, 2026-12-25 |
| Wall and grade | 17.5 mm (HSAW) and 21.0 mm (LSAW), L485/X70, 495 km | PROJ-07 | Yes, 2026-12-25 |
| Internal coating | Epoxy, friction-reducing; roughness not given | PROJ-11 | Yes, 2026-12-25 |
| Fier station (ACS03) | 3 × 15 MW, two running; from 59 bar to 145 bar | PROJ-05 Table 4.2-1; PROJ-08 | Yes, 2026-12-25 |
| Kipoi station (GCS00) | 3 × 15 MW, two running; 5 running + 1 spare at 20 bcm/y | PROJ-04 Table 2-1 | Yes, 2026-12-25 |
| Serres station (GCS01), 20 bcm/y | 4 running + 1 spare of 25 MW | PROJ-04 Table 2-1 | Yes, 2026-12-25 |
| Bilisht station (ACS02), 20 bcm/y | 2013 design: 4 running + 1 spare of 15 MW. Current plan: up to 4 electric units of 35 MW | PROJ-05 Table 4.2-1; PROJ-10 | Yes, 2026-12-25 |
| Expansion offered to shippers | 47, 53 and 66.7 MSm³/d; the last adds stations at both Serres and Bilisht | PROJ-09 | Yes, 2026-12-25 |
| Diameter | 48 in onshore, 36 in offshore and in Italy | [TAP key facts, 2019](https://www.tap-ag.com/media-library/tap-key-facts-figures-january-2019) | Yes |
| Design pressure | 95 barg (Greek section) | [Albanian ministry, TAP description](https://infrastruktura.gov.al/wp-content/uploads/2017/10/4.2.1_APL00-ENT-200-F-TRE-0001_00-Pershkrim_i_pergjithshem_i_gazesjellesit_TAP-Seksioni_tokesor.pdf) | Yes |
| Highest point | 1800 m, Albania | [TAP key facts, 2016](https://www.greeknewsagenda.gr/wp-content/uploads/sites/2/2016/05/TAP_KeyFactsandFigures.pdf) | Yes |
| 10 bcm/y | Stations at Kipoi and Fier | [TAP key facts, 2019](https://www.tap-ag.com/media-library/tap-key-facts-figures-january-2019) | Yes |
| 20 bcm/y | Two more stations, near Serres and at Bilisht | [TAP route](https://www.tap-ag.com/the-pipeline/route-map) | Yes |
| Cost of the **whole** 878 km project | 4.5 billion EUR, estimate | [Global Energy Monitor](https://gem.wiki/Trans-Adriatic_Gas_Pipeline) | Yes |
| Wall 18 mm (published: 17.5 and 21.0 mm), delivery 5.0 MPa, intermediate terrain | — | **Assumed** | — |

The model places the second added station at km 414. Bilisht is near the border,
at about km 550. That result used 0.0457 mm. With 0.010 mm, the shipped value since D-09 (**assumed**),
the model needs one added station at 20 bcm/y instead of two. The project cost
includes the offshore section, so it cannot be compared with this case directly.

## R2 · Medgaz (Beni Saf – Almería)

| Quantity | Value | Source | Checked 2026-12-23 |
|---|---|---|---|
| Length, depth, diameter | 198.3 km, 2155 m, 24 in, X70 | *Oil & Gas Journal*, "Medgaz pipeline promises energy security for Iberian Peninsula", Unity manual ch. 10 | No |
| Inlet and arrival pressure | 200 barg, 82 barg | Same | No |
| Wall 1.0 in (published range 0.9–1.2 in) | — | **Assumed** | — |

## Not benchmarks

S1 and S2 are synthetic. They exercise the software and prove nothing about its
accuracy against real projects.

## Report for each comparison

State the engine commit, all assumed inputs, the published and calculated values,
the difference, and whether the scopes match. Report station count, positions,
power, steel mass and cost separately. A match in one does not support the others.
