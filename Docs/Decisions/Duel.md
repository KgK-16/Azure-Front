# PvE Skirmish

## Scope and coordinates

Quick battle starts two formations of three S-70s at a random bearing and midpoint. Opposite rows start 15 km apart with 2.6 km lateral spacing. All start 650 m above the highest sampled point on the three connecting segments. Team elimination ends the encounter. Each ship has 9,000 hull HP. The internal FjordDuel name and -afDuel switch remain compatible.

## Custom lobby

[SkirmishLobby](../../Assets/AzureFront/Lab/SkirmishLobby.cs) offers Deployment and two fleet tabs. [SkirmishRules](../../Assets/AzureFront/Match/SkirmishRules.cs) validates the settings, calculates both preview and spawn offsets and serializes the last custom launch to AzureFront.Skirmish.v1. Quick battle and the focused lobby probe bypass writes. A restart passes the same rules across the scene change.

Slot zero is the player. Friendly IDs end before Side, enemy IDs run from Side through Count minus one. The two sides can differ in size from one to eight ships. The formation bounding box constrains the random midpoint. Column spacing is reduced when needed to fit the 73 km deployment area. Clearance above sampled ground is capped at the 3 km flight ceiling except for minimum spawn safety. Ocean has a zero surface and no terrain collider.

The two SpearSetup copies own hull HP, engine HP and maximum speed for this match only. FireRange applies the target's armor, the shooter's damage multiplier, friendly damage policy and the main reload period. Friendly shells can still collide when friendly damage is disabled. A timed game compares live counts, independent of initial size. No limit uses elimination only.

## Orders and steering

[FlightLab](../../Assets/AzureFront/Lab/FlightLab.cs) handles the shared command toggle and chart input. Left-clicking terrain sends a current-altitude order. Hold RMB at the intended point and use the wheel to preview a 100 m step from the selected ship's actual altitude, bounded by 100 m above the higher of sea level and destination terrain, up to the ship ceiling. Release RMB to commit or click LMB to cancel. A separate attack assignment persists through temporary detection loss until destruction or replacement. It cannot change the destination.

[SpearPilot](../../Assets/AzureFront/AI/SpearPilot.cs) staggers AI decisions by ship ID and the selected interval (five ticks by default). A battery counter increase identifies actual fire at a designated contact. Main fire extends evasion for 30 s, CIWS for 5 s. In Attacker mode a detected attacker takes priority over nearest-contact selection unless explicitly ordered otherwise. A phase offset per ship combines curved heading changes with alternating turns. Ordered routes taper evasion on approach and turn broadside to slow down. Heading, altitude and power axes track the last tactical decision at 50 Hz. Horizontal speed drives braking. Terrain clearance can temporarily override altitude. On Fjord each segment includes all supporting terrain vertices. Insufficient clearance on the next 12 seconds of drift or 1,100 m of course calls for idle power. Drift up to 60 seconds ahead can request an earlier climb based on the configured climb rate. This is a straight-line estimate and cannot guarantee avoidance after a late order. There is no global pathfinder or formation collision planner.

[HudDuel](../../Assets/AzureFront/Lab/HudDuel.cs) reuses the same label slots and a single UI Toolkit drawing layer for map and camera projections. Green curves use a steering control point, so they are estimates. Dotted links only end at detected hostiles. Ally telemetry refreshes at most five times per second. Marker scale is independent of the instrument scale and defaults to 100% for older saved profiles.

The S-70 rigidbody origin is its mass center. [FjordDuel](../../Assets/AzureFront/Match/FjordDuel.cs) passes that position and linear velocity to detection. Neither sensor uses the camera, aerial or bridge. LOS is center to center. Each barrel leads the target mass center from its own muzzle. Physical impacts can still strike a different module first.

## Sensor policy

[DetectionManager](../../Assets/AzureFront/Sensors/DetectionManager.cs) uses stable slots for the encounter. Slots below the observer count also own sensors. Fill the unit and sensor arrays before stepping. Keep team membership fixed. A team contact stays live while any observer reports it. Only team tracks cross into AI, HUD and fire control. After loss the track advances from its last known velocity and cannot authorize shots.

