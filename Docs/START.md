# Azure Front 0.1 · developer guide

Unity 6000.3.28f1 · URP · Windows x64 · 50 Hz simulation

## Start here

| Question | Read |
|---|---|
| How do I build and play? | [README](../README.md) and [build requirements](Areas/10.md) |
| What works in 0.1? | [Current game rules](Design.md) and [system ownership](Decisions/Architecture.md) |
| How do I add content? | [Vehicles](Fighter/Vehicles.md), [weapons](Weapons.md), [maps](Maps.md) and [audio](Audio.md) |
| What comes next? | [Development priorities](Roadmap.md) and [graphics tasks 1–37](GraphicsRoadmap.md) |
| How should it look? | [Art direction](VisualStyle.md) and [current rendering](Decisions/Rendering.md) |

Use paths relative to the repository root. Area notes abbreviate Assets/AzureFront/. The working tree, registered resources and project settings define current behavior. A planned feature belongs in the roadmap until it is implemented.

## Find your area

Start with the owner and follow its dependencies.

| ID | Area | Responsibility |
|---|---|---|
| 00 | [Project and design](Areas/00.md) | Rules, balance, priorities, integration and releases |
| 01 | [Flight and controls](Areas/01.md) | Mass, forces, turbines, lift chambers and assist |
| 02 | [Weapons and damage](Areas/02.md) | Guns, projectiles, missiles, bombs, armor and damage |
| 03 | [Sensors and targeting](Areas/03.md) | Detection, tracking, designation and loss of lock |
| 04 | [AI and RTS orders](Areas/04.md) | Autonomy, navigation, commands and possession |
| 05 | [Match and bases](Areas/05.md) | Teams, spawns, economy, logistics, loadouts and victory |
| 06 | [Maps and environment](Areas/06.md) | Terrain, sites, water, sky, lighting and shaders |
| 07 | [Interface and camera](Areas/07.md) | HUD, chart, menus, camera and input |
| 08 | [Models, effects and audio](Areas/08.md) | Geometry, materials, animation, LOD, effects and sound |
| 09 | [Multiplayer](Areas/09.md) | Protocol, state, host authority and bandwidth |
| 10 | [Tests and builds](Areas/10.md) | Regression tests, profiling, builds and documentation checks |

## Planner and Executor workflow

Follow [project rules](../AGENTS.md). Use one editor per task. Check Git status and the affected area notes before changing shared files.

- **Planner** discusses the goal in the user's language. For a planning request, deliver an English brief with the approved scope, exclusions, source paths, dependencies, acceptance criteria and deliverables. Leave implementation to the Executor.
- **Executor** implements the approved scope. Keep code, comments, project content and reports in English. Check both ends of changed contracts. Report concrete limits and distinguish observed behavior from planned work.

## Review and handoff

1. Run `python -B -X utf8 Tools/CheckDocs.py` from the root. Review the changed sources, including untracked content. The checker uses each area's sources comment. It checks local links, simple heading fragments, Unity sidecars and GUID uniqueness.
2. Keep the current contract and its limitations in one owning document. Link to it from the affected areas. Update README for controls, Design for game rules and this index for scope or version. Keep implementation history in Git.
3. Review the diff. Accept only reviewed areas with a single writer, for example `python -B -X utf8 Tools/CheckDocs.py --accept 02 07`. Run again without arguments. Fingerprints and links cannot verify gameplay.
4. For game changes deliver the [Windows build](Areas/10.md). Report the checks actually performed. A new publication requires a separate explicit request.
