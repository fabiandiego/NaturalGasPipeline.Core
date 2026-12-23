# Real projects used as benchmarks

One card per project. Each value carries its source. **Assumed** means that the
value was chosen for the model and is not evidence. Add missing data only from an
opened source. Cost comparisons need the same scope, currency and year.

"Unity manual ch. 10" marks values quoted there from the source named. They were
not opened again when this file was written (2026-12-23).

## R3 · Ruby Pipeline (Opal, Wyoming – Malin, Oregon)

| Quantity | Value | Source | Checked 2026-12-23 |
|---|---|---|---|
| Length, diameter, capacity | 680 miles, 42 in, 1.5 Bcf/d | [EIA](https://www.eia.gov/todayinenergy/detail.php?id=2410) | Yes |
| Length used in the case | 675.2 miles | FERC CP09-54, Unity manual ch. 10 | No |
| MAOP | 1440 psig, after further approval | [EIA](https://www.eia.gov/todayinenergy/detail.php?id=2410) | Yes |
| Intermediate stations | 3: Wildcat Hills, Wieland Flat, Desert Valley; 88,161 hp (65.7 MW) installed | FERC CP09-54, Unity manual ch. 10 | No |
| Head station driver | Electric motors, Roberson Creek | [Midstream Business](https://www.midstreambusiness.com/exclusives/running-ruby-3685) | Yes |
| Internal coating | Friction-reducing; roughness not given | [Midstream Business](https://www.midstreambusiness.com/exclusives/running-ruby-3685) | Yes |
| Pipe steel | 262,010 t (Welspun) + 175,000 t (Berg) | [Offshore Technology](https://www.offshore-technology.com/?p=240193) | Yes |
| Project cost | 3.55 or 3.65 billion USD; sources disagree | [NGI](https://www.naturalgasintel.com/ruby-begins-service-initial-flows-light/), [Midstream Business](https://www.midstreambusiness.com/exclusives/running-ruby-3685) | Yes |
| Wall 0.600 in, minimum suction 800 psig, gas, intermediate terrain | — | **Assumed** | — |

**Open question: roughness.** The shipped case uses 0.0457 mm, a value for bare
steel, although the line is internally coated. Runs of the published engine
(`8b1e9e2`, method 2, minimum count, η 0.80 × 0.98) give:

| Roughness | Stations | Shaft power |
|---|---|---|
| 0.0457 mm (shipped case) | 3 | 59.8 MW |
| 0.020 mm (sensitivity) | 2 | 57.0 MW |
| 0.010 mm (sensitivity) | 2 | 42.8 MW |

The agreement of the shipped case with the three built stations may therefore
include compensating assumptions. Installed power also covers reserve, so it is
not a direct target for calculated duty. Find the coated-pipe roughness and the
design suction pressure before calling this case validated.

## R1 · Trans Adriatic Pipeline, onshore section (Kipoi – Fier)

| Quantity | Value | Source | Checked 2026-12-23 |
|---|---|---|---|
| Onshore length | Greece 550 km + Albania 215 km | [TAP key facts, 2016](https://www.greeknewsagenda.gr/wp-content/uploads/sites/2/2016/05/TAP_KeyFactsandFigures.pdf) | Yes |
| Diameter | 48 in onshore, 36 in offshore and in Italy | [TAP key facts, 2019](https://www.tap-ag.com/media-library/tap-key-facts-figures-january-2019) | Yes |
| Design pressure | 95 barg (Greek section) | [Albanian ministry, TAP description](https://infrastruktura.gov.al/wp-content/uploads/2017/10/4.2.1_APL00-ENT-200-F-TRE-0001_00-Pershkrim_i_pergjithshem_i_gazesjellesit_TAP-Seksioni_tokesor.pdf) | Yes |
| Highest point | 1800 m, Albania | [TAP key facts, 2016](https://www.greeknewsagenda.gr/wp-content/uploads/sites/2/2016/05/TAP_KeyFactsandFigures.pdf) | Yes |
| 10 bcm/y | Stations at Kipoi and Fier | [TAP key facts, 2019](https://www.tap-ag.com/media-library/tap-key-facts-figures-january-2019) | Yes |
| 20 bcm/y | Two more stations, near Serres and at Bilisht | [TAP route](https://www.tap-ag.com/the-pipeline/route-map) | Yes |
| Cost of the **whole** 878 km project | 4.5 billion EUR, estimate | [Global Energy Monitor](https://gem.wiki/Trans-Adriatic_Gas_Pipeline) | Yes |
| Wall 18 mm, delivery 5.0 MPa, intermediate terrain | — | **Assumed** | — |

The model places the second added station at km 414. Bilisht is near the border,
at about km 550. The count agrees and the position does not. The project cost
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
