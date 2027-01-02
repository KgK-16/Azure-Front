# Simulation, presentation and transport

The 0.2.5 review identified cross-dependencies between the HUD, scenario setup and simulation. The default path retains Unity physics, gun tables and a 50 Hz cadence. Open-water matches can run their physics without a loaded scene. Separating project assemblies makes dependency cycles visible to the compiler. This is a local revision of 0.2.5.

## Ownership

| Assembly | Owns | Project dependencies |
| --- | --- | --- |
| AzureFront.Core | Clock, terrain contract, site and unit identities | None |
| AzureFront.Data | Module, mount and unit definitions, inspector tuning | Core |
| AzureFront.Sim | Flight, fire control, impacts, tracks, AI, scenarios, battle steps | Core, Data |
| AzureFront.Net | Transport, protocol, input and state codecs, shot reconstruction | Core, Data, Sim |
| AzureFront.Server | Host input and authoritative stepping | Core, Data, Sim, Net |
| AzureFront.Audio | Match cues, DSP scheduling, voice pool, filters and mixer | None |
| AzureFront.Audio.Editor | Authoring, asset validation and isolated audio fixtures | Audio |
| AzureFront.Client | Bootstrap, input, presentation, map construction and session adapters | Core, Data, Sim, Net, Server, Audio |
| AzureFront.Tests | Editor checks, import and build entry points | All runtime assemblies |
| AzureFront.Diagnostics | Conditional shooting, grid and sphere benchmarks | Core, Data, Sim, Net, Client |
| AzureFront.Regression | Editor Test Framework fixtures | Tests, Core, Data, Sim, Client, Net |

The diagnostics assembly registers benchmark and probe delegates before scene load in the Editor or with AF_DIAGNOSTICS. ProbeHooks provides the client boundary. Editor-only measurements use the same diagnostics assembly. The normal player excludes the implementations and hook types. BattleTape records team-filtered snapshots and event data through the same codec used by local fleet guests. [Local sessions](../Areas/09.md) describe the playback limits.

[LaunchRequest](../../Assets/AzureFront/Lab/LaunchRequest.cs) queues one scene transition. The queue is consumed exactly once, including redirects from the build's Fjord entry scene. The [session adapters](../../Assets/AzureFront/Lab/Sessions.cs) separate range, Skirmish, local pair and fighter lifecycles. The host can run in the Windows player without rendering. Fighter flight retains its station solver and local combat adapter. Terrain construction, collision proxies, rigidbodies, resource loading and scene lifetime still use Unity.

[CombatAudioBridge](../../Assets/AzureFront/Lab/CombatAudioBridge.cs) is the adapter between simulation values and the independent [audio module](../Audio.md). Camera movement affects direction and active burst levels. It never advances combat. The server requires no audio bank, clip or listener.

## Fixed step and data lifetime

[BattleWorld](../../Assets/AzureFront/Match/BattleWorld.cs) clears the completed event batch, samples ship poses, observes contacts and calculates orders. LocalCombat applies services and stores. The ship loop sets forces and gun commands. FireRange resolves weapon motion, projectile contacts, damage and sound cues before match resolution. In the default mode Unity integrates the rigidbodies separately. The independent backend advances motion inside the step. Finishing a match freezes the bodies. A network guest receives snapshots and skips the authority step.

The world snapshot borrows the current pose array and combat frame. Consumers must copy values they retain across steps. EventBuffer spans a single step and preserves events raised before the projectile phase. The HUD receives a reusable projection of allied state, orders and detected enemies. Sound playback schedules arrivals independently of step frequency.

The S-70 definition supplies module geometry and health. A part stores a slot and generation and resolves through UnitStore before damage. Four engine values in FlightState project the current ship for rendering and transmission. Reusing an ordnance slot creates a new contact identity and invalidates previous designations. All hit volumes resolve to UnitState for damage. Airframe callbacks, turret loss, plate repair and projectile removal remain domain-specific effects. Additional vehicle classes require their own motion and presentation integration.

## Open-water simulation

