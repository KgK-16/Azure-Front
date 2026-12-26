# XFA Seablade 6.1 · table schema 1

[Controls](../../README.md) · [Flight decisions](../Decisions/Flight.md) · [Previous aircraft only](../FighterChecks/Report.md)

## Editing

The seven CSVs here are the editable flight definition. Use UTF-8, a decimal point and the exact headers. Keep the aircraft ID and nine case-sensitive station IDs. Order does not affect station binding. Each surface ID also identifies its control row. Every ID owns its own integrity, deflection and spool in StationFlight.state. Set integrity to zero for failure tests. Reset restores integrity and trim. Matching surfaces share read-only polar data. Geometry changes need a corresponding [model](../../Assets/AzureFront/Lab/FighterModel.cs) and station review.

1. Edit [Aircraft](Aircraft.csv) for mass, principal moments, center, Euler axes, starting altitude, level speed and throttle. Throttle is 0–1. Distances are meters, times seconds, mass kilograms, moments kg m² and rotations Unity Euler degrees. Aircraft coordinates are right, up and forward.
2. [Stations](Stations.csv) gives local pose, one half-surface area in m² and profile identifier. Engines use thrust with no area. Negative X Euler pitch raises a chord. Both wing normals point up. Fin normals face right with opposite vertical components. [Controls](Controls.csv) mixes pitch-up, right roll and right yaw into degrees at full command, then maps signed demand from trim to the corresponding stop and applies slew in degrees/s. Effect scales the lookup offset only. Independent tail roll gains permit differential mixing.
3. [Polars](Polars.csv) uses dimensionless CL and CD. Add increasing knots on quarter degrees between matching −180° and +180° endpoints. The baker samples 1,440 unique entries per profile. Runtime interpolation wraps across the seam. [Body](Body.csv) uses unsigned incidence from 0 to 180° and 6 m² from Stations. Only the body uses full-flow drag. Wing and tail coefficients exclude the hull.
4. [Engines](Engines.csv) gives newtons per engine and first-order response time versus station airspeed. [Atmosphere](Atmosphere.csv) gives density and available thrust fraction versus altitude above sea level. The current ranges are 0–500 m/s and 0–22,000 m. Linear queries hold the nearest endpoint outside these ranges. Each engine has independent spool state under one shared throttle lever.
5. From the project root run the following with Python 3 on PATH. The first command rewrites the generated [Unity TextAsset](../../Assets/AzureFront/Lab/Resources/TwinFin.bytes). Refresh the Unity project before entering Play. The editor build preprocessor and FlightChecks reject stale data by comparing a fresh bake with the asset. Do not edit the generated file.

~~~powershell
python -B -X utf8 Tools/BakeFighter.py
python -B -X utf8 Tools/BakeFighter.py --check
~~~

[TestFighter](../../Tools/TestFighter.py) uses copies and example values from this baseline. Update the mutation fixtures after intentional retuning. It leaves Logs/FighterDoubleDrag.bytes for the next editor check. Regenerate that trial after edits or remove the trial file to skip that comparison. See [builds and optional diagnostics](../Areas/10.md). The solver has no trim controller.

## Source and geometry

[Conversion tool](../../Tools/ExtractSeablade.py) · [Part ledger](Seablade.json) · [Generated mesh](../../Assets/AzureFront/Lab/Resources/Seablade.bytes) · [Earlier image](../References/FighterReference.jpg)

Only the named XFA Seablade 6.1 XML was used. XML 27, client 0.7.11.104, SHA-256 708EA039ED024E35D8EA9AE362B4672FAB96C426948262E34B07DA71C62A537A. The ledger records all 111 IDs, roles, materials, pair IDs, links, source ratings and controls. The converter needs Python with NumPy and SciPy only when regenerating the airframe. From the project root, substitute the XML location below. The player and normal build use the derived assets without SP2.

~~~powershell
python -B -X utf8 Tools/ExtractSeablade.py "path/to/XFA Seablade 6.1.xml"
~~~

The converter composes assembly body poses with recorded part poses in meters. Rotations apply Z, X then Y. All body poses are identity in this snapshot. Connections identify neighbors and hinge parents. Both members of each mirrored pair already exist. For example, wing 12 extends toward +X and wing 15 rolls 180° toward −X. Fin 43 rises outward at 80° and fin 44 at 100°. The forward cone 7 is at positive Z. The engine axes pass through IDs 16 and 23 with zero rotation. Subtract (0, 3.8539, −1.5) from craft coordinates for every mesh vertex and force center. This estimated loaded center lies on the thrust plane, 0.262 m behind the wing quarter chord. It is independent of the save origin and bounds midpoint.

