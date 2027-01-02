# Azure Front game design

These are design decisions. See [area notes](START.md) for what ships and [the player guide](../README.md) for controls. Azure Front takes place in ASCW. The [visual direction](VisualStyle.md) is atmospheric stylized realism with restrained hard-surface vehicles, vivid skies and readable terrain at altitude. Visual quality and mission grading must preserve simulation outcomes and sensor rules. World lights remain separate from HUD contacts. Gameplay references include Nuclear Option and Broken Arrow.

## Content boundary

Add supported vehicle and weapon variants through game data. Extend shared code for new mechanics. S-70 uses timed lids and optical ShallowArc stores with cold rise, pitch-over and delayed ignition through [weapon profiles](Weapons.md).

## Loadout rules

[Weapon profiles](Weapons.md) use stable IDs. Each station accepts the union of named stores and matching tags. Uniform kits must fit every station. Gun feeds and countermeasures use separate bindings.

## Local formation flight

A separate pair of players can fly the same fighter over Sunrise Ocean. The host owns both airframes and the guest predicts its own aircraft. Each pilot can reset independently. This mode has no stores combat, runway service or fleet objectives. See [session boundaries](Areas/09.md).

## Local fleet decisions

An untimed skirmish that has already lost hull HP can end in stalemate after ten minutes without a change in total hull HP. Compare each side's remaining fraction of its starting hull HP. This uses the same scoring rule as ammunition exhaustion. The timeout is independent of remaining stores. The solo S-70 range has two ground targets with destructible modules. They are training targets without production or territory logic.

The commander distributes detected targets twice a second by default. Explicit orders and the selected attacker response have priority. Maps using supported terrain templates are registered through [external packages](Maps.md). Straits includes divided highways, two-lane roads, bridges, tunnel portals and artificial harbors. Level reservations for cities and aviation do not provide service. Route planning applies to move and service destinations on maps with terrain. It uses terrain blocks and the last observed enemy positions available when the order is planned. The captain can override the intended altitude to avoid terrain or nearby allies. See [Skirmish](Decisions/Duel.md).

## Visual direction

Use the shared [world camera policy](Decisions/Rendering.md) for depth and anti-aliasing. Keep visible particle submission independent of physical lifetime. Use URP with art-directed realism, static weather and a grade for each lighting setup. Keep the sky and aerial perspective readable from sea level to 10 km. This is a camera envelope, independent of vehicle flight limits. Combine high sky detail with static cloud volumes and baked lighting. No volumetric light shafts or vehicle wakes in clouds.

Later stages include Gerstner waves, local rain or snow, engine jets and lit combat effects with gun smoke and persistent missile trails. A distant trail can use a flat ribbon. Water impacts use splash effects without deforming the sea. Lift chambers need no special effect.

## Main menu

Open on an empty Sunrise Ocean. Singleplayer offers a configurable S-70 PvE encounter, a default three-on-three Quick battle and Sandbox. Keep Multiplayer locked. Sandbox groups maps and all current and future experimental ranges. Settings contains general game and HUD controls. Exit closes the player.

## Combat interface

Keep instrument placement, marker profiles and display defaults in game assets. A supported vehicle or missile inherits its class symbol unless an ID override is present. The tactical layer uses the local sensor picture. Layout customization affects presentation only and must preserve aim, detection and flight behavior. See [HUD authoring](Areas/07.md).

Use a fighter HUD visual language for combat information, with thin lines and nonzero adjustable opacity. Use Airborne Regular for screen titles and text, simple technical lettering for 3D instruments and shared interface ink for the HUD, menus and chart markings. Use separate configurable player, enemy, danger and ally colors. A selected incoming missile keeps its threat pulse inside a steady player-colored frame. No outlines, glow or text shadows. Keep peripheral information anchored to the edges when HUD size changes. The left altitude tape moves past a fixed readout. Put vertical speed and normal G beside it. Show thrust percentage on the right and speed as a number in km/h. Use UI Toolkit for screen displays and menus. World-space instruments use meshes and shaders. Tracers, explosions and other physical effects belong to graphics. Derive every reading from simulation state, settings, input or measured geometry. Hide unavailable readings. Never fill gaps with decorative data or copy readings from a reference.

## Match

Two teams of 5–10 players each field roughly 100 AI vehicles per side. The player usually captains an airship or pilots another vehicle, controlling one machine per sortie. Switch after destruction or return to base. Map orders should remain available throughout. Any player may order a free allied unit. Priority between simultaneous orders remains open.

