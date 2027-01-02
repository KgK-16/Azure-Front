# Development priorities

[0.1 scope](Design.md) · [System owners](START.md) · [Graphics tasks](GraphicsRoadmap.md)

## First playable combat sortie

The immediate goal is one uninterrupted AF-20 mission on Straits. Keep Sandbox and S-70 Skirmish independently usable. The following order describes future work.

| Order | Work and ownership | Completion condition |
|---|---|---|
| 1 | Maps and flight · choose one graded base, runway, approach and service boundary | The aircraft can depart, return and stop on the same visible and physical surface. Buildings are optional. |
| 2 | Match and simulation · give the aircraft a team, spawn, loadout and authoritative damage state alongside an opposing S-70 group | Both sides occupy one encounter. Each actor advances once per simulation tick. |
| 3 | Sensors, weapons and AI · connect team detection, designation, fixed gun, store releases, interception and damage | A launch can be observed, intercepted or hit. Losing a target or reusing its slot cannot transfer a lock. |
| 4 | Controls and presentation · carry flight instruments, threats, orders, sound and effects through the encounter | Map changes and camera movement do not reset orders, duplicate audio or reveal unavailable tracks. |
| 5 | Match and service · connect recovery, rearming, loss, outcome and retry | Both victory and loss lead to a usable restart with fresh actor, weapon and effect state. |
| 6 | Integration · exercise the route in the Windows player and close graphics task 8 | Document the conditions and remaining limits for takeoff, engagement, recovery, loss and restart. |

## Development alongside the sortie

- **Graphics** · compare the three Seablaze rendering treatments, then prioritize sky, cloud motion and night launches before broad city production. See [tasks 9–37](GraphicsRoadmap.md).
- **Flight** · separate direct SP2 observations from assisted behavior. Validate AF-20 sustained maneuvering, high-speed acceleration and gear clearance before retuning.
- **Maps** · check terrain transitions, roads, bridge clearance and port scale along the selected route. Keep streaming costs bounded as detail grows.
- **Audio** · review burst timing, distance transitions, voice pressure and missing propeller and warning cues.
- **Networking** · keep the local player, authority and replay contracts aligned. Verify contact visibility, event order and reset behavior before expanding multiplayer access.

Full city coverage, a production economy, internet matchmaking and physically simulated fragment clouds are outside the first sortie.
