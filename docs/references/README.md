# Engineering references

The shared bibliography of the three NaturalGasPipeline repositories. Any person
or AI agent should start here before adding an equation, a coefficient, a cost or
a comparison with a real project.

| File | Content |
|---|---|
| [catalogue.md](catalogue.md) | Every source by topic, with a stable ID, where it is used and how far it has been checked |
| [projects.md](projects.md) | Published data of real pipelines used as benchmarks, value by value |

The Unity repository (private) keeps an index by application tab in its own
`docs/references/`. It cites the IDs defined here and does not copy the entries.

## Status

| Status | Meaning |
|---|---|
| **Tested** | Implemented, and a test compares the code with the source or its published values |
| **Used** | Implemented or used as a data source; no direct comparison recorded |
| **Candidate** | Found and relevant to a planned phase; not read in full, not implemented |
| **To obtain** | Needed, but paywalled or not reachable. The owner must supply it |

*(unverified)* after a citation means that some bibliographic detail was not
confirmed. Do not repeat it elsewhere as a confirmed citation.

## Rules

1. **Cite the ID** (for example `HEAT-02`) in XML comments, docs and commits,
   with the equation, table or page used.
2. **Never fill a gap from memory.** If the source was not opened, the entry is
   *Candidate* or *To obtain*. Say what was read: full text, abstract or summary.
3. **Record validity**: range, units, reference conditions, currency and year.
4. **Raise a status only with evidence.** *Tested* needs the name of the test.
5. **Keep IDs stable.** Do not renumber or reuse them. Mark a replaced source as
   superseded and link the new one.
6. **Do not commit copyrighted files.** Core and Dashboard are public. Store the
   citation, a link and your own notes, not PDFs or copied standard tables.
7. **Keep conflicting values.** List both with their sources and state which one
   the code uses and why.

## Adding a source

1. Search the catalogue for the DOI or title.
2. Add a row under its topic with the next free number.
3. Fill in the source, its purpose or location in the code, and the status.
4. If it supplies data for a real project, add the values to `projects.md`.
5. If a Unity tab uses it, add the ID to the Unity index.