Orders include move, advance under fire, hold, escort and return. AI carries out the order, chooses targets and acts autonomously. Under direct control the player manages the weapons. Tanks remain full AI combatants. Direct control of ground units is an open question.

Each player has a personal budget. Bases periodically produce free groups of ground units or the cheapest aircraft and send them to the front. Paid airships enter from beyond the boundary. Destroy every enemy building capable of spawning units to win.

## Territory and logistics

The first map spans 75 × 75 km with varied relief, a main body of water and possibly two large cities. The approximate 65 km separation is **between opposing rear bases**. Each team has two rear bases on different flanks. They spawn aircraft and tanks, resupply ships and fully repair them.

Forward bases spawn ground vehicles and short-field aircraft and service all classes. The original 30–40 km reference distance and limits on forward airship repairs still need clarification. Current site positions follow the supplied sketch.

Each service requires a specific building. Losing it disables that service. Construction sites are fixed. Only destroyed allied buildings may be restored. A repair vehicle drives there or arrives by transport aircraft, helicopter or ship.

## Local command

S-70 hulls default to 9,000 HP. The PvE lobby controls both fleet profiles, deployment, AI and sensor rules independently of Sandbox. Tab toggles targeting and command. Select a friendly AI ship on the chart and click a point for movement at current altitude, subject to 100 m clearance over sea or destination terrain and the ship ceiling. Hold the right button over a destination and scroll to change the requested altitude. Release to issue. Selecting an enemy instead assigns only the attack. Both AI teams favor detected attackers or the nearest contact and weave under fire. Team elimination decides the result. An optional time limit compares surviving ship counts, with ties drawn.

## Detection and fire control

Use mass centers for both ends of a detection line. Guarantee detection within 5 km through obstacles. Spear and Seablade search at 100 and 60 km times radar signature and environmental modifiers. Spear, Seablade and Recon signatures are 1, 0.8 and 0.4. Check radar, optics and proximity together using a priority queue with a bounded ray budget. Optical detection accounts for size, emissions, horizon, weather and terrain. Share tracks across the team, fading them after missed returns and clearing destroyed targets. Rendering and detection are separate.

A carrier has a shared most-recent-first target stack. Designation assigns the current group. Each group retains its target and automatic fire permission across switches. Guns lead the target mass center. Loss suspends fire and extrapolates from the last observation. Recovery restores authorized fire. Destruction removes the target. See [PvE Skirmish](Decisions/Duel.md) for controls and tuning.

A missile salvo launches one missile per eligible selected target. S-70 local player launches are spaced four seconds apart. F cycles main guns, CIWS and missiles. Space in missile mode snapshots the selection and queues a salvo. Local salvo allocation uses most recent designations first and skips incompatible or empty cells. Automatic fire persists when switching groups. Player CIWS only attacks targets selected in the world or on the map. IR distraction can interrupt tracking. Only the original designation can be reacquired.

## Ammunition and power

Gun ammunition is counted per carrier and round without modifying mass. Aircraft stations are single-use until service. Only external stores contribute exposed drag and radar signature. A loaded silo contributes mass and has one weightless reserve round. Power is capped at 100 percent. Independent generation exceeds normal radar draw. Additional equipment can request sustained or discrete power. IR flares can break a lock. Fleet radar uses the shared scan queue. An AR round uses its own radar after launch. SAR requires the actual launching unit’s radar return. All guided stores have a forward viewing cone. Missiles can transition from predicted aim to proportional navigation after the initial turn. Glide bombs retain their descent profile. See [weapon decisions](Decisions/Projectiles.md).

## Local Skirmish rules

Each side starts with its own configured hull pool. Elimination ends combat. The time limit compares survivors. If neither side has hull-penetrating ammunition and no rounds remain in flight, compare remaining hull HP as a share of each side’s initial total. Equal scores draw. Weapon damage scales shell and warhead damage to ships. AI ships return for ammunition near 15 percent AP and retain their orders. This service does not repair the hull. See [encounter rules](Decisions/Duel.md).

## Motion and damage

[XFA Recon](Fighter/Transfers.md) shares the solo fighter controls. Its five surfaces, one contra-rotating propeller assembly and body apply seven loads about the marked mass center.

[AF-20 Seablaze](FighterChecks/Seablaze.md) is the direct-control transfer reference in solo Sandbox. Its keyboard commands drive actuators without FBW, incidence protection or automatic flap deployment. All three aircraft apply independent positive and negative pilot exposure. Only sustained loads impair vision, with a gradual fade before loss of control. S-70 opts out. See [vehicle profiles](Fighter/Vehicles.md).