[BattleWorld.OpenWater](../../Assets/AzureFront/Match/BattleWorld.cs) receives a configured ocean match and two loaded profiles. It constructs simulation state without GameObjects, scene transforms, rigidbodies or a PhysicsScene. [CarrierMotion](../../Assets/AzureFront/Flight/CarrierMotion.cs) accumulates the same thrust, drag and torque as the normal ship step. [OpenWaterContacts](../../Assets/AzureFront/Match/OpenWaterContacts.cs) resolves sea and hull contacts using oriented boxes. [FreeContacts](../../Assets/AzureFront/Combat/FreeContacts.cs) uses moving module boxes and projectile spheres and shares the normal impact and penetration rules. Rendering reads poses after the step.

This backend requires Unity math and loaded tuning and ballistic resources. The launcher still loads a scene for the camera, map and HUD. The separate integrator approximates inertia with a box, resolves contacts without friction and scans a flat list of volumes. It is restricted to open water. The regular scene path retains terrain and PhysX collision response. Equivalence and relative cost have not been measured.

## Flight prediction

[AircraftMotion](../../Assets/AzureFront/Flight/AircraftMotion.cs) uses the station solver, fuel balance, control surfaces, engine spool and pilot load with a fixed-step free-flight integrator. Both peers use this same path. The displayed body is a kinematic proxy. The regular solo path still uses the Rigidbody and wheel model. [FighterStream](../../Assets/AzureFront/Network/FighterStream.cs) reconciles the guest from server state and the unacknowledged input ring. No world damage, service requests or store launches are repeated during correction.

## Cost boundaries

- The fleet planner schedules reservations at 25-tick intervals by default. Per-pilot tactical cadence remains configurable. Steering applies the current request each tick. [Orders and routes](Duel.md) document the route costs.
- Sensors update fixed carriers and registered projectiles. Only live area jammers enter the interference list. A carrier grid shortlists nearby ships for each visible missile, including threats aimed at other allies. Packed groups can still produce many comparisons.
- Blast queries reuse the conservative contact grid. Exact closest-point, armour and occlusion checks follow the spatial filter. Alternative diagnostic search modes retain the exhaustive path.
- The small single-aircraft panel job runs synchronously. The terrain uploader reuses a 128-row strip and handles the last row separately. This bounds the temporary height array, independent of Unity terrain storage and the source bytes.
- [Cloud reconstruction](Clouds.md) applies to the two lower quality levels. [Local pair](../Areas/09.md) describes the binary protocol and visibility boundary.

## Scope of the local review

| Review section | Implementation and boundaries |
| --- | --- |
| 6.1 | Session adapters share the server step. Scene creation and presentation still use FlightLab. Open-water physics can run independently of the scene. |
| 6.2 | Ship, ground, aircraft, plate and ordnance hits share module health. Motion models and art consume type-specific projections. |
| 6.3 to 6.6 | [Weapons](../Areas/02.md) and [sensors](../Areas/03.md) document penetration, blast shielding and falloff, engagement gates, adaptive scans and guidance. |
| 6.7 | [Fleet decisions](../Areas/04.md) combine a commander, captains and steering. Some avoidance decisions still use the captain interval. |
| 6.8 | [Local networking](../Areas/09.md) includes four guest slots, team visibility, compact launch events and playback. Paired fighters support local prediction and rollback. |
| 6.9 and 6.10 | [HUD](../Areas/07.md), [audio](../Areas/08.md) and [maps](../Areas/06.md) cover the presentation pass. Styling still includes code-defined values. |
| 7 | Spatial filtering, sparse walks, batched visibility and bounded work reduce selected costs. No measured speedup is implied. |
| 8 | EditorConfig and the separate diagnostic and regression assemblies are present. The game and tool C# sources were formatted, including guarded code. Some production partial classes and grouped assertions remain. |
| 9 | [Build and verification history](../Areas/10.md) distinguishes compilation from the incomplete acceptance runs. |

## Evidence and limits

See [build verification](../Areas/10.md). Assembly compilation establishes the dependency graph. It provides no measurement of frame time, combat parity, client recovery, steering quality or cloud appearance. No match-size increase or internet service is implied.
