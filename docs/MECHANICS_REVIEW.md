# Mechanics module — review checklist

**Status: PENDING REVIEW.** `NaturalGasPipeline.Mechanics` was implemented on
2026-10-16 from public sources only. Its results are usable for the
simulator's checks, but they are **not** a code-compliant design until every
item below is signed off by the owner.

Every item is also marked in the code with `[PendingReview("M-n", ...)]`.
The test `MechanicsReviewTests.PendingReviewItems_AreListed` prints all marks
in each CI run (annotation "Mechanics pending review") and fails if the set of
open items in the code differs from its `ExpectedOpenItems` list, so this file,
the attributes and that list must be updated together.

## Reference editions

- **Design review:** ASME B31.8-2025, the edition currently listed by ASME for gas
  transmission and distribution piping systems. [ASME edition listing](https://www.asme.org/codes-standards/find-codes-standards/b31-8-gas-transmission-distribution-piping-systems)
- **New line-pipe procurement review:** API Specification 5L, 47th edition,
  announced June 2, 2026. Use PSL 2 and SI SMYS as the review basis for high-pressure
  steel transmission. The simulator's existing SI catalogue remains under review
  against the tensile tables. [API 47th edition announcement](https://www.api.org/products-and-services/standards/important-standards-announcements/api-announces-47th-edition-of-foundational-line-pipe-standard-5l)
- **U.S. regulated cases:** 49 CFR §192.7 incorporates API 5L 46th edition (April
  2018) with Errata 1 (May 2018), and ASME B31.8-2018 for the sections it lists.
  Section 192.112 requires PSL 2 for pipe under its alternative MAOP provisions.
  Apply the edition and conditions incorporated by the governing jurisdiction.
  [49 CFR §192.7](https://www.law.cornell.edu/cfr/text/49/192.7) · [49 CFR §192.112](https://www.law.cornell.edu/cfr/text/49/192.112)

## What is implemented

- Design pressure (gauge): `P = (2·S·t/D)·F·E·T` — `SteelPipeDesign.DesignPressureGauge`.
- Minimum wall for internal pressure: `t = P·D/(2·S·F·E·T)` — `SteelPipeDesign.RequiredWallThickness`
  (no corrosion allowance, mill tolerance or external loads).
- Hoop stress, %SMYS, D/t range warning and gauge ↔ absolute conversion — `SteelPipeDesign.Check`.
- Factors: F by location class, E by seam, T by temperature (interpolated) — `DesignFactors`.
- API 5L grade catalogue B…X80 — `ApiLinePipeGrades`.
- Segment MAOP with a qualifying pressure test and supplied limits, in gauge pressure:
  `SteelPipeDesign.MaximumAllowableOperatingPressureGauge` takes the lowest of the pipe
  design pressure, test pressure divided by the applicable factor, component ratings
  and any further applicable limit. See [49 CFR §192.619(a)](https://www.law.cornell.edu/cfr/text/49/192.619)
  for an example of a rule that uses these limits.
- Station planner: optional absolute MAOP in `StationPlanningCriteria`; convert the
  established gauge limit with `SteelPipeDesign.ToAbsolute` using the relevant atmospheric pressure. Every section is
  checked at its inlet and every segment end, so pressure regained downhill is caught.

## Sources used

| Source | Used for | Verified |
|---|---|---|
| US 49 CFR Part 192, §192.105, .107, .111, .113, .115 (ecfr.gov, read 2026-10-16) | Formula; F = 0.72/0.60/0.50/0.40; E table (API 5L rows); T table | Yes (public regulation) |
| ASME B31.8-2025, steel-pipe design formula and factor tables | Formula and code tables | **No** — publisher confirmed the edition, full text still needed |
| Secondary web sources on B31.8 Class 1 Division 1 | F = 0.80 | **No** |
| API 5L 47th edition and 46th edition with Errata 1, PSL 2 tensile requirements (SI) | SMYS catalogue, including the U.S. incorporated edition | **No** — publisher confirmed the 47th edition, tensile tables still needed |
| Shashi Menon, *Gas Pipeline Hydraulics*, CED course P06-001, printed pp. 58–61 | Eq. (5.4) and examples 15–16; uses the US-customary SMYS and DOT location classes | Yes, for the equation and worked examples. [Course PDF](https://www.cedengineering.com/userfiles/P06-001%20-%20Gas%20Pipeline%20Hydraulics%20-%20US.pdf) |

Example 15 gives 0.3205 in of wall for NPS 20, 1,200 psig, SMYS 52,000 psi
and F = 0.72. Example 16 gives 1,575, 1,312.5, 1,093.75 and 875 psig for
the four DOT classes, using NPS 16, 0.250 in wall and SMYS 70,000 psi. Both
use E = T = 1. The tests reproduce the published results as pipe design values.
For temperature derating, the implementation follows 49 CFR §192.115, which
lists 0.933 at 350 °F, where Menon's Table 3 prints 0.033.

## Open items

| Id | Item | What to check | Where |
|---|---|---|---|
| M-1 | Formula and factors against ASME B31.8 | Menon examples 15 and 16 reproduced. Compare the formula and factor tables in the adopted ASME edition with `DesignFactors`. | `SteelPipeDesign`, `SteelPipeDesignTests` |
| M-2 | Class 1 Division 1, F = 0.80 | Confirm the value, applicability and test conditions in B31.8-2025. | `DesignFactors.BasicDesignFactor` |
| M-3 | SMYS values | Verify L245…L555 against the PSL 2 minimum yield strengths in SI in the API 5L 47th edition and in the 46th edition with Errata 1. Check the grade and delivery condition against the project's pipe specification. | `ApiLinePipeGrades` |

## Known limits (not review items, by design)

- The segment MAOP calculation requires the caller to select the applicable rule and
  supply the qualifying test pressure, divisor, component ratings and any additional limits.
  It covers tested segments with a test-pressure divisor and does not resolve regulatory exceptions.
- Crossings, bridges, fabricated assemblies and station piping need a lower F
  (≤ 0.50 in stations, `DesignFactors.StationPipingDesignFactor`); the caller passes it.
- Thin-wall Barlow with outside diameter; flagged when D/t < 20.

## Sign-off

| Id | Reviewed by | Date | Result |
|---|---|---|---|
| M-1 | | | |
| M-2 | | | |
| M-3 | | | |
