# Azure Front · 0.2.5 · Sunrise Ocean

Publish a version and its documentation to [Azure Front on GitHub](https://github.com/KgK-16/Azure-Front) only when the user explicitly requests publication of that version. Each new upload requires a fresh request. Never push, publish tags or create releases automatically.

[Developer guide](Docs/START.md) · [Game design](Docs/Design.md) · [Tests and builds](Docs/Areas/10.md)

Unity 6.3 LTS (6000.3.28f1), URP, Windows x64. Open the **Azure Front** root in Unity Hub. Open a scene and press Play for the main menu. For a standalone flight, run `Builds/Windows/Azure Front.exe` with its data folders and DLLs in place.

## Main menu

Normal launch shows an empty Sunrise Ocean. Choose Singleplayer for PvE Skirmish, Quick battle or Sandbox. Escape ends the solo flight and returns to the menu after closing any HUD settings or chart. Exit closes the player. Multiplayer is locked in the menu. Use launch flags for local multiplayer.

Settings adjusts audio, frame limit (60, 100, 120, 144 FPS or unlimited), display settings and Combat HUD. Settings > Audio saves Music, Interface, Effects and Voice independently. Each defaults to the previous master level. The [weapon audio bank](Docs/Audio.md) contains 203 mm and continuous gun recordings. PULL UP remains visual until a replacement is supplied. Settings > Cloud quality cycles Low, Medium (default) and High. The choice updates the sky preview immediately and persists for both maps. Combat HUD shares settings with F4 in flight. Back or Escape returns to the previous menu.

Press **F5** or select **Settings > Performance** to cycle Off (default), FPS and Detailed. The choice carries across scenes and launches. The expanded readout shows the average time per frame and the worst frame in the last five seconds. Each bar shows the slowest frame in 100 ms. Amber starts above 16.67 ms and red above 33.34 ms. A frame cap of 100 FPS sets a 10 ms target.

- GAME shows the game process CPU share, busiest 3D engine load for the game and resident RAM.
- PC shows total CPU load, the busiest Windows 3D engine across applications and used/total physical RAM. Memory is in GiB. A dash means a sample is pending or unavailable.

Settings > Display > Anti-aliasing cycles Off, FXAA, SMAA Medium (default) and SMAA High. This choice applies immediately and persists independently of the resolution preview.

Open Settings > Display to choose Fullscreen (exclusive), Borderless or Windowed. Use the arrows to select a resolution reported by the monitor. Fullscreen offers available refresh rates. Borderless fills the desktop at its refresh rate and scales the game image to fit. Apply starts a 15-second preview. If the system substitutes another mode, MODE UNAVAILABLE appears with the actual mode. Keep saves the actual mode locally. Revert, Escape or timeout restores the previous mode. Explicit -screen- arguments bypass the saved preference.

## Controls, local fleets and recordings

Open Settings > Controls and select a binding. Press a keyboard key or gamepad control to save it locally. Escape cancels the change. Restore defaults removes saved overrides. Mouse aiming remains separate. On the solo S-70 test range, G cycles the trainer, moving tank and depot for store targeting. Fighter G retains landing gear control.

The following Windows launch flags use a standard three-versus-three S-70 match on Fjord. Add `-afOcean` to every process for Sunrise Ocean. Use the same build on one PC.

| Flag | Effect |
| --- | --- |
| `-afFleetHost` | Host the match as the first blue ship. AI controls open seats. |
| `-afSeat 1` through `-afSeat 4` | Join one distinct seat per process. Seats 1 and 2 are blue, 3 and 4 are red. Fly and aim manually. K requests a compatible store against the nearest eligible track and Z requests a decoy. |
| `-afRecord` | Record a local skirmish or combine with `-afFleetHost`. One file per launch under Replays in the Unity persistent data directory. |
| `-afReplay` | Play the newest recording for the selected map with the flight camera, team markers and instrument HUD. M toggles the chart. Escape exits. |

Recordings contain the host's tactical picture. They cannot restore a live battle or reveal an undetected ship. Fleet networking is experimental and restricted to loopback. The paired gunnery mode remains separate.

## Additional launch options

- `-afDetached` opens an S-70 skirmish on Sunrise Ocean using the independent open-water physics backend. It can be combined with `-afRecord` or `-afFleetHost`. Guests use their usual seat and `-afOcean`. The match runs at 50 Hz. The default PhysX mode remains available without this flag. Contact response can differ between the two modes.
- `-afFighterHost` and `-afFighterClient` open a paired formation flight over Sunrise Ocean in two rendered processes on the same PC. Both use Seablade by default. Add `-afRecon` on both for Recon. The guest predicts its aircraft and reconciles it with host snapshots. Both pilots have flight controls, individual R resets and Escape to return to the menu. This mode excludes weapons, ground servicing, scene switching and recording. It is separate from fleet seats and uses UDP loopback port 39132.

## Singleplayer

- **PvE Skirmish** opens a custom S-70 encounter. Select Start battle to save the setup locally and launch. Back retains edits until you leave the menu scene.
- **Quick battle** launches the default 3 vs 3 on Fjord without replacing your saved settings. The `-afDuel` switch uses the same defaults.
- **Sandbox** opens the vehicle, control scheme and arena selector.

### PvE lobby

| Tab | Settings |
|---|---|
| Deployment | Fjord or Sunrise Ocean, 0 to 7 friendly AI, 1 to 8 opponents, line/wedge/column, spacing, front separation, heading, clearance, time limit and friendly damage |
| Deployment sensors | Guaranteed contact distance, adaptive target scans, low-altitude radar range percentage |
| Your fleet / Enemy fleet | Hull and engine HP, hull armor, speed, weapon damage, main reload duration, radar signature, radar and optical range, AI engagement distance, decision interval, evasion and targeting priority |

The deployment preview uses your combat palette. By default your ship is green, allies are blue and enemies are red. The diagram shows relative positions looking forward along your formation heading. Defaults, 1 vs 1 and 5 vs 5 reset all fields. Copy from other fleet copies the other side's characteristics without changing counts. Your fleet settings include your ship except for AI behavior. Aircraft are available in Sandbox only.

Eliminate the opposing fleet to win. At the time limit, the side with more surviving ships wins. If neither fleet has ammunition that can penetrate the opposing hulls, the battle waits for rounds in flight and compares the fraction of initial fleet hull HP remaining. In unlimited battles after hull damage, ten minutes of unchanged total hull HP also triggers this comparison. Ties draw. You can command surviving allies after losing your own ship.

AI ships low on AP return to their launch area or a friendly Fjord site for 50 seconds of resupply. They resume their previous orders afterward. The result shows the match seed. **R** starts a fresh encounter with the same rules. **Alt + R** repeats the deployment and pilot settings. For a seeded default encounter use `-afDuel -afSeed 851` and add `-afOcean` for Sunrise Ocean.

### Chart and missile contacts

On the ship chart (M), scroll over the map to zoom from 1x to 32x around the pointer. Hold the middle mouse button and drag to pan. Zoom out completely to recenter. While placing a command with RMB, the wheel still adjusts altitude.

Local missile contacts appear as directional triangles on the chart. Hover to read the name below and speed in km/h and altitude in meters alongside. In flight, small diamonds double in size for selected or incoming missiles. A missile targeting you pulses between enemy and danger colors three times per second. A selected threat retains the pulse inside a steady player-colored square.

In Skirmish targeting mode use LMB under the crosshair or on the map, then RMB to remove the newest lock. In solo Sandbox, middle-click a centered hostile missile to select it or click again to clear. On Spear you can also use LMB on a hostile missile on the chart or in missile mode in flight, and RMB to clear. G returns to the normal target cycle. The network guest and replay feed only carries store positions.

Settings > Combat HUD or F4 opens the display editor. In Instruments, use the arrows to choose a ship group or aircraft readout. Toggle visibility, cycle the nine anchors and use the sliders for size (50–200%) and horizontal and vertical offsets. Changing the anchor resets both offsets. This instrument resets only the current group. Defaults resets the entire HUD. Apply saves changes. Cancel or Escape discards the preview. Flight continues during editing. Center marks are visual only and aiming stays at screen center.

Middle-click also selects detected drones and ground targets on the range. Selected targets use the player color. On the chart, hover over a contact to read its name, speed and altitude.

Palette and scale offers five HEX fields. Interface defaults to #FFFFFF, player and locks to #12FF45, enemies to #FF1239, danger to #FCDF03 and allies to #0C6EF7. Apply saves them across launches.

### Combat controls

**Tab** toggles targeting and command in flight or on the **M** chart. 1 / 2 select the main guns or CIWS. F cycles main guns, CIWS and missiles. Space toggles automatic fire in a gun mode. In missile mode, lock contacts with LMB, remove the newest with RMB and press Space once for one missile per eligible target, newest first. S-70 launches four seconds apart. A new selection does not modify a running salvo. B switches AP and HE in flight view. Use AP against armored hulls. Store selection, launch, radar, flare and CIWS designation remain available on the chart.

| Mode | Action |
|---|---|
| Targeting | Center a detected enemy and click LMB, or click it on the chart. RMB removes the newest lock. |
| Command, chart | LMB selects an ally. LMB on empty terrain orders it there at its current altitude, with at least 100 m clearance over sea or destination terrain, up to the flight ceiling. |
| Command, chart | Hold RMB at the destination and scroll to adjust altitude by 100 m per step. Release RMB to send. LMB during the preview cancels. |
| Command, chart | With an ally selected, LMB on a detected hostile assigns an attack without changing the route. |
| Command, either view | Green curves show approximate routes. WP marks a destination. Dashes connect an ally to its detected target. Labels show HP, km/h and altitude in meters. |

Radar, optics and close-range detection check each target together. The scan queue prioritizes incoming rounds and nearby, closing or designated contacts. A first return can show a contact before fire is authorized. Missed returns reduce confidence and the marker follows the last known velocity. Destroyed ships disappear immediately.

Settings > Combat HUD > Palette and scale > Markers (also F4 in flight) adjusts marker scale independently at 25%, 50%, 75% or 100%. Apply saves the setting. The chart arrow shows the latest radar bearing. Danger color indicates a return and interface color indicates illumination only. A lost contact suspends fire until detection resumes. Escape closes the chart or returns to the menu. Sandbox teleport, failure keys and scene shortcuts are disabled in battle. See [combat details](Docs/Decisions/Duel.md).

## Vehicle selection

Sandbox reads [vehicle descriptions](Assets/AzureFront/Lab/Resources/Vehicles) in order. For a direct launch use `-afLab -afVehicle af20` or `-afOcean -afVehicle seablade`. The current playable IDs are `s70`, `seablade`, `recon` and `af20`. Both peers in a fighter pair must select the same ID. The legacy `-afRecon` flag remains available. Range targets are registered separately from player seats. See [vehicle authoring](Docs/Fighter/Vehicles.md).

## AF-20 Seablaze · direct flight

In **Singleplayer > Sandbox** press **Change** three times from Spear, then select an arena. [AF-20 Seablaze](Docs/FighterChecks/Seablaze.md) starts at 1,000 m, 810 km/h and 16% throttle. W/S controls pitch, A/D roll, Q/E yaw and Shift/Ctrl throttle. Hold LMB and drag to orbit. Release to keep the viewing angle. RMB centers behind the current heading. Scroll to zoom. F selects flaps down or up, G toggles gear and B brakes. I and L are inactive. No automatic trim or incidence limiter applies. Independent pilot exposure is enabled. Neutral controls do not hold level flight.

## XFA Seablade 6.1 and XFA Recon · solo flight

Open **Singleplayer > Sandbox**, use **Change** to cycle from **S-70 Spear** to **XFA Seablade 6.1** or **XFA Recon** and select **Keyboard** or **Mouse assist** on the Controls row before choosing an arena. The menu remembers the scheme. Both fighters start at 3,000 m. Seablade starts at 540 km/h and about 14.6% throttle. [Recon](Docs/Fighter/Transfers.md) starts at 450 km/h and about 11.8% throttle. Scene changes keep the aircraft. Returning to the menu restores Spear as the default. Direct launch flags still select Spear.

**Keyboard** is the default for new preferences. In **Mouse assist**, use the following controls. Move the mouse to point the command ring. The small wing-shaped mark shows the actual nose direction. A stationary mouse holds the target in world space. Hold LMB to orbit without steering. The view stays at the chosen world angle on release. Unheld mouse motion resumes steering. Tap RMB to resume the guided camera.

| Input | Fighter action |
|---|---|
| I | Switch Keyboard / Mouse assist for this sortie |
| L | Toggle AoA protection while retaining FBW |
| G | Toggle gear. Retract before 135 m/s (486 km/h) |
| F | Seablade high lift Auto / Up / Down |
| B | Hold split airbrakes and wheel brakes |
| X | Stop or restart engines |
| V | Recon feather toggle, optional boost on equipped jets |
| , / . | Decrease / increase Recon propeller pitch scale |
| J | Jettison one Seablade store |
| F8 | Start / stop CSV recording in the Unity persistent data directory |
| W / S | Pitch down / up |
| A / D | Bank left / right |
| Q / E | Yaw left / right |
| Shift / Ctrl | Increase / decrease throttle |
| Hold LMB / RMB | Drag to orbit and release to keep the angle. Tap RMB to recenter |
| Wheel | Zoom |
| R / H | Restart in trim / toggle hints |
| F2 / F3 | Toggle Test Range / Cycle registered maps |
| F4 / F5 | HUD settings / performance |
| Esc | Close settings or return to menu |

The keyboard camera follows position independently of aircraft attitude. Mouse guidance yields each held axis to the keyboard and resumes smoothly on release. Both use rate feedback. L leaves the normal rate commands and trim active. High positive g narrows vision and drains color. Negative g reddens the screen. At full exposure controls lock for 3.5 seconds, including the final fade. The test range has a 4 km strip centered on X=0, Z=0. Open water is an impact boundary. Fighters support local ordnance training. PvE and network fighters remain unavailable. See the [foundation and limits](Docs/Fighter/Foundation.md).

## Choose a flight · Spear

| Scene | Launch flag | What to expect |
|---|---|---|
| [Fjord](Assets/AzureFront/Fjord/Fjord.unity) | `-afFjord` | Terrain, water, four airfields and four forward sites. [Dimensions and elevations](Docs/Fjord.md) |
| [Sunrise Ocean](Assets/AzureFront/Ocean/Sunrise%20Ocean.unity) | `-afOcean` | Open water, no land, bases or targets |
| [Test range](Assets/AzureFront/FlightLab.unity) | `-afLab` | Six armor plates and a stationary start 210 m above the sea |

In solo flight F2 opens the range or returns to Fjord. F3 cycles [registered maps](Docs/Maps.md) in package order. The default order is Fjord, Sunrise Ocean and [Straits](Docs/Decisions/Straits.md), a 500 × 500 km archipelago with roads, bridges and ports. City and airfield sites are graded only. Switching restarts the flight. M opens the current world chart. Click empty map space to move Spear in solo play. M or Esc closes the map. R in flight restores the entry state. Map viewing does not pause simulation.

Sunrise Ocean spans 75 × 75 km using four vertices and two triangles. Procedural shading supplies ripples and highlights. Both maps have fixed sky lighting, high cirrus, a static cloud layer and height-dependent haze. The sky extends the horizon visually. Water collision stays at Y=0. Player probes and benchmarks require a build with the `AF_DIAGNOSTICS` scripting define. The standard player excludes them.

## First flight on the range

1. Launch with `-afLab` or press F2 from Fjord. Leave the mouse still for 3–4 s, then fire. A 203 mm AP hit on plate 4 should remove exactly 300 HP. Press B and hold fire. The second barrel fires HE 6.5 s after the first shot. Armor 4 blocks it.
2. Hold Shift to 100% and release. Throttle stays set. The timer measures the run from initial throttle input to 200 km/h. Custom fleets with a maximum level speed of 200 km/h or less hide this timer. Expect 40.00 simulation seconds in a straight, undamaged run.
3. Press 2 and watch engine power and heading. Try turning both ways. Press R to reset.
4. Press 2 again at zero throttle. Losing an idle turbine should not start a turn.
5. Press R, then V and I at idle. Hold Down for 10 s. All four turbines should tilt about 20°. In manual mode they hold that angle after release. R restores horizontal nozzles.

## Controls

| Input | Action |
|---|---|
| Shift / Ctrl | Raise / lower throttle between 0 and 100% |
| A / D | Turn the commanded heading left / right |
| W / S | Raise / lower target altitude, or adjust chamber force with assist off |
| Q / E | Bank left / right. Assist levels the hull on release |
| I | Toggle flight assist. Manual mode retains basic weight compensation |
| Up / Down | Decrease / increase nozzle tilt from horizontal to 120° |
| Left / Right | Swivel within hull clearance. Assist resumes control on release |
| 1 / 2 | Disable left aft / left midship turbine |
| 3 / 4 | Disable right aft / right midship turbine |
| Mouse / wheel | Full orbit on both axes / zoom. Moving the mouse up lowers the camera |
| LMB | Fire the selected mount. Hold for continuous fire |
| F | Cycle main battery, CIWS and missiles in local play. Space in missile mode fires at the selected Sandbox target. |
| B | Switch AP / HE and select the main battery. Ammo is chosen at firing time |
| Hold RMB | Free look with both mounts locked to the hull. Release to resume tracking |
| C | Toggle the azimuth belt and markers without interrupting aim |
| V / H | Toggle profile view / help |
| F4 | Open HUD settings in flight. F4 or Esc cancels the preview |
| F5 | Cycle the performance overlay in the menu or in flight |
| R / Esc | Reset the local ship, rounds and timers / close settings or chart, return to menu in solo, quit in network mode |

Flight continues while editing. Type six HEX digits with an optional #, drag opacity from 1 to 100%, and select size (25/50/75/100%). Apply saves locally across scenes and launches. Defaults previews white interface ink, 90% opacity and 100% size. Previously saved zero opacity loads as 90%. The chart and settings stay full size. The compass scales its markings while keeping the aiming radius fixed.

The Interface color also applies to menu text, lines and chart markings. HUD panels stay near the screen corners as resolution and scale change. The left tape shows altitude above sea level with 10 m ticks, 50 m labels, signed vertical speed in m/s and normal load in G. The right tape shows combined turbine thrust as a percentage of maximum installed thrust. Lever shows the throttle command. Speed is in km/h.

## Navigation and aim

The horizontal ring (white by default) passes through the ship center. North is 000° along world +Z and east is 090° along +X. Labels are spaced 30° apart with 5° marks. Symbols lie on a world-aligned sphere of radius 63.8 m.

| Symbol | Meaning |
|---|---|
| Chevron | Bow direction |
| Diamond | Commanded heading |
| Ring with short strokes | Actual velocity direction including climb or descent. Hidden at 0.1 m/s or less |
| Cross | Shared aim axis of the two parallel main barrels |
| Four corners | CIWS barrel axis |

[TestRange.cs](Assets/AzureFront/Lab/TestRange.cs) controls the camera and haze. [NavigationSphere.cs](Assets/AzureFront/Lab/NavigationSphere.cs) projects the axes. [CompassInk.cs](Assets/AzureFront/Lab/CompassInk.cs) builds the atlas.

Turn toward the opposite side and hold RMB during traversal. Both mounts stop immediately at their current joint angles. Orbit through the poles or zoom while flying. The horizon rolls smoothly over the poles. The range hides the underside of the sea when the camera drops below it. Release RMB to resume tracking.

At zero throttle, place the camera slightly below the ship to look upward from the side. Wait for the cross and corners to meet at the center. Swing to the opposite side. CIWS slews faster. Move high above the deck to see the depression limits.

The host receives a unit view direction. Both mounts aim from their own pivots at the far intersection of the center ray with the sphere. [GunMount.cs](Assets/AzureFront/Flight/GunMount.cs) uses simplified deck, aft step, bridge, roof and radar surfaces. A barrel may need to rise before traversing. Review those shapes after model changes.

| Mount | Traverse | Elevation rate | Maximum elevation |
|---|---:|---:|---:|
| Twin 203 mm | 20°/s | 40°/s | +45° |
| CIWS | 60°/s | 80°/s | +90° |

## Local ordnance and service

All 16 S-70 cells start with ASM-11. In the solo test range press Y to deploy the drone, wait for a valid track and press K once. The cover opens for half a second. N selects another cell. Start the local player with `-afMissileTrace` to draw sampled missile paths in cyan. Each flight slot retains its last path until reuse.

[Weapon profiles](Docs/Weapons.md) define the available loads. Alt + P cycles compatible stores on the selected station. Alt + R cycles uniform aircraft kits accepted by every station and the default layout.

| Input | Action |
|---|---|
| N / K | Select next station / release one store. A guided round needs an eligible contact. The next loaded station is selected on release. |
| Alt + K | Same timed Skirmish salvo as Space in missile mode. K alone requests a single launch and shares the cooldown. |
| O / Z | Toggle radar / release one of 16 heat decoys. Recon has optics only. |
| Y | Sandbox only. Place or remove a stationary training target 1.5 km ahead. Wait for LOCK. |
| U | Sandbox requests an inbound IR shot from the trainer. In Skirmish designate the nearest detected hostile round within 3 km for CIWS. Space controls firing permission. |
| P / Alt + P | Replenish at a service area / change the selected station to its next allowed store and replenish. |
| Alt + R | Aircraft only. Restart with the next uniform kit (IR, AR, SAR, AAR, optical cruise, optical glide, free fall, default). R restores the default. |

AR uses its onboard radar after launch. SAR needs your own radar return even when the target is otherwise visible. Turning radar off with O removes that support. After switching back on, wait for the next successful ping. AAR depends on target emissions. The cone applies at release, including a vertical launch where the initial turn can use the last known point.

For a decoy trial fly straight, deploy the trainer with Y, wait for a contact, press U and release Z during approach. IR DIVERTED reports temporary diversion. The original contact can be reacquired. A miss still depends on geometry. The trainer can damage the player. Remove and replace it to change the encounter. Seablade starts loaded and Recon starts clean.

Stop below 2 m/s on the test runway or Fjord pavement with both main wheels down. S-70 can service at 3–12 m clearance over a friendly site or within 150 m horizontally of spawn. Look for BASE before pressing P. Each cell has one 12-second reload. Service replenishes the reserve. Guns share 80 AP, 40 HE and 3,000 APDS rounds per ship. See [technical notes](Docs/Decisions/Projectiles.md).

## Gunnery

| Round | Damage | Penetration | Muzzle speed | Blast radius | Reference path | Lifetime |
|---|---:|---:|---:|---:|---:|---|
| 203 mm AP | 300 | 4 | 800 m/s | — | 40 km | 4304 ticks / 86.08 s |
| 203 mm HE | 500 | 2 | 800 m/s | 18 m | 40 km | 4304 ticks / 86.08 s |
| 20 mm APDS | 5 | 1 | 1,000 m/s | — | 3 km | 254 ticks / 5.08 s |

Hold fire to alternate left (0 and 13 s) and right (6.5 and 19.5 s). The right panel shows both reload timers and the next firing window. Switching weapons preserves timers. CIWS fires every 0.02 s. Stock is finite per round and carrier.

Plate numbers indicate armor. Each has 1,000 HP and returns 5 s after destruction. The red bar shows remaining HP. Try HE on plates 0–2, AP on 3–4 and blocked shots on 5. Aim HE at the inner edge of plate 1 near plate 2 to hit both. At 70° or more from the normal the shell disappears on impact. The reflected trace fades over 0.4 s and cannot cause damage or explosions. At lower angles, AP hits on vehicles account for effective armor and the energy absorbed by earlier modules. Plates use the listed penetration threshold.

HE detonates on non-ricochet impacts, including water or a blocked hit. A direct hit on armor ≤2 deals 500 damage once. Splash on eligible parts falls with squared distance to the nearest surface, from 500 at the center to 375 at 9 m and zero at 18 m. Splash ignores angle. The hull shields turbines on the far side. A destroyed turbine stops no further rounds. The hull has 9,000 HP and armor 4. Each turbine has 100 HP and armor 1. Hull loss ends thrust, lift and firing. Impacts with land, sea or another hull can damage the ship above 4 m/s normal speed. The HUD keeps three recent hit groups and combines repeated hits.

Rounds inherit ship motion and rotation at the muzzle. [Baked flight data](Docs/Decisions/Projectiles.md) encode gravity and quadratic drag. Main rounds drop with gravity. CIWS retains drag and ignores gravity. A 64 m grid and bounding spheres shortlist the surfaces to test. Wind and recoil are pending. Every 0.02 s a segment tests the nearest eligible surface and supplies the incidence direction. Tracer thickness is cosmetic. CIWS tracers last at most 1.6 s, after which rounds can still hit until expiry.

Reference distances calibrate horizontal flight from a stationary carrier in free space. Platform motion and elevation affect actual range. The final tick still checks for a hit before silent expiry. Crossing map coordinates does not end flight. Damage and penetration stay constant.

[Current predictions](Docs/Ballistics.csv) give flight time, drop and speed. Both 203 mm types share a profile. Tests separately restore gravity and compare drag with the [original tables](Docs/Ballistics-reference.csv) at 900 and 1,113 m/s. The 5 km APDS sample tests the mathematical model beyond the gameplay timer. See [collision decisions](Docs/Decisions/Projectiles.md).

## From input to motion

1. [PilotKeys.cs](Assets/AzureFront/Lab/PilotKeys.cs) reads input into PilotCommand.
2. [FlightLab.cs](Assets/AzureFront/Lab/FlightLab.cs) passes intent to simulation every 0.02 s. The network host owns this step.
3. [SpearFlight.cs](Assets/AzureFront/Flight/SpearFlight.cs) changes throttle and applies each live turbine's force along its actual axis. Push uses AddForceAtPosition. Unity accounts for offset, mass and inertia. A turbine at zero HP contributes nothing.
4. Unity updates the rigidbody at the end of the physics step. The next Read supplies position and velocity to the HUD and network. Speed is the velocity magnitude in km/h.

### Tune one parameter

Select [Spear.asset](Assets/AzureFront/Lab/Resources/Spear.asset). Try **Mass → Kilograms** at 5,000,000. Restart Play to recreate the body and repeat the acceleration run. Restore 4,000,000 and restart again. Asset changes can persist after exiting Play. To preserve the baseline, duplicate the asset in Resources and reference its name in a separate airship registration.

| Inspector field | Baseline | Meaning |
|---|---:|---|
| Mass → Kilograms | 4,000,000 kg | Ship mass in the shared unit |
| Thrust Newton | 1,838,507 N | Maximum per turbine |
| Maximum Kmh | 275 km/h | Full-power equilibrium used to derive axial drag |
| Throttle Rate | 0.30 | Full scale per second, about 3.33 s from idle to full |
| Pivot Rate | 2°/s | Combined speed across both axes |
| Cruise Kmh | 200 km/h | Timer threshold only |
| Fore, Starboard, Aft, Port | ANT1–ANT4 | Local lift mounts relative to the S-70 mass marker |
| Chamber Newton | 21,000,000 N | Provisional maximum per chamber |
| Ceiling | 3,000 m | Upper setpoint limit. Flight itself is unconstrained |

The four horizontal turbines supply 7.354 MN at full power. Three hull stations share resistance. In level flight their axial drag balances thrust at 275 km/h. See [flight decisions](Docs/Decisions/Flight.md).

## Source guide

| Files | Role |
|---|---|
| [MassProperties](Assets/AzureFront/Flight/MassProperties.cs), [SpearSetup](Assets/AzureFront/Flight/SpearSetup.cs), [Turbine](Assets/AzureFront/Flight/Turbine.cs) | Shared mass units, settings and joint travel |
| [PilotCommand](Assets/AzureFront/Flight/PilotCommand.cs), [LocalLink](Assets/AzureFront/Network/LocalLink.cs) | Input, state and loopback transport |
| [Ammunition](Assets/AzureFront/Combat/Ammunition.cs), [Battery](Assets/AzureFront/Combat/Battery.cs) | Profiles, trajectory, armor and firing intervals |
| [TargetGrid](Assets/AzureFront/Combat/TargetGrid.cs), [FireRange](Assets/AzureFront/Combat/FireRange.cs) | Candidate rejection, hits, explosions and damage |
| [SpearModel](Assets/AzureFront/Lab/SpearModel.cs), [GunneryView](Assets/AzureFront/Lab/GunneryView.cs), [Instruments](Assets/AzureFront/Lab/Instruments.cs) | Geometry, effects, sound and HUD |
| [FlightChecks](Assets/AzureFront/Editor/FlightChecks.cs), [CombatChecks](Assets/AzureFront/Editor/CombatChecks.cs), [SegmentChecks](Assets/AzureFront/Editor/SegmentChecks.cs) | Physics experiments on copied settings, damage, firing cadence and expiry |
| [ShootingBench](Assets/AzureFront/Diagnostics/ShootingBench.cs), [LabProbe](Assets/AzureFront/Diagnostics/LabProbe.cs) | [CPU and snapshot benchmarks](Docs/ShootingBench.md) and player input checks with `-afProbe` |

## Two pilots and builds

Run one command in each of two PowerShell windows at the project root. The first instance pilots its ship and simulates both. The second pilots the other ship. The focused window receives input.

```powershell
& '.\Builds\Windows\Azure Front.exe' -afHost -screen-width 960 -screen-height 600
& '.\Builds\Windows\Azure Front.exe' -afClient -screen-width 960 -screen-height 600
```

Both processes must use the same scene, protocol and gameplay settings. A port error stops startup and shows an exit prompt. Add `-afOcean` to both for Sunrise Ocean. Network mode disables scene switching and chart teleportation. UDP 127.0.0.1:39127 supports one local pair. Unity Transport protocol 3 carries binary snapshots at 20 Hz and ordered battle events. The guest interpolates poses with a 100 ms delay. The client reconstructs gun tracers from launch events at the same 50 Hz simulation step. Hits and damage stay on the host. Use matching builds. The second ship waits without a client. Ship clients interpolate without prediction. Internet sessions and full session recovery are pending. The separate local fleet mode uses the flags above. See [protocol limits](Docs/Areas/09.md).

Use **Azure Front → Build Windows** in Unity. Builds is generated and may be overwritten. See [verification instructions](Docs/Areas/10.md) for a complete build and tests. For physics checks alone, close the project in Unity and run from the root:

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe'
$arguments = '-batchmode -nographics -quit -projectPath "' + $PWD.Path + '" -executeMethod AzureFront.Editor.FlightChecks.Run -logFile "' + $PWD.Path + '\PhysicsCheck.log"'
Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -Wait
Select-String -Path .\PhysicsCheck.log -Pattern 'AF CHECK|FAIL'
```

## Prototype limits

The ship uses local +Z forward, +X right and +Y up, with sea at Y=0. Mount positions, width, drag, lift reserve, gyro strength and input sensitivity are experimental. The hull is a blockout from two supplied views with one box collider. Turbine clearance uses a conservative lateral boundary.

On the test range the distant shore is decorative and sea collision is flat. Fjord has terrain collision. Hull and turbines have separate HP. Turrets, radar and silos do not. Gun rounds cannot be intercepted. The [ordnance API](Assets/AzureFront/Combat/OrdnanceFlight.cs) supports flight, guidance, interception and impacts in simulation tests. Ordnance is local only. Base buildings and economy remain in [design](Docs/Design.md).