Fuselage v4 slices use rounded lofts with interpolated intermediate section placement. Wing v3 span stations, offsets and chords drive airfoil sections and control cutouts. The extractor reads visible theme slots after hidden colors. Material 0 is 6D7785. Recessed intakes, military nozzle shapes, tinted canopy, stock rails, bands and cosmetic stores are original approximations. The ledger includes retracted hardware and internal parts that generate no exterior mesh. Gear doors stay closed. Ailerons, rudders and all-moving tails rotate around derived hinges from the actual six solver deflections. Inboard Fowler flaps and slats remain stowed. The six flap parts include two rudders, two brake ailerons and two inboard flaps. Two slats complete the eight control parts. The separate pitch rotators drive the tails.

| Dimension | Save | Derived mesh |
|---|---:|---:|
| Span | 11.764 m | 11.513 m main panels, 11.862 m with store fins |
| Length | 16.522 m | 16.521 m |
| Height | 3.394 m | 3.312 m |

The 12,252-triangle neutral mesh includes estimated stock details. The tip store bodies span about 11.76 m. The projected cosmetic fin corners account for extra width. Cached save bounds do not establish which attached parts contribute. No global scaling was applied to force a bounds match.

## Physical interpretation

The integral of chord over span per side is 16.95625 m² main, 4.1990625 tail, 4.51875 upper fin and 0.7509375 lower fin. Twice their sum matches the saved 52.85 m². Projected side area of both fins on one side is approximately 5.19 m². Use 5.2696875 m² in their canted plane so orientation supplies projection. Weighted quarter chords define the station arms. Positions in the ledger are in fighter coordinates. The two jet axes are 1.09375 m apart.

Loaded mass 18,954.1074 kg divided by 52.85 m² gives 358.64 kg/m². Empty mass is 7,982.518 kg. The tank entries sum to 13,646.256, close to the saved 13,646.2549. The XML omits explicit units and density. Treat this as a volume-like quantity. The loaded figure already counts the flying configuration. Fixed principal moments 164,000 / 205,000 / 46,000 kg m² assume approximate mass RMS distances of 1.515 / 0.363 / 2.92 m along X/Y/Z for a concentrated body and lighter outer panels.

Both engines record Throttle, size 1.11, zero gimbal, afterburner false and threshold 0.95. PowerOutput 227,043.688 divided by loaded weight in newtons agrees approximately with the recorded 1.22106 ratio. Infer 113,521.844 N static per engine, with no second boost or reverse. Speed falloff, altitude scaling, spool lag and polar curves remain estimates. SP2 Drag 1126.46362 has no direct coefficient conversion. Body drag, atmospheric samples and dimensionless polars retain the earlier provisional curves.

