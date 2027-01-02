# Azure Front 0.1

A flight and fleet combat prototype set in the ASCW world. Fly the AF-20 Seablaze or XFA Recon, pilot an S-70 Spear, or command a local ship engagement. Aircraft flight and fleet combat are separate in 0.1.

**Windows x64** · Unity 6000.3.28f1 · URP

[Build from source](Docs/Areas/10.md#build-from-source) · [Game rules](Docs/Design.md) · [Developer guide](Docs/START.md) · [Roadmap](Docs/Roadmap.md) · [Graphics plan](Docs/GraphicsRoadmap.md)

## Launch

Run **Builds/Windows/Azure Front.exe** with its companion files. To build from Unity, choose **Azure Front > Build Windows**. Python 3.9+ must be on PATH for the aircraft data check.

## Singleplayer

- **Sandbox** starts with S-70 Spear. Press Change once for XFA Recon or twice for AF-20 Seablaze. Choose Fjord, Sunrise Ocean or Straits. F2 loads Fjord and F3 cycles maps.
- **Quick battle** starts a 3v3 ship engagement. **Skirmish** configures formations, teams, sensors and battle rules for up to eight ships per side.
- **Settings > Controls** changes bindings. F4 edits the HUD. F5 cycles performance information. Esc closes the active panel or returns to the menu.

For a direct start use `-afFjord` or `-afOcean` with `-afVehicle s70`, `-afVehicle recon` or `-afVehicle af20`.

## Aircraft

W/S controls pitch, A/D roll, Q/E yaw and Shift/Ctrl throttle. Hold LMB to orbit, tap RMB to recenter and scroll to zoom. G toggles landing gear, B brakes and R resets.

**AF-20 Seablaze** starts at 1,000 m and 810 km/h. Direct flight has no automatic trim or angle limiter. F toggles flaps, Space fires the fixed gun and K releases the selected store. The standard load is two infrared and six active radar missiles.

**XFA Recon** starts at 3,000 m and 450 km/h. Select Keyboard or Mouse assist in the menu. I switches schemes and L toggles angle-of-attack protection. With Mouse assist, move the command ring to steer. Hold LMB to look around. X controls engine power, V feathers the propeller and comma/period adjust pitch.

## Locations

| Map | Play area and landmarks |
|---|---|
| Sunrise Ocean | Open water, clear flight paths and the main menu backdrop |
| Fjord | 75 × 75 km of mountainous coast, valleys and prepared runways |
| Straits | 500 × 500 km archipelago with highways, bridges, the Kang-Lao waterfront and Facility port. City sites are graded terrain. |

## S-70 Spear

The table describes Sandbox. Skirmish assigns the number keys to weapon groups.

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

## Skirmish

**Tab** toggles targeting and command in flight or on the **M** chart. 1 / 2 select the main guns or CIWS. F cycles main guns, CIWS and missiles. Space toggles automatic fire in a gun mode. In missile mode, lock contacts with LMB, remove the newest with RMB and press Space once for one missile per eligible target, newest first. S-70 launches four seconds apart. A new selection does not modify a running salvo. B switches AP and HE in flight view. Use AP against armored hulls. Store selection, launch, radar, flare and CIWS designation remain available on the chart.

| Mode | Action |
|---|---|
| Targeting | Center a detected enemy and click LMB, or click it on the chart. RMB removes the newest lock. |
| Command, chart | LMB selects an ally. LMB on empty terrain orders it there at its current altitude, with at least 100 m clearance over sea or destination terrain, up to the flight ceiling. |
| Command, chart | Hold RMB at the destination and scroll to adjust altitude by 100 m per step. Release RMB to send. LMB during the preview cancels. |
| Command, chart | With an ally selected, LMB on a detected hostile assigns an attack without changing the route. |
| Command, either view | Green curves show approximate routes. WP marks a destination. Dashes connect an ally to its detected target. Labels show HP, km/h and altitude in meters. |

## Chart and contacts

On the ship chart (M), scroll over the map to zoom from 1x to 32x around the pointer. Hold the middle mouse button and drag to pan. Zoom out completely to recenter. While placing a command with RMB, the wheel still adjusts altitude.

Local missile contacts appear as directional triangles on the chart. Hover to read the name below and speed in km/h and altitude in meters alongside. In flight, small diamonds double in size for selected or incoming missiles. A missile targeting you pulses between enemy and danger colors three times per second. A selected threat retains the pulse inside a steady player-colored square.

In Skirmish targeting mode use LMB under the crosshair or on the map, then RMB to remove the newest lock. In solo Sandbox, middle-click a centered hostile missile to select it or click again to clear. On Spear you can also use LMB on a hostile missile on the chart or in missile mode in flight, and RMB to clear. G returns to the normal target cycle. The network guest and replay feed only carries store positions.

## Local ordnance and service

All 16 S-70 cells start with ASM-11. In Sandbox press Y to deploy the drone, wait for a valid track and press K once. The cover opens for half a second. N selects another cell. Start the local player with `-afMissileTrace` to draw sampled missile paths in cyan. Each flight slot retains its last path until reuse.

[Weapon profiles](Docs/Weapons.md) define the available loads. Alt + P cycles compatible stores on the selected station. Alt + R cycles uniform aircraft kits accepted by every station and the default layout.

| Input | Action |
|---|---|
| N / K | Select next station / release one store. A guided round needs an eligible contact. The next loaded station is selected on release. |
| Alt + K | Same timed Skirmish salvo as Space in missile mode. K alone requests a single launch and shares the cooldown. |
| O / Z | Toggle radar / release one of 16 heat decoys. Recon has optics only. |
| Y / U | In Sandbox, toggle a training drone / request a training missile. |
| P / Alt + P | Replenish at a service area / change the selected load. |

## Experimental local sessions

The multiplayer menu is locked. Use matching Windows builds on the same PC. For paired aircraft flight, pass `-afFighterHost` and `-afFighterClient` to separate processes with the same aircraft ID.

The following Windows launch flags use a standard three-versus-three S-70 match on Fjord. Add `-afOcean` to every process for Sunrise Ocean. Use the same build on one PC.

| Flag | Effect |
| --- | --- |
| `-afFleetHost` | Host the match as the first blue ship. AI controls open seats. |
| `-afSeat 1` through `-afSeat 4` | Join one distinct seat per process. Seats 1 and 2 are blue, 3 and 4 are red. Fly and aim manually. K requests a compatible store against the nearest eligible track and Z requests a decoy. |
| `-afRecord` | Record a local skirmish or combine with `-afFleetHost`. One file per launch under Replays in the Unity persistent data directory. |
| `-afReplay` | Play the newest recording for the selected map with the flight camera, team markers and instrument HUD. M toggles the chart. Escape exits. |

Recordings contain the host's tactical picture. They cannot restore a live battle or reveal an undetected ship. Fleet networking is experimental and restricted to loopback. The paired gunnery mode remains separate.

See the [developer guide](Docs/START.md) for systems, [registration](Docs/Fighter/Vehicles.md), [map packages](Docs/Maps.md) and [build notes](Docs/Areas/10.md).