Every target has one stable phase in a 200-tick cycle (four simulation seconds). Interleave the fleets and use floor(slot * 200 / count). At its phase, evaluate all live hostile observers for radar, optical and guaranteed proximity together. Default proximity is 5 km inclusive through obstacles. Detection by any observer keeps the target visible to that team until its next phase, even behind cover or after observer loss. Position and velocity remain live at 50 Hz while visible. Destruction immediately clears visibility. A brief flash only matters if a check overlaps it. A beam must clear terrain for a warning, even if its echo is too weak. The map shows the latest incoming bearing from the receiver toward the emitter. Yellow means radar detection, gray means illumination only. The arrow fades over the subsequent scan interval.

| Profile | Base signature | Radar |
|---|---:|---:|
| S-70 Spear | 1 | 100 km |
| Seablade | 0.8 | 60 km |
| Recon | 0.4 | None assigned |
| Missile | 0.1 | None |
| Bomb | 0.05 | None |

These are defaults. Lower means harder to detect. Add stores and activity to base signature. Multiply range by signature, the strongest applicable friendly jamming protection and a 0.45 factor below 50 m above terrain or water. Default radar coverage is circular with an 80 degree elevation limit. Optical range is 12 km times visible size adjusted for camouflage, emissions and weather, with a spherical Earth horizon. A gun flash adds 0.3 for 0.4 s. Optical tuning, ordnance signatures and Recon sensor absence are provisional. Stores, radar activity penalties, weather and ECM have inputs only. The skirmish spawns no aircraft or interceptable ordnance.

Work is grouped by target. Sample height and interference once for that target, then evaluate observers with squared range and horizon gates. A terrain ray is shared by radar and optics. The fixed cadence replaces the lobby search and tracking fields, including in previously saved presets.

## Aiming and firing

[WeaponControlSystem](../../Assets/AzureFront/Combat/WeaponControlSystem.cs) owns the deduplicated carrier stack and the selected group. Popping reassigns the active group and any group that held the removed target. Other assignments and permissions persist. Pruning a dead contact falls back to the newest survivor. All detected hostile tracks can be designated independently.

[BallisticTurret](../../Assets/AzureFront/Combat/BallisticTurret.cs) seeds time with range divided by muzzle speed and drop with half gravity times time squared. Two prediction passes reuse the previous solution while tracking. The existing quadratic drag is significant at 15 km. Solve the launch speed along the compensated direction with the inherited muzzle velocity included once. For gravity-free APDS the time follows the exponential distance law. For 203 mm the inverse horizontal speed ratio accumulates with distance. Its integral gives flight time and its square weighted by remaining distance gives drop. Twelve fixed Simpson strips approximate these integrals without test projectiles. The solution assumes constant target velocity. Large residuals, excessive flight time, mount limits, angular error, lost detection, hold fire and reload all block release.

[FireRange](../../Assets/AzureFront/Combat/FireRange.cs) owns one projectile manager per simulated world so editor scenes cannot share shots. Both batteries tick their clocks once per physics step and may fire together. Shells are pooled value slots in a swap-removed list. The [existing collision path](Projectiles.md) sweeps the traveled segment against shortlisted colliders, water and terrain. Visuals reuse one dynamic mesh and preallocated vertex buffers for traces, flashes and impacts. No shell rigidbodies or per-shot prefab instances are required. Buffers can grow under larger workloads. Legacy HUD text formatting still allocates.

## Turret hierarchy in Unity

1. Place an empty yaw transform under the hull at GunMount.Axis, with local +Z forward, +Y up, unit scale and zero rest rotation.
2. Add an elevation child at local (0, 0, Offset). Drive yaw around local Y and negative elevation around local X. Place barrel meshes below this child.
3. Put muzzle markers at local Z equal to Length, with X offsets of -0.96 and +0.96 m for the twins or zero for CIWS. Keep art offsets beneath the pivots.
4. Match the geometry to [GunMount](../../Assets/AzureFront/Flight/GunMount.cs). [SpearModel](../../Assets/AzureFront/Lab/SpearModel.cs) builds this hierarchy at runtime. The solver uses numeric pivots and needs no inspector component on each barrel.
