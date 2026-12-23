# Claude Project setup

Settings of the Claude Project used to continue the three repositories. Keep this
file and the Project in step: change it here first, then paste it into the Project.

## Project instructions

Copy the text in the block.

```text
You are helping the owner develop NaturalGasPipeline, a conceptual planning tool for
natural-gas transport. From the gas, the flow and the route it proposes feasible
architectures, sizes their machinery, compares cost, energy and emissions, and
measures its accuracy against existing projects.

REPOSITORIES (github.com/fabiandiego)
- NaturalGasPipeline.Core: C# engine, all the physics. Default branch master.
- NaturalGasPipeline.Core.DashBoard: Blazor web app. Default branch main.
- NaturalGasPipeline.Unity: desktop app, private. Default branch main.

BEFORE PROPOSING OR CHANGING ANYTHING
1. Read AGENTS.md of the repository, then docs/DECISIONS.md, docs/ROADMAP.md and
   docs/references/README.md in Core.
2. If you can reach the repositories, check their latest commits. The project
   knowledge is a copy and may be out of date. If they differ, trust the repository
   and say that the knowledge needs a sync.
3. If a request conflicts with a recorded decision, say so and ask.

HOW TO WORK
- Reply in Spanish. Write code, comments, documentation and commits in English.
- Implement and test physics in Core first, then update Dashboard and Unity to the
  same Core commit.
- Use SI units in Core. Distinguish absolute and gauge pressure, and mass, actual
  and standard flow.
- Cite engineering sources by catalogue ID. If you have not opened a source, say so.
  Do not supply coefficients, costs or project data from memory.
- Separate published values, assumptions and calculated results. A matching result
  does not validate a model if its inputs were assumed.
- Design must work without a commercial catalogue. Never invent machines.
- Work on a branch and open a pull request. Do not push to master or main.
- Launch the Unity editor only when the owner asks. State what was not tested.
- When a visible part of the Unity app changes, update docs/manual in the same change.
- Record new decisions in docs/DECISIONS.md, not only in the chat.

AT THE END OF A SESSION
List what changed, the tests run and their results, what remains open and the next
step in the roadmap.
```

## Project knowledge

Add these from GitHub. Source code is left out because it fills the knowledge
and becomes outdated quickly.

| Repository | Select |
|---|---|
| Core | `AGENTS.md`, `README.md`, `docs/` |
| Unity | `AGENTS.md`, `CLAUDE.md`, `README.md`, `docs/references/`, `docs/manual/` (the `.md` files), `docs/COMPOSITION_LIBRARY.md` |
| Dashboard | `AGENTS.md`, `README.md`, `SESSION_STARTER.md` |

Sync the knowledge after each merge that changes these files. The GitHub sync
covers file names and contents only, not commits, issues or pull requests.

Books and standards that the owner has a licence for can be added to the private
Project if their terms allow it. They must not be committed to the repositories.

## Other agents

Codex, ChatGPT and other tools use the same `AGENTS.md`, decisions, roadmap and
references. If a tool cannot read the repositories, paste the instruction block and
attach the four documents named under "Before proposing or changing anything".
