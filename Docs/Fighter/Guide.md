# XFA Seablade 6.1 · table schema 1

[Controls](../../README.md) · [Flight decisions](../Decisions/Flight.md) · [Previous aircraft only](../FighterChecks/Report.md)

## Editing

The seven CSVs and Systems.json here are the editable flight definition. Use UTF-8, a decimal point and the exact headers. Keep the aircraft ID and nine case-sensitive station IDs. Order does not affect station binding. Each surface ID also identifies its control row. Every ID owns its own integrity, deflection and spool in StationFlight.state. Set integrity to zero for failure tests. Reset restores integrity and trim. Matching surfaces share read-only polar data. Geometry changes need a corresponding [model](../../Assets/AzureFront/Lab/FighterModel.cs) and station review.

1. Edit [Aircraft](Aircraft.csv) for mass, principal moments, center, Euler axes, starting altitude, level speed and throttle. Throttle is 0–1. Distances are meters, times seconds, mass kilograms, moments kg m² and rotations Unity Euler degrees. Aircraft coordinates are right, up and forward.
2. [Stations](Stations.csv) gives local pose, one half-surface area in m² and profile identifier. Engines use thrust with no area. Negative X Euler pitch raises a chord. Both wing normals point up. Fin normals face right with opposite vertical components. [Controls](Controls.csv) mixes pitch-up, right roll and right yaw into degrees at full command, then maps signed demand from trim to the corresponding stop and applies slew in degrees/s. Effect scales the lookup offset only. Independent tail roll gains permit differential mixing.
3. [Polars](Polars.csv) uses dimensionless CL and CD. Add increasing knots on whole degrees between matching −180° and +180° endpoints. The baker samples 360 unique entries per profile. Runtime interpolation wraps across the seam. [Body](Body.csv) uses unsigned incidence from 0 to 180° and 6 m² from Stations. Only the body uses full-flow drag. Wing and tail coefficients exclude the hull.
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

Fuselage v4 slices use rounded lofts with interpolated intermediate section placement. Wing v3 span stations, offsets and chords drive airfoil sections and control cutouts. The extractor reads visible theme slots after hidden colors. Material 0 is 6D7785. Recessed intakes, military nozzle shapes, tinted canopy, stock rails, bands and cosmetic stores are original approximations. The ledger includes retracted hardware and internal parts that generate no exterior mesh. The runtime creates moving gear and door proxies. Ailerons, rudders and all-moving tails rotate around derived hinges from the actual six solver deflections. Fowler flaps and slats share the high-lift travel signal. The six flap parts include two rudders, two brake ailerons and two inboard flaps. Two slats complete the eight control parts. The separate pitch rotators drive the tails.

| Dimension | Save | Derived mesh |
|---|---:|---:|
| Span | 11.764 m | 11.513 m main panels, 11.862 m with store fins |
| Length | 16.522 m | 16.521 m |
| Height | 3.394 m | 3.312 m |

The 12,192-triangle neutral mesh includes estimated stock details. The tip store bodies span about 11.76 m. The projected cosmetic fin corners account for extra width. Cached save bounds do not establish which attached parts contribute. No global scaling was applied to force a bounds match.

## Physical interpretation

The integral of chord over span per side is 16.95625 m² main, 4.1990625 tail, 4.51875 upper fin and 0.7509375 lower fin. Twice their sum matches the saved 52.85 m². Projected side area of both fins on one side is approximately 5.19 m². Use 5.2696875 m² in their canted plane so orientation supplies projection. Weighted quarter chords define the station arms. Positions in the ledger are in fighter coordinates. The two jet axes are 1.09375 m apart.

Loaded mass 18,954.1074 kg divided by 52.85 m² gives 358.64 kg/m². Empty mass is 7,982.518 kg. The tank entries sum to 13,646.256, close to the saved 13,646.2549. The XML omits explicit units and density. Treat this as a volume-like quantity. The loaded figure already counts the flying configuration. Fixed principal moments 164,000 / 205,000 / 46,000 kg m² assume approximate mass RMS distances of 1.515 / 0.363 / 2.92 m along X/Y/Z for a concentrated body and lighter outer panels.

Both engines record Throttle, size 1.11, zero gimbal, afterburner false and threshold 0.95. PowerOutput 227,043.688 divided by loaded weight in newtons agrees approximately with the recorded 1.22106 ratio. Infer 113,521.844 N static per engine, with no second boost or reverse. Speed falloff, altitude scaling, spool lag and polar curves remain estimates. SP2 Drag 1126.46362 has no direct coefficient conversion. Body drag, atmospheric samples and dimensionless polars retain the earlier provisional curves.

Pitch rotators have 10° range, mirrored input inversion and a source speed of 0.25 with unspecified time convention. The simulation uses 60°/s for stabilators, 80°/s for ailerons and 120°/s for rudders, following the [University of Minnesota F-16 model, section 2.5](https://dept.aem.umn.edu/~./faculty/balas/darpa_sec/software/F16Manual.pdf#page=7) as representative actuator limits. Aileron and rudder travel is 30°. Aggregate effectiveness, slew and initial trim are engineering choices. At 3,000 m, 150 m/s and 0.909 kg/m³ the calculated equilibrium uses 5.061549° effective wing incidence, 1.514652° tail trim and 14.5724% throttle. This is a static force and moment calculation. See [measured neutral flight](Foundation.md).

## Controls and camera

See [flight systems and diagnostics](Foundation.md), [controls](../../README.md) and [camera settings](../../Assets/AzureFront/Lab/Resources/SeabladeView.json). Rerun the baker after extracting the two fighters because extraction updates wheel paths and doors in Systems.json.
