# Azure Front developer guide

Publish a version and its documentation to [Azure Front on GitHub](https://github.com/KgK-16/Azure-Front) only when the user explicitly requests publication of that version. Each new upload requires a fresh request. Never push, publish tags or create releases automatically.

**0.2.5 · Sunrise Ocean** · Unity 6000.3.28f1 · URP · Windows x64. Azure Front is an original game in the ASCW setting. The main menu opens on an empty Sunrise Ocean. Sandbox offers Fjord, Sunrise Ocean, [Straits](Decisions/Straits.md) with its road and harbor network, and the test range. Multiplayer is locked in the menu. The prototype supports manual flight and gunnery with S-70 Spear on the registered maps and a test range, solo or in two processes on one PC. Solo Sandbox also offers [XFA Seablade 6.1](Fighter/Guide.md) and [XFA Recon](Fighter/Transfers.md) with [keyboard-first FBW](Fighter/Foundation.md), optional mouse guidance and retractable gear in all three scenes. [AF-20 Seablaze](FighterChecks/Seablaze.md) is a separate direct-keyboard option in solo Sandbox. The [vehicle registry](Fighter/Vehicles.md) supplies Sandbox choices, flight profiles and range targets. Singleplayer includes [custom PvE Skirmish](Decisions/Duel.md) on registered maps, 3v3 Quick battle and Sandbox. Local S-70 fleets support up to eight ships per side, chart orders, evasive AI and automatic gun groups. S-70 includes ASM-11 deck launches, local missile smoke and [layered gun and flight audio](Audio.md). The [weapon registry](Weapons.md) binds ammunition and batteries to carriers. Local play includes [ordnance, IR training and service zones](Areas/02.md). Skirmish supports seeded restarts, AI resupply and ammunition exhaustion. [Review corrections](Areas/10.md) cover the 0.2.5 build. Production and working base buildings remain in design.

[Architecture](Decisions/Architecture.md) covers the seven player assemblies, Editor assemblies, session routing and borrowed step data. Open-water simulation, local fleet sessions, paired fighter flight and recordings use the [launch flags](../README.md). The solo ship range includes a moving tank and a depot. The local pair requires [protocol 3](Areas/09.md) on both sides. The [render review](Decisions/Rendering.md) covers the common camera, road visibility and effect submission. Player probes and benches require the AF_DIAGNOSTICS scripting define. Normal Windows builds exclude them.

[Visual direction](VisualStyle.md) defines the look of ASCW. The [graphics implementation plan](GraphicsRoadmap.md) lists priorities, dependencies and acceptance checks.

[First combat sortie roadmap](Roadmap.md) tracks the proposed January milestone and its acceptance criteria.

## Planner and Executor workflow

Use the shared project at `C:/My Projects/Azure Front`. Either account can plan or execute any task. Area numbers identify subjects. The user chooses the active chat and passes work between chats. Keep one active editor per task. Never assume another chat has stopped or that its messages are available.

### Planner

Discuss the task in the user's language. Check the current files and relevant area notes. Separate approved decisions from ideas. Resolve questions that affect implementation and return a self-contained English brief for the user to pass to the Executor. Stop there unless the user requests implementation. Do not edit project files during planning unless asked.

```text
Role: Executor
Area and task:
Approved outcome:
Scope and exclusions:
Relevant files, references and dependencies:
Acceptance criteria:
Deliverables:
```

Include the actual decisions and project-relative reference paths. Avoid instructions that depend on reading a previous conversation. For visual work specify the scene, camera, lighting and what to compare. For technical work specify observable behavior, relevant edge cases.

### Executor

Read the brief, [project rules](../AGENTS.md) and affected area notes. Check the working tree before changing it. Implement the approved scope, fix known failures and complete the review and handoff below. Choose routine implementation details independently. If a design decision is missing, isolate the blocked part and report the precise question. Continue independent approved work.

Keep code comments short and in English. Explain non-obvious intent or constraints next to the relevant code. Keep detailed rationale in decision notes. Follow the project testing policy in AGENTS.md. Omit routine test plans from briefs.

### Resume and close

When changing chats or accounts, start from the brief and current files. Check pending changes, including untracked assets, against the latest area notes. Resume from the first unmet criterion. If interrupted, record the last verified step, unfinished work and next check in the affected area note when possible. Treat unverified changes as pending.

After implementation, update the affected area notes in English with what changed, relevant paths, dependencies, available results and remaining limits. Replace stale progress notes. Report the result in English with links to the evidence and deliverables. The next chat should be able to continue without a transcript.

## Find your area

Start with one area. Its number matches the project chat. Source paths in area notes start at Assets/AzureFront/ unless they name a repository folder. Check the working tree for changes since the last review.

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

## Sources of truth

- **Current behavior** comes from files on disk, including untracked assets. At the initial review, Git commit 5c860b6 covered only 0.2.3. Check status before switching branches, packaging or handing off.
- **Design** is recorded in [game rules](Design.md). A later explicit user decision supersedes earlier requirements. Open questions and proposals require a decision.
- [Controls and launch](../README.md) · [Map packages](Maps.md) · [Fjord data](Fjord.md) · [shooting benchmark](ShootingBench.md) · [flight decisions](Decisions/Flight.md) · [projectile decisions](Decisions/Projectiles.md) · [hybrid benchmark](HybridBench.md). Measurements apply to the stated test conditions.
- Use meters, kilograms and seconds. +Y is up, sea level is Y=0, +Z north, +X east. Keep physics at 50 Hz unless explicitly changed. The host resolves motion and damage. Clients send intent. A failed component loses its force contribution and the remaining forces determine the outcome.

## Review and handoff

From the repository root, run `python -B -X utf8 Tools/CheckDocs.py`. It reads tracked and untracked files from disk. Changed fingerprints indicate areas to review. It checks local Markdown links and repository-relative Docs/*.md references in C# and shaders. It flags Cyrillic text in project sources and docs as a translation reminder. A clean report cannot establish semantic correctness, build success or exclusive access.

After checking the diff, updating the area note, run e.g. `python -B -X utf8 Tools/CheckDocs.py --accept 02` for weapons. Run again without arguments. Confirm only changes you reviewed. Assign new paths in the area's `sources` comment. Review every affected area for shared files. Serialize writes to Reviewed.json.

In the area note, retain the change, affected contracts, test results and unresolved limits. Remove obsolete caveats. Save important assets and rationale in the project before closing a temporary chat. Chat history does not synchronize automatically. A new chat can start from an area number and a task.
