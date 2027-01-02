# Vehicle registration and pilot response

[Vehicle files](../../Assets/AzureFront/Lab/Resources/Vehicles) · [Registry](../../Assets/AzureFront/Flight/VehicleRegistry.cs) · [Flight foundation](Foundation.md)

## Registration

One JSON file under Lab/Resources/Vehicles describes each entry. Resources are baked into the player. Add or edit files before building. Discovery sorts by order and then ordinal ID. Keep IDs stable, unique ignoring case and independent of display names. The first airship is the fleet default and the first aircraft is the paired flight default. The first playable entry starts selected in Sandbox. The registry does not require an edit to the menu or launch code for another compatible model.

| ID | Family | Physics or role | Controls | Pilot |
| --- | --- | --- | --- | --- |
| s70 | airship | Spear asset | Hover control | Off |
| seablade | aircraft | TwinFin | FBW | On |
| recon | aircraft | ReconFlight | FBW | On |
| af20 | aircraft | SeablazeFlight | Direct | On |
| tank | tank | Moving ground target | Range | None |
| depot | building | Static range target | Range | None |
| drone | trainer | Deployable target | Range | None |

1. Duplicate a descriptor from the same family. Assign a unique id, order and label. Set model and physics to extensionless resource paths. Change or remove legacyFlag. Configure [hardpoints, decoys and gun feeds](../Weapons.md). Set radar range, baseline signature and visual signature independently of propulsion.
2. For an aircraft supply the geometry batches, the baked physics and the mechanism bindings. The physics file defines loaded mass, inertia, stations, polar tables, drag area, engines, fuel, wheel paths and stores. Named actuator entries override baked travel limits, rates, mixing and trim at load. Keep the physics station IDs unique. The bake does not rewrite the registration. Update the mechanism when the source design changes.
3. Map surfaces in visual joint order, engines in display order, both main wings in left/right order and the tail reference by station ID. Joint slots are zero based. The first two controls are split brakes. The current rig accepts 20 joint slots, three wheel legs and separate door, flap, slat and propeller bindings. Owners below 20 refer to physical station indices, owners from 20 refer to stores and -1 is fixed. Keep owner indices aligned when reordering stations. Surface stations must precede propulsion and the last station must be the body.
4. Configure fbw.enabled, assist, trim curve and referenceLiftAngle independently of mechanical travel. Reference lift angle is the positive equivalent angle for unit load at the reference condition. Give direct aircraft valid feedback settings before enabling guidance. The dormant AF-20 feedback settings are provisional. Direct ignores them. Assist strength alone does not bypass all trim and protection.
5. For an airship duplicate the setup asset under Resources. It holds mass, dimensions, lift points, drive positions, hull cross section, deck clearance slabs, two mounts, hover control gains and turbine mechanism limits. The supported rig uses four turbines and four lift chambers. Skirmish uses one default hull family and applies side overrides. Mixed hull fleets, new rig families and new weapon types require implementation.
6. For range entries define target.modules, details and home. A moving target uses path X and Z as ellipse radii and Y as radians per second. A destroyed engine stops its motion. The trainer uses home as a relative launch offset. Keep exactly one trainer and fewer than 48 ground entries. Targets do not consume player seats.

LabBuild.Windows validates IDs, resource availability, supported families, pilot limits, station references, moving joints and damage owners before building. Registration cannot prove handling, pivot direction or visual fit. Use matching player builds for paired flight. The fighter handshake includes the selected ID and its serialized data. The flight2 marker excludes the old pilot state layout.

## Independent simulation layers

StationFlight evaluates forces and moments at 50 Hz. Mechanism determines actuator travel, gear, high lift and braking. ControlLaw resolves pilot demand into the aircraft axes. FighterGuidance retains input, view and mouse targeting. HoverControl and HoverMechanism serve the airship rig. PilotState belongs to each aircraft instance. The optional airship crew observes the local seat velocity and is disabled on S-70. PilotVision handles the camera volume and overlay. It cannot change the force calculation.

## Gameplay G limits

Aircraft pilot exposure uses body normal force divided by weight. Wheel shocks are excluded. This is a gameplay approximation based on the supplied reference ranges. The following defaults can be changed independently for each vehicle.

Exposure starts at +7 g (tunnel) or -4 g (negativeComfort), inclusive. The overlay fades in from the first loaded tick with opacity x cubed times (4 minus 3x), where x is absolute exposure. Peripheral effects also ease in. Brief peaks have little visible impact.

| Sustained load from rest | Time to maximum exposure at this load | Maximum overlay opacity | Loss of control |
| --- | --- | --- | --- |
| Between -4 and +7 g, exclusive | Recovery | 0% | Never |
| +7 g | 19.2 s | 18% | Never |
| +8 g | 15.2 s | 28% | Never |
| +9 g | 24 s | 100% | 24 s |
| +10 g or higher | 19.2 s | 100% | 19.2 s |
| -4 g | 14.4 s | 18% | Never |
| -5 g | 18 s | 100% | 18 s |
| -5.5 g or lower | 14.4 s | 100% | 14.4 s |

These calculated values exclude fixed-step rounding and peripheral shading. The negative overlay is tinted red. Exposure rate rises from half the reference rate at onset to 1.25 times at extreme loads. Below the loss threshold exposure is capped at 40 to 55%. Opposite signs never add. Loss of control lasts 3.5 s including the last 0.65 s of recovery.

Disabling pilot.enabled bypasses the response while preserving measured load. Switching FBW, changing flap policy or toggling incidence protection leaves the pilot profile unchanged.