Seablade and Recon share [keyboard-first FBW](Fighter/Foundation.md) and mouse guidance at 50 Hz. L toggles incidence protection only. Physical actuators determine travel time. One rigidbody carries the loads. Wing subdivisions are capped at three per side. Fuel changes mass in quarter steps without shifting trim mass location. Stores and structural removal change balance. Detached groups disappear without independent debris bodies. Local training routes proxy hits to the nearest surviving station.

Use shared physical units and motion rules. When a module fails, remove its contribution and allow remaining forces and moments to determine the outcome. Ships have a single hull and individually vulnerable external modules such as turrets and engines. Aircraft may lose a wing and its lift. Flight assist stabilizes attitude and angle of attack. Disabling it gives direct surface control. War Thunder arcade flight is a handling reference.

S-70 collisions above 4 m/s normal speed cost hull HP. Fighters check center clearance and four extremities against the surface. Gun rounds are non-interceptable points with position, velocity, age, type, launch ID and owner. Launch combines muzzle velocity with the carrier's velocity at the firing point. Use precomputed drag and gravity response. CIWS APDS ignores gravity. Main rounds retain it. Select candidate bodies in a spatial grid, check their bounding spheres and trace only eligible colliders. For contacts use the segment traveled in 0.02 s to find the surface point and incidence angle at the current target pose. Interceptable missiles and bombs have volume and HP. They use the same test without extra relative motion checks within the tick. Profiles may add thrust, lift and bounded transverse guidance to a single destination. Loss of guidance removes steering. Other forces continue. See [projectile decisions](Decisions/Projectiles.md).

| Armor | Reference surface |
|---:|---|
| 0 | Aircraft and radar |
| 1 | Exterior module covers such as tracks |
| 2 | Tank rear |
| 3 | Tank sides |
| 4 | Tank front or ship sides |
| 5 | Concrete structures or heavy ship armor |

A strike at 70° or more from the normal removes the projectile and leaves a harmless reflected tracer. Otherwise penetration at least equal to armor deals full damage. Lower penetration deals zero. Reference 120 mm tank AP has damage 80 and penetration 3.

Splash uses the nearest active surface as a minimum armor threshold without ricochet. The hull also shields far-side turbines. Destroyed turbines no longer intercept rounds or shield other parts. On penetration apply damage once to the vehicle and each affected module. The [implementation](Areas/02.md) retains a local armor floor for exposed modules.

## S-70 Spear

Length 98.15 m, mass 4,000 t, maximum level speed 275 km/h, cruise reference 200 km/h from rest in 40 s, operating altitude up to 3,000 m above sea level. Two turbines per side start horizontal and pivot at 2°/s up to 120° vertically, with lateral clearance limited by the hull. The instructor uses them primarily for heading and roll. Four anthrite modules lift vertically in world space at ANT1–ANT4. Three hull points sample local resistance. A weak gyro assists stabilization. See [force decisions](Decisions/Flight.md).

A forward twin 203 mm mount alternates barrels every 6.5 s with 13 s reload per barrel. AP deals 300 with penetration 4. HE deals 500 with penetration 2 within 18 m. Both leave at 800 m/s. Sixteen aft silos and a 20 mm Gatling CIWS by the radar complete the intended armament. CIWS APDS deals 5 with penetration 1 at 1,000 m/s every 0.02 s. Tracers are separate from collision. APDS expires after 254 ticks (5.08 s), both main rounds after 4304 ticks (86.08 s). The 3 km and 40 km distances calibrate lifetime once. Expiry never detonates a round. [Flight table](Ballistics.csv).

Manual aim uses the far intersection of the center view ray and the navigation sphere. Main yaw/elevation rates are 20/40°/s, CIWS 60/80°/s. Maximum elevations are +45° and +90°. Hull geometry limits depression. Configurable markings sit on the sphere with small digits along the horizontal belt. The camera orbits fully on both axes. Holding RMB locks both mounts relative to the hull. Release resumes tracking at normal slew rates. [HUD reference](References/Hud.png).

The [day profile](References/Spear-Profile.png) defines the silhouette. The [night view](References/Spear-Night.png) places illuminated nozzles. Neither fixes exact width, deck plan or sections. Planned customization includes turret options for tanks and ships, bombs and missiles for aircraft and ships, and paint schemes.
