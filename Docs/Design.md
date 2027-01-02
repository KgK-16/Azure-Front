# Azure Front 0.1 · game rules

Azure Front is a flight and fleet combat prototype in the ASCW setting. [Controls](../README.md) describe player actions. [Architecture](Decisions/Architecture.md) identifies the implementation boundaries.

## Playable scope

| Mode | Available | Boundary |
|---|---|---|
| Sandbox | S-70 Spear, XFA Recon or AF-20 Seablaze on Fjord, Sunrise Ocean or Straits | One piloted vehicle with local training and service |
| Quick battle | Two formations of three S-70s | Ship combat |
| Custom Skirmish | One to eight S-70s per team, seeded deployment, AI and sensor settings | Aircraft cannot join the fleet battle |
| Local sessions | Paired flight, ship sessions, fleet seats and replay through launch flags | Matching builds on one machine. Multiplayer menu locked |

Sunrise Ocean supplies the empty menu background. [Map packages](Maps.md) control terrain and entry points. Straits has roads, bridges, closed tunnel portals and graded sites. A graded airfield or port does not grant service or production.

## Simulation and content

Use metres, kilograms and seconds. Y points up, Z north and X east. Sea level is zero. At 50 Hz the authority steps motion and resolves hits. Rendering, input and sound consume state without deciding the result.

Add compatible variants through the [vehicle](Fighter/Vehicles.md) and [weapon](Weapons.md) registries. A new operating principle requires shared code. Hardpoints accept the union of explicitly allowed IDs and matching tags. Uniform kits must fit every station. Gun feeds and countermeasures have separate bindings.

## Flight

- **S-70 Spear** weighs 4,000 t at its loaded reference. Four turbines and four independently positioned lift modules act on a 98.15 m hull. Level flight balances at 275 km/h. The altitude command is capped at 3,000 m. Failure removes the corresponding force. See [forces and contacts](Decisions/Flight.md) and [mount positions](Fighter/Transfers.md).
- **XFA Recon** uses [keyboard or mouse guidance](Fighter/Foundation.md), optional incidence protection and a contra-rotating propeller assembly. Five surfaces, propulsion and the body contribute seven loads. Recon relies on optics.
- **AF-20 Seablaze** uses [direct keyboard control](FighterChecks/Seablaze.md) with manual flaps and gear. Its flight fit has no automatic trim, FBW or incidence limiter.

Both aircraft accumulate pilot exposure from +7 g and −4 g. Sustained loads progressively affect vision and can interrupt control. S-70 disables this response. [Pilot settings](Fighter/Vehicles.md) are independent of FBW.

## Detection and orders

Use mass centers for both ends of a detection line. The default proximity rule detects within 5 km even through obstacles. Spear and AF-20 search at 100 and 60 km times radar signature and environmental modifiers. Spear, AF-20 and Recon signatures are 1, 0.8 and 0.4. Check radar, optics and proximity together using a priority queue with a bounded ray budget. Optical detection accounts for size, emissions, horizon, weather and terrain. Share tracks across the team, fading them after missed returns and clearing destroyed targets. Rendering and detection are separate.

A carrier has a shared most-recent-first target stack. Designation assigns the current group. Each group retains its target and automatic fire permission across switches. Guns lead the target mass center. Loss suspends fire and extrapolates from the last observation. Recovery restores authorized fire. Destruction removes the target. See [PvE Skirmish](Decisions/Duel.md) for controls and tuning.

A chart move order requests the current altitude with at least 100 m clearance over the destination and a ceiling set by the ship. The player can adjust requested altitude or assign a target without changing the route. AI evaluates threats, evasion and refit. The player can command surviving allies after losing the local ship. See [fleet behavior](Decisions/Duel.md).

## Combat and service

S-70 defaults to 9,000 hull HP, a twin 203 mm battery, a 20 mm CIWS and 16 ASM-11 cells. Main barrels alternate every 6.5 seconds at default settings. The CIWS can fire once per physics tick. AF-20 carries a fixed gun, two infrared missiles and six active radar missiles. Recon starts with empty racks.

A missile salvo launches one missile per eligible selected target. S-70 local player launches are spaced four seconds apart. F cycles main guns, CIWS and missiles. Space in missile mode snapshots the selection and queues a salvo. Local salvo allocation uses most recent designations first and skips incompatible or empty cells. Automatic fire persists when switching groups. Player CIWS only attacks targets selected in the world or on the map. IR distraction can interrupt tracking. Only the original designation can be reacquired.

Aircraft stores remain expended until service. Only external stores add exposed drag and radar signature. A loaded silo contributes mass. Its reserve round is weightless. Gun ammunition and radar power are counted separately. Flares can interrupt infrared tracking. See [weapon configuration](Weapons.md) and [guidance and damage](Decisions/Projectiles.md).

## Battle outcome

Each side starts with its own configured hull pool. Elimination ends combat. The time limit compares survivors. If neither side has hull-penetrating ammunition and no rounds remain in flight, compare remaining hull HP as a share of each side’s initial total. Equal scores draw. Weapon damage scales shell and warhead damage to ships. AI ships return for ammunition near 15 percent AP and retain their orders. This service does not repair the hull. See [encounter rules](Decisions/Duel.md).

An untimed battle with prior hull loss also resolves by remaining hull fraction after ten minutes without a change in total hull HP. Equal scores draw. See [development priorities](Roadmap.md) for the combined sortie.
