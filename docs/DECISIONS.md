# Decisions

Owner's decisions that apply to the three repositories. Read this before
proposing scope or order of work. Add a dated entry when the owner decides
something; do not rewrite old ones. Mark a replaced entry as superseded.

| ID | Date | Decision | Origin |
|---|---|---|---|
| D-01 | 2026-10-05 | Code, comments and documentation in English. Inputs belong to the fluid, the pipe segment or the node | [STATUS.md](STATUS.md) §1–2 |
| D-02 | 2026-11-11 | A station is designed in Station Builder, saved to a **station library**, and then assigned to a pipeline node in the Equipment tab. Pipeline results are not bound into Station Builder. One library station can serve several nodes and cases | Unity PR #10, second owner comment |
| D-03 | 2026-12-14 | Design first, then selection, then rating. A design must work with an empty commercial catalogue. Never insert fictitious machines | [ROADMAP.md](ROADMAP.md) |
| D-04 | 2026-12-23 | Purpose: conceptual planning of natural-gas transport, comparing cost, energy and emissions and measuring accuracy against existing projects | [STATUS.md](STATUS.md) §1 |
| D-05 | 2026-12-23 | Order: continuity, baseline, phase 9, phase 11, phase 10, phase 8, rest of phase 12 | [ROADMAP.md](ROADMAP.md) |
| D-06 | 2026-12-23 | Pipe diameter becomes a design variable, within phase 11. Until then it is fixed | [ROADMAP.md](ROADMAP.md) |
| D-07 | 2026-12-23 | Engineering references are kept in Core and indexed by tab in Unity | [references/README.md](references/README.md) |
| D-08 | 2026-12-24 | Unity CI checks the Core commit named in the plugins' `SOURCE.txt` and the newest Dashboard commit that pins the same engine. It warns when Core master has newer engine code but does not fail. Publishing an engine update still starts from the latest master | Owner's approval of the continuity-stage design; [AGENTS.md](../AGENTS.md) |
| D-09 | 2026-12-26 | The Ruby and TAP cases use 0.010 mm roughness, labelled as assumed, because both lines are internally coated. The resulting station counts are kept even though they no longer match the built projects | Owner's choice after the [baseline](BASELINE.md); value from FLOW-05 |
| D-10 | 2026-12-28 | A pipeline case stores a **copy** of each library station assigned to a node, together with its origin in the library. When the library station changes, the case says so and the user decides whether to update the copy. The library keeps the `.station.json` files that Station Builder already saves | Owner's choice on the phase 9 decision card; completes D-02 |

## Open, for the owner to decide

- **Station library contents**: what a library station must contain before it can be
  assigned. The file format and the assignment are settled by D-10.
- **Elevation source**: STATUS.md §2 says elevations come from a terrain model and
  are never typed. Unity takes a route profile entered by the user.
- **Cost basis**: region, currency and year. The cost sources found so far cover
  the United States.
