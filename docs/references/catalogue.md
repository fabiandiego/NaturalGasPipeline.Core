# Source catalogue

See [README.md](README.md) for the meaning of each status and the rules.
Sections 9 and 10 of `STATUS.md` were moved here on 2026-12-23.

## GAS · Gas properties and phase behaviour

| ID | Source | Used for | Status |
|---|---|---|---|
| GAS-01 | AGA Report No. 8 (2017), Part 1, DETAIL; ISO 12213-2. Ported from the NIST reference code `usnistgov/AGA8` | `Aga8DetailModel`; reference Z and default | **Tested** against the NIST code (`Aga8DetailTests`). Report text: **To obtain** |
| GAS-02 | [NIST Chemistry WebBook, fluid properties](https://webbook.nist.gov/chemistry/fluid/) | Methane and nitrogen reference states | **Tested** (`NistReferenceData`) |
| GAS-03 | Kunz, O., Wagner, W. (2012). The GERG-2008 wide-range equation of state for natural gases and other mixtures. *J. Chem. Eng. Data* 57 *(pages unverified)* | Possible second reference equation | Candidate |
| GAS-04 | Dranchuk & Abou-Kassem (1975); Hall & Yarborough (1973); Papay (1968) | `CorrespondingStatesModels` | **Tested** against GAS-01, GAS-02 and GAS-10 |
| GAS-05 | Peng & Robinson (1976), doi [10.1021/i160057a011](https://doi.org/10.1021/i160057a011); Soave–Redlich–Kwong | Cubic Z options; dew-point screen | **Tested** against GAS-02 (`docs/STATUS.md` §4) |
| GAS-06 | Michelsen (1982), doi [10.1016/0378-3812(82)85001-2](https://doi.org/10.1016/0378-3812(82)85001-2) and [10.1016/0378-3812(82)85002-4](https://doi.org/10.1016/0378-3812(82)85002-4) | Stability and flash, `docs/PHASE_EQUILIBRIUM.md` | Used |
| GAS-07 | Kay; Sutton (1985), SPE 14265; Standing (1977); Wichert & Aziz (1972); Carr, Kobayashi & Burrows (1954) | Pseudo-critical properties and sour-gas corrections | **Tested** against GAS-10 |
| GAS-08 | Lee, Gonzalez & Eakin (1966). The Viscosity of Natural Gases | `LeeGonzalezEakinViscosityModel` | **Tested** against GAS-02 |
| GAS-09 | ISO 6976:2016. Coefficients taken from [NeqSim](https://github.com/equinor/neqsim/blob/a693641196a803f6812c5595ff88076753bd70fe/src/main/resources/data/ISO6976constants2016.csv) | `FuelProperties`: LHV, HHV | **Tested** against NeqSim, which shares the data. Standard text: **To obtain** |
| GAS-10 | Course material: [ITU PET 509E](https://web.itu.edu.tr/~yamanlar/pet509e/term_project1.pdf); [King Saud PGE 362](https://faculty.ksu.edu.sa/sites/default/files/pge_362_lecture6_0.pdf); [University of Mosul](https://uomosul.edu.iq/en/petroleumengineering/wp-content/uploads/sites/8/2023/09/Fundamentals-Of-Petroleum-Reservoir.-Eng.-I_compressed.pdf); [Springer, s13202-015-0209-3](https://link.springer.com/article/10.1007/s13202-015-0209-3) | Worked examples | **Tested** (`AcademicReferenceTests`) |
| GAS-11 | Bücker & Wagner (2006), *J. Phys. Chem. Ref. Data* 35(2), 929; Lemmon & Span (2006), *J. Chem. Eng. Data* 51, 785; as tabulated by CoolProp | Critical constants of butanes and H₂S | Used |

## FLOW · Isothermal pipe flow and friction

| ID | Source | Used for | Status |
|---|---|---|---|
| FLOW-01 | Menon, E. S. (2005). *Gas Pipeline Hydraulics*; CED course [P06-001](https://www.cedengineering.com/userfiles/P06-001%20-%20Gas%20Pipeline%20Hydraulics%20-%20US.pdf) | General Flow, Weymouth, Panhandle A/B, AGA, CNGA; examples 11, 12, 14–16 | **Tested**. The two-segment method of example 12 (1183.75 psig) is not reproduced: its method is not in the retrieved text and the flowing temperature is illegible (deduced as 70 °F). The book's section on station locations was not checked |
| FLOW-02 | Arnold & Stewart, *Surface Production Operations* (2016) | Examples 6.2, 6.5, 6.6; erosional velocity, Eq. 6.15 (API RP 14E) | **Tested** |
| FLOW-03 | Colebrook (1939); Haaland (1983); Swamee & Jain (1976); Churchill (1977); AGA NB-13 as presented in FLOW-01 | Friction factor models | Used |
| FLOW-04 | Coelho, P. M., Pinho, C. (2007). Considerations about equations for steady state flow in natural gas pipelines. *J. Braz. Soc. Mech. Sci. & Eng.* 29(3) | Choice of flow equation | Used |
| FLOW-05 | Langelandsvik, L. I., Postvoll, W., Aarhus, B., Kaste, K. K. (Gassco). [Accurate calculation of pipeline transport capacity](https://www.iapg.org.ar/WGC09/admin/archivosNew/Special%20Projects/4.%20IGU%20Best%20Practices/4.%20IGU%20Best%20Practices%20FINAL%20-%20CD%20contents/3.%20Transmission%20-%20Accurate%20calculation%20of%20pipeline%20transport%20capacity.pdf) *(year unverified)* | Roughness of coated export pipelines of about 1 m: design 5 µm, formerly 10 µm; measured 2–5 µm. Assumed for cases R1 and R3 (D-09); sensitivity in `docs/BASELINE.md` | Used; extracted text read |
| FLOW-06 | Sletfjerding, E., Gudmundsson, J. S. [Friction factor in high pressure natural gas pipelines from roughness measurements](https://escoamento-dutos.usuarios.rdc.puc-rio.br/ED-Ietfjerding_Friction_Factor_HP_Gas_Pipeline.pdf) *(year and venue unverified)* | Laboratory pipes of 150 mm: the coated pipe behaved as smooth; bare steel 21 µm | Candidate; extracted text read |

## HEAT · Non-isothermal route (phase 9)

| ID | Source | Used for | Status |
|---|---|---|---|
| HEAT-01 | Osiadacz, A. J., Chaczykowski, M. (2001). Comparison of isothermal and non-isothermal pipeline gas flow models. *Chem. Eng. J.* 81, doi [10.1016/S1385-8947(00)00194-7](https://doi.org/10.1016/S1385-8947(00)00194-7) | When the isothermal assumption fails | Candidate |
| HEAT-02 | Chaczykowski, M., Osiadacz, A. J. (2012). Comparative assessment of steady-state pipeline gas flow models. *Arch. Min. Sci.* 57(1), 23–38, doi 10.2478/v10267-012-0002-9, [open PDF](https://czasopisma.pan.pl//Content/92718/PDF/10267-Volume57_Issue1-02_paper.pdf) | `NonIsothermalRouteTests`: pressure and temperature profiles, Tables 1–3 | **Tested** with one fitted coefficient: the printed 3.0 W/(m·K) does not reproduce the paper's temperatures (`docs/NON_ISOTHERMAL_ROUTE.md`). Full text read, equations on p. 30 checked on the page image |
| HEAT-03 | Alves, I. N., Alhanati, F. J. S., Shoham, O. (1992). A unified model for predicting flowing temperature distribution in wellbores and pipelines. *SPE Prod. Eng.* 7(4), 363–367, doi [10.2118/20632-PA](https://doi.org/10.2118/20632-PA) | Closed-form temperature with elevation and Joule–Thomson | Candidate |
| HEAT-04 | Coulter & Bardon (1979), flowing gas temperature equation *(cited through HEAT-03 and secondary sources; unverified)* | Analytical check of a horizontal segment | To obtain |

## COMP · Compressors, drivers and station equipment

| ID | Source | Used for | Status |
|---|---|---|---|
| COMP-01 | Schultz, J. M. (1962). The polytropic analysis of centrifugal compressors. *J. Eng. Power* 84(1), 69–82 (erratum 84(2), 222) | Real-gas polytropic head | Used |
| COMP-02 | Medic et al. (2017). High Efficiency Centrifugal Compressor for Rotorcraft Applications. [NASA/CR-2014-218114/REV1](https://ntrs.nasa.gov/citations/20180001471) | Measured stage, `docs/COMPRESSOR_REFERENCE.md` | **Tested** (specific work only) |
| COMP-03 | Dixon & Hall, *Fluid Mechanics and Thermodynamics of Turbomachinery*, 7th ed., ch. 2, 7 and 8 | Stage and radial expander sizing | Used |
| COMP-04 | Kurz, R. (2012). Gas compressor station economic optimization. *Int. J. Rotating Machinery*, doi [10.1155/2012/715017](https://doi.org/10.1155/2012/715017) | Station design against cost | Candidate |
| COMP-05 | *Compression Machinery for Oil and Gas*, ch. 9 "Midstream", Elsevier (owner's copy) | Typical spacing 48–112 km and ratio 1.2–1.8 | Used as a plausibility range |
| EQ-01 | Incropera et al., *Fundamentals of Heat and Mass Transfer* | Exchanger UA and tube U | Used |
| EQ-02 | Souders & Brown (1934), doi [10.1021/ie50289a025](https://doi.org/10.1021/ie50289a025) | Separator gas capacity | Used |
| EQ-03 | IEC 60534-2-1:2011 | Control valve capacity | Used. Compliance is not claimed |
| EQ-04 | [IDAES heat exchanger model](https://idaes-pse.readthedocs.io/en/stable/reference_guides/model_libraries/generic/unit_models/heat_exchanger.html) | `docs/FUEL_EXCHANGER.md` | Used |

Manufacturer maps, driver part-load curves and turbine site ratings: **To obtain**
(phase 10). Do not replace them with invented catalogue entries.

## CODE · Codes and line pipe

| ID | Source | Used for | Status |
|---|---|---|---|
| CODE-01 | US 49 CFR Part 192, §192.105–.115, [.619](https://www.law.cornell.edu/cfr/text/49/192.619), [.7](https://www.law.cornell.edu/cfr/text/49/192.7), [.112](https://www.law.cornell.edu/cfr/text/49/192.112) | Design pressure, F/E/T factors, MAOP | **Tested** with FLOW-01 examples 15 and 16 |
| CODE-02 | [ASME B31.8-2025](https://www.asme.org/codes-standards/find-codes-standards/b31-8-gas-transmission-distribution-piping-systems) | Review items M-1 and M-2 | **To obtain** |
| CODE-03 | [API 5L, 47th ed.](https://www.api.org/products-and-services/standards/important-standards-announcements/api-announces-47th-edition-of-foundational-line-pipe-standard-5l), and 46th ed. with Errata 1 | SMYS by grade, item M-3 | **To obtain** |

## PLAN · Station placement and network optimisation

| ID | Source | Used for | Status |
|---|---|---|---|
| PLAN-01 | Edgar, T. F., Himmelblau, D. M., Bickel, T. C. (1978). Optimal design of gas transmission networks. *SPE Journal* 18(2) | Joint choice of stations, diameters and pressures | Candidate |
| PLAN-02 | Edgar, Himmelblau & Lasdon (2001). *Optimization of Chemical Processes*, gas transmission example | Data to check method 4 | **To obtain**; only the GAMS summary was read |
| PLAN-03 | Ríos-Mercado, R. Z., Borraz-Sánchez, C. (2015). Optimization problems in natural gas transportation systems: a state-of-the-art review. *Applied Energy* 147, 536–555 (OSTI 1235737) | Review | **To obtain**; abstract read |
| PLAN-04 | André, J., Bonnans, F., Cornibert, L. (2009). Optimization of capacity expansion planning for gas transportation networks. *Eur. J. Oper. Res.* 197(3), 1019–1027 | Expansion planning | Candidate |
| PLAN-05 | Babonneau, F., Nesterov, Y., Vial, J.-P. (2012). Design and operations of gas transmission networks. *Operations Research* 60(1), 34–47 | Network design | Candidate |
| PLAN-06 | Martin, A., Möller, M., Moritz, S. (2006). Mixed integer models for the stationary case of gas network optimization. *Mathematical Programming* 105 *(authors and volume unverified)* | Network optimisation | Candidate |
| PLAN-07 | "The Optimal Design of Natural Gas Transmission Pipelines". *Energy Sources* Part B, doi [10.1080/15567240802534193](https://doi.org/10.1080/15567240802534193) | Methods 3 and 4 | **To obtain** (HTTP 403) |
| PLAN-08 | "A dynamic programming based Gas Pipeline Optimizer", doi [10.1007/BFb0120035](https://doi.org/10.1007/BFb0120035) | Method 5 | **To obtain** (HTTP 429) |
| PLAN-09 | Wong, P. J., Larson, R. E. (1968). Optimization of natural-gas pipeline systems via dynamic programming. *IEEE Trans. Automatic Control* *(unverified)* | Method 5 | **To obtain** |
| PLAN-10 | Carter, R. G. (1998). Pipeline optimization: dynamic programming after 30 years. PSIG *(unverified)* | Method 5 | **To obtain** |
| PLAN-11 | "Optimal structure of gas transmission trunklines", ResearchGate 29614456 | Number and spacing of stations | **To obtain** (HTTP 429) |
| PLAN-12 | Schmidt, M. et al. (2017). GasLib — A library of gas network instances. *Data* 2(4), 40 | Benchmark for `NetworkSolver` | Candidate |
| PLAN-13 | Automatic pipeline route design with multi-criteria evaluation based on least-cost path analysis (Mus project, Turkey). *ISPRS Int. J. Geo-Inf.* 8(4), 173 (2019) | Routing on a terrain model | Candidate |

## COST · Investment and operating cost (phase 11)

These sources describe United States projects. Record currency and cost year, and
treat transfer to another country as an extra uncertainty with an explicit factor.

| ID | Source | Used for | Status |
|---|---|---|---|
| COST-01 | Brown, D., Reddi, K., Elgowainy, A. [Argonne publication 173102](https://sandbox4-www.anl.gov/argonne-scientific-publications/pub/173102), cited by NETL as Brown et al. (2022) *(journal details unverified)* | Pipeline capital by diameter, length and US region; O&GJ data 1980–2017 | Candidate; abstract read |
| COST-02 | Rui, Z. et al. (2011). [Regression models estimate pipeline construction costs](https://www.ogj.com/refining-processing/gas-processing/new-plants/article/17213121/regression-models-estimate-pipeline-construction-costs). *Oil & Gas Journal*, 4 July | Regression on 412 onshore pipelines. Excludes stations; wall thickness is not a variable | Candidate; excerpt read |
| COST-03 | Rui, Z. et al. (2012). [Regressions allow development of compressor cost estimation models](https://www.ogj.com/home/article/17298392/regressions-allow-development-of-compressor-cost-estimation-models). *Oil & Gas Journal*, 9 January | Station cost by horsepower and region, 220 stations | Candidate; excerpt read |
| COST-04 | Kaiser, M. J., Liu, M. [Cost factors and statistical evaluation of gas transmission pipeline construction and compressor-station cost in the USA, 2014–2019](https://inderscience.com/info/inarticle.php?artid=114068) | Order-of-magnitude check: 5.72 million USD/mile, 3,030 USD/hp | Candidate; abstract read |
| COST-05 | Rui, Z., Metz, P. A., Chen, G. [Inaccuracy in pipeline compressor station construction cost estimation](https://scispace.com/papers/inaccuracy-in-pipeline-compressor-station-construction-cost-oa1qbs1do3h6) | Estimate uncertainty: mean total overrun 11 %, labour 60 % | Candidate; abstract read |
| COST-06 | Brown, D. R., Cabe, J. E., Stout, T. E. (2011). [National lab uses OGJ data to develop cost equations](https://www.pnnl.gov/publications/national-lab-uses-ogj-data-develop-cost-equations). *Oil & Gas Journal* 109(1), 108–111 | Cost per mile by diameter | Candidate; abstract read |
| COST-07 | Morgan, D. et al. (2024). [FECM/NETL Hydrogen Pipeline Cost Model](https://www.osti.gov/servlets/purl/2339568), DOE/NETL-2024/4841 | Compares natural gas pipeline cost equations; a route to checking COST-01 and COST-02 | Candidate |
| COST-08 | [EIA natural gas pipeline projects data](https://www.eia.gov/todayinenergy/detail.php?id=6230) | Cost, capacity and diameter by project | Candidate; the current spreadsheet was not opened |

## PROJ · Data of real projects

Values are in [projects.md](projects.md). All were read as extracted text on 2026-12-25.

| ID | Source | Used for | Status |
|---|---|---|---|
| PROJ-01 | [Ruby Pipeline, Plan of Development](https://www.blm.gov/sites/blm.gov/files/documents/files/nv_rubypipeline_Att%205%20POD%20Main%20Report.pdf), FERC docket CP09-54-000, August 2010 (BLM) | Ruby stations, mileposts, ISO and site power | Used |
| PROJ-02 | [Borusan Berg Pipe, selected projects](https://www.borusanbergpipe.com/selected-projects) | Ruby wall range and grade | Used |
| PROJ-03 | [Federal Register 2010-923](https://www.federalregister.gov/documents/2010/01/20/2010-923/ruby-pipeline-llc-notice-of-availability-of-the-final-environmental-impact-statement-for-the), notice of the final EIS | Ruby length and total compression | Used |
| PROJ-04 | [TAP, ESIA Greece Amendment, Section 2](https://www.tap-ag.com/sustainability/esia-documents/esia-greece-amendment-in-english/$3082/$3083/$3091/ESIA%20Greece%20Amendment%20-%20Section%202%20-%20Description%20of%20approved%20project.pdf) | Flow, length and Greek stations | Used |
| PROJ-05 | [TAP, ESIA Albania, Section 4](https://www.tap-ag.com/sustainability/esia-documents/esia-albania-in-english/$3684/$3685/$3696/AAL00-ERM-641-Y-TAE-1006_00--ESIA_Albania_SECTION_4_-_Project_Description.PDF) | Albanian length and stations | Used |
| PROJ-06 | [TAP, Cumulative Impact Assessment](https://www.eib.org/attachments/registers/79817065.pdf) (EIB) | Diameter change and design pressures | Used |
| PROJ-07 | [Corinth Pipeworks, corporate presentation](https://www.cpw.gr/userfiles/35139e87-7c73-4e25-b508-a42500e476ab/Corinth-Pipeworks-Corporate-Presentation.pdf) | TAP wall and grade | Used |
| PROJ-08 | [TAP, installation of the turbo compressors in Albania](https://www.tap-ag.com/news/news-stories/tap-marks-the-installation-of-the-turbo-compressors-in-albania), 2018 | Fier inlet and outlet pressure, basis not stated | Used |
| PROJ-09 | [TAP, SRG and DESFA project proposal](https://www.tap-ag.com/shippers/market-tests-7/market-tests-8/$29283/$29282/$30280) | Expansion levels, units and cost estimates | Used |
| PROJ-10 | [Trend, conversion of the Bilisht station](https://www.trend.az/business/energy/4118357.html) | Electric units planned at Bilisht | Used |
| PROJ-11 | [TAP, ESIA scoping report, Greece](https://www.tap-ag.com/uploads/fckconnector/9a1638eb-6710-5738-8401-684cb46f7a22/3184910798/ESIA_Scoping_report_Greece_English.pdf) | Internal coating | Used |
