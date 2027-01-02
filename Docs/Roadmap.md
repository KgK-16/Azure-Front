# Azure Front | First combat sortie

Planning baseline 1 January 2027. Target a playable Windows prototype by the end of 18 January, with 19 January reserved for the one-month review. This is a proposed scope and sequence. Dates are targets, not evidence of delivery. The current version stays unchanged.

## What the player gets

Choose Singleplayer, read a brief, take off from a marked Fjord runway in an AF-20 Seablaze, find a hostile S-70 Spear, attack under return fire, see the consequences and return to land. Show the outcome and allow retry or exit. The player should be able to understand the mission without developer flags, debug keys or an explanation from the author.

Proposed objective: stop one hostile ship from reaching a defended site. Destruction or a sustained loss of propulsion before the boundary counts as stopping it. Track the pilot outcome separately. A stopped ship and a lost aircraft is a partial success. An intact ship crossing the boundary or a pilot lost before stopping it is a failure. Resolve simultaneous events in one simulation step before scoring. A time limit ends stalled missions. Show objective state, home bearing, remaining weapons and cause of failure. Allow an early return and another sortie if supplies permit.

## Starting evidence and dependencies

- [FlightLab](../Assets/AzureFront/Lab/FlightLab.cs) routes fleet Skirmish and fighter play separately. [FighterLab](../Assets/AzureFront/Lab/FighterLab.cs) creates its own [LocalCombat](../Assets/AzureFront/Match/LocalCombat.cs). Sharing a class does not yet give them a shared battle.
- [AF-20](../Assets/AzureFront/Lab/Resources/Vehicles/af20.json) has eight external mounts. Two BlazeIR and six BlazeAR are the current defaults. Compatibility with Glide and Bomb does not prove that one sortie can stop a ship. Resolve loadout, damage and repeat attack feasibility before locking the objective.
- [Fjord](Areas/06.md) has terrain, four airfields and four forward sites. Pick a corridor with a usable approach, plausible sight lines and a recognizable landmark. The separate test runway does not establish a working Fjord landing.
- Reuse the [simulation boundaries](Decisions/Architecture.md), [registered weapons](Weapons.md), [contacts and HUD](Areas/07.md) and [sound events](Audio.md). Keep direct AF-20 controls, 50 Hz physics and existing Sandbox and Skirmish entry points.

## Calendar and exit conditions

| Dates in January | Work in dependency order | Evidence required to close |
|---|---|---|
| 1-3 | 00/01/02/03/05. Give one local session ownership of the aircraft and ship, sensor teams, collisions, damage, clocks and restart. Remove assumptions that every participant is a ship or that the only opponent is a trainer. Start in the air for integration. | Both entities exist in one battle. Both can detect and damage the other under the normal rules. One fixed step advances combat once. |
| 4-6 | 02/03/04/07. Connect target selection, stores, ship response, interception, damage and feedback. Choose a viable registered loadout and an achievable objective. | Player actions can affect the outcome. A miss, interception and damaging hit are distinguishable. The aircraft can be lost. No scripted guaranteed hit or victory. |
| 7-10 | 01/05/06. Finish one Fjord route, runway alignment, ground contact, takeoff, landing and service. Bind ship route, defended site and return point to mission data. | Ground start and safe return work on the same terrain. A crash differs from touchdown. An exhausted aircraft can land and rearm. |
| 11-13 | 05/07/08. Connect the menu, briefing, tactical view, home cue, result and restart. Finish the graphics baseline below. | A complete playable sortie is available from the menu. Failure and partial success have explicit outcomes. Restart clears old contacts, shots, audio and effects. |
| 14-16 | 00/10. Freeze features. Close duplicate state ownership, obsolete branches and debug dependencies in the touched systems. Resolve crashes, soft locks, stale state, incorrect damage and input conflicts first. | Known blockers are resolved or recorded as preventing acceptance. Document the actual remaining limitations and the evidence for each completed step. |
| 17-18 | 00/10. Reserve for corrections, Windows packaging, documentation and rollback to the last usable build if needed. | A dated candidate with its companion files, controls, known issues and a clear statement of which outcomes have actually been observed. |
| 19 | Milestone review. | Decide whether the sortie is playable and which constraints to address next. No automatic publication. |

The code foundation is complete for this milestone when one owner advances each system, the active session owns participant identities and cleanup, supported content is configured through data, rendering consumes state without changing the outcome, and a fresh run needs no editor-only services. Keep a working fallback until its replacement is established. Avoid unrelated rewrites during the freeze.

## Graphics baseline and damage

The [graphics implementation plan](GraphicsRoadmap.md) expands this baseline. Apply only the route-specific parts of steps 1–8 here. The [visual guide](VisualStyle.md) uses Seablade on Straits for comparison while this sortie retains AF-20 Seablaze on Fjord.

Use the supplied sectional ship illustration as a reference for readable layers. It does not establish how the original game simulates them. Build original Azure Front geometry from the project's own models.

1. Establish consistent material response, lighting, scale and visibility on the runway, aircraft, ship and terrain along the route. Prioritize readable silhouettes, launch smoke, hits and distance transitions.
2. Connect existing damage state and local hit positions to reusable visual groups. Start with one S-70 propulsion assembly and adjacent hull, plus an aircraft hit indication. Avoid inferring a destroyed engine from total hull health.
3. On impact show a brief flash and fragments. Leave a local persistent scar. On actual module loss hide the outer piece, show a closed damaged interior and terminate the corresponding exhaust. A disabled weapon stops firing. One engine loss should remain distinguishable from total destruction.
4. Save persistent appearance as a function of module state. Recreate it after visibility changes without replaying the initial burst. Bound pooled debris and smoke, simplify at distance and clear on restart. Cosmetic fragments do not collide, apply damage or require replication.
5. Keep damage views consistent with collision. If the hull hit volume stays intact, use torn plating over a backing surface. Reserve large through-holes and structural breakup for geometry that can support them.

## Scope protection

If shared combat is late on 3 January, postpone new assets and polish until the two participants interact. If the route is late on 10 January, narrow the finished area to one airfield and one approach. Drop extra units, alternate objectives, elaborate effects and secondary sites first. An airborne start is useful for internal development only. If runway departure, combat, recovery or a clean retry is missing, label the build incomplete.

Do not infer playability from compilation. Follow the [project verification policy](../AGENTS.md). Record build results separately from observed gameplay. Require evidence before claiming any performance target.

## After the first milestone

- Expand replay value with a second route, mission variation, friendly support and additional usable loadouts.
- Extend the damage art pipeline to more hull sections and aircraft parts. Reuse section boundaries from original SP2 designs where appropriate.
- Expand base services, reinforcement and supply loops across the map. Revisit network support after mixed-session ownership and local outcomes are stable.