Pitch rotators have 10° range, mirrored input inversion and a source speed of 0.25 with unspecified time convention. The simulation uses 60°/s for stabilators, 80°/s for ailerons and 120°/s for rudders, following the [University of Minnesota F-16 model, section 2.5](https://dept.aem.umn.edu/~./faculty/balas/darpa_sec/software/F16Manual.pdf#page=7) as representative actuator limits. Aileron and rudder travel is 30°. Aggregate effectiveness, slew and initial trim are engineering choices. At 3,000 m, 150 m/s and 0.909 kg/m³ the calculated equilibrium uses 5.061549° effective wing incidence, 1.514652° tail trim and 14.5724% throttle. This is a static force and moment calculation. No hands-off run was performed for 6.1.

## Controls and camera

[Guidance](../../Assets/AzureFront/Lab/FighterGuidance.cs) · [View and controller settings](../../Assets/AzureFront/Lab/Resources/SeabladeView.json)

The handling reference shows the aircraft below center at 0–2 s, independent roll at 2–8 s, descending pursuit at 12–19 s and low turns at 25–38 and 43–63 s. The video informs framing and motion only. Camera sensitivity is degrees per input delta unit, distance is in meters, framing is the vertical offset as a fraction of distance, angles are degrees, damping is per second and release time is seconds. The steering path reads mouse movement once per frame. The 50 Hz instructor uses target direction, air-relative incidence, speed, bank and body rates. Axis release blends over 0.22 s. In mouse assist RMB affects only the view. The ring indicates target direction and the small center mark projects the aircraft nose. Both are directional cues, not velocity markers. Offscreen directions are hidden.

### Input schemes and roll tuning

Sandbox saves Mouse assist (0), Keyboard (1) or Full manual (2) locally. I cycles modes for this sortie. The last two modes use continuous mouse orbit without steering marks. RMB centers the view. Full manual alone sends unmodified key demands to both travel stops. At 50 Hz each tick moves at most 1.6° on ailerons, 1.2° on stabilators and 2.4° on rudders.

The new aileron effectiveness is 0.12 versus 0.16, so full 30° deflection shifts each wing lookup by 3.6° instead of 4.8°. The instructor scales requested roll rate by 0.75 before rate feedback. Bank angle limits are unchanged. Actual roll depends on flow, inertia, damping and polar slope. A 25% reduction in command and effectiveness is not an exact speed guarantee throughout the envelope.

### Basic pitch stabilization

Mouse assist and Keyboard apply this stage once per 0.02 s tick after key priority and release blending. Full manual bypasses it. No torque, rate or attitude is imposed on the body. Roll and yaw are unchanged. The SeabladeView profile sets two independent strengths from 0 to 1, both initially 1. These are aircraft tuning fields, not player preferences. A weaker limiter allows more pull while a weaker damper permits faster rotation and more overshoot. Keep them independent of mouse sensitivity.

- Estimate incidence from air-relative body velocity plus the main wing mounting incidence. This approximates symmetric wing flow and does not predict the first local stall in a roll.
- Above pullStart (+9°) or below pushStart (−6°), reduce available command toward that extreme by limitSlope (0.12 per degree). Blend the capped and raw requests using limiterStrength. The other direction remains available.
- Subtract nose-up rate in rad/s times pitchDamping (1.75 s), damperStrength and the trim-speed to airspeed ratio clamped to 0.5–1.8. Clamp to ±1 before actuator travel and slew limits. This is a soft guard, not a stall guarantee or an altitude hold.

To reproduce the reported oscillation the temporary editor harness injected axis requests into FighterGuidance.Command and stepped FighterFlight in still air at 3,000 m, level entry, spawn throttle, 50 Hz. Logs/PitchAfter.cs and Logs/PitchAfter.csv retain the local diagnostic. Peak left wing incidence during five seconds of S was identical for Keyboard and Mouse assist override.

| Entry m/s | Full manual | Protected | Lowest protected pitch rate °/s |
|---|---:|---:|---:|
| 100 | 27.62° | 13.79° | −1.52 |
| 150 | 27.46° | 12.92° | 0 |
| 200 | 27.37° | 12.60° | 0 |
| 240 | 27.30° | 12.47° | 0 |

At 150 m/s a one-second pull and release gave −8.29°/s minimum in Keyboard and −25.39°/s in Mouse assist returning to its original target. Full manual with only the mass center shifted 0.25 m forward or aft peaked at 21.95° and 37.86°. Neither variant was retrimmed. This isolates sensitivity under the same initial input, not a new design recommendation. No rendered player or physical keyboard was involved.

### Historical cursor tracking revision (before roll, actuator and pitch protection changes)

The [F-16A sequence](https://youtu.be/4yWbZOE2H0E?t=242) and [Su-27 sequence](https://youtu.be/HmchYmLK1rg?t=107) informed the bank changes and pull through a turn. Video does not identify pilot inputs or gains. The ring still represents the raw requested direction. The instructor smooths its copy of that vector at 16 per second. It uses a speed-scaled arctangent bank demand (bankGain in inverse degrees), roll-rate anticipation, normal gravity compensation, sustained pitch-rate demand and bounded rudder correction. This changes neither the camera nor any aerodynamic table.

To diagnose sluggish convergence, a temporary Unity editor harness set world targets directly and advanced the actual FighterFlight Rigidbody in still air at 50 Hz from 3,000 m, level flight and spawn throttle. Numbers below are angular distances between nose and target in degrees, sampled after four seconds. Initial speed is not held constant.

| Step | Initial speed | Previous | Revised |
|---|---:|---:|---:|
| Right 5° | 150 m/s | 2.44 | 0.13 |
| Right 30° | 150 m/s | 10.69 | 3.53 |
| Up 10° | 150 m/s | 2.05 | 0.27 |
| Right 30° | 240 m/s | 14.44 | 6.46 |

Logs/FighterCursor0.log and Logs/FighterCursor4.log record 0.5, 1, 2, 4, 6, 8, 10 and 12 s samples. At 150 m/s a 90° turn reached 86.5° peak bank and 1.51° error after 12 s. Switching from +35° to −15° at two seconds at an initial 180 m/s gave 0.16° final error but briefly reached 15.2° left incidence. Incidence targets are not hard limits. These diagnostics exclude the physical mouse, camera and rendered player.

Normal launch selects Spear. The single fighter menu entry retains internal TwinFin data IDs. Manual overrides can exceed assisted incidence targets. Handling, stall recovery, inversion transitions, camera clearance and visual fit have not been evaluated in the 6.1 player. Historical captures, flight results and hashes under FighterChecks describe the earlier model only.
