# XFA Recon and S-70 Spear

[Flight](../Areas/01.md) · [Models](../Areas/08.md) · [Controls](../../README.md)

Run `python -B Tools/ExtractSeablade.py "<craft.xml>"` once per named XML 27 file with NumPy and SciPy. The converter reads the original without writing to it. Each ledger gives the source SHA-256, source specifications, material slots and transformed part roots in meters. The shared coordinates are right, up and forward. Check changes to the ledger against the separate flight settings before reusing a new craft revision.

## XFA Recon

[Ledger](Recon.json) · [Airframe](Recon/Aircraft.csv) · [Stations](Recon/Stations.csv) · [Controls](Recon/Controls.csv) · [Thrust](Recon/Engines.csv)

Part 68 sets the origin at (0, 4.433257, 0.4183826). Part 69 marks the lift reference at approximately (0, 0.787537, −0.9806224) relative to mass. The two main panels each measure 12.36875 m² and the stabilizers each measure 3.15 m². Preserve the tail quarter chords. Adjust the main quarter chords by about 5 mm down and 5 mm forward so the horizontal surfaces’ area-weighted center matches part 69. The instantaneous resultant moves with angle, control input and local flow. The fin contributes another 2.59875 m². The span follows the actual 5.35 m wing sections on each side.

The 74-part source yields 7,824 triangles including five hinged controls, simplified canopy, sensor and two six-blade rows. The runtime adds moving gear. Interiors and racks are omitted. Propeller speed follows estimated RPM from the propulsion station. The 7,207.692 kg loaded mass comes from the source. Inertia, control effectiveness, propeller thrust curve and body reference area are estimates. Recon shares Seablade air, hull coefficients and polars with separate [flight settings](Recon/Systems.json). Run `python -B Tools/BakeFighter.py` to compile both flight tables and use `--check` to compare them.

## S-70 Spear

[Ledger](S70.json) · [Settings](../../Assets/AzureFront/Lab/Resources/Spear.asset) · [Force allocation](../Decisions/Flight.md)

Part 108 sets the origin at (0, 6.682862, −6.232838). The 109-part source has no separate named lift marker. Four vertical forces act at the actual module roots. The static S70 mesh has 10,104 triangles plus separate live weapon and turbine assemblies. The hull follows the XML length of 98.15 m. The existing game mass stays at 4,000 t. Hull collision and moving nacelles are simplified. Small fins are visual only.

| Part | X | Y | Z |
|---|---:|---:|---:|
| ANT1 bow | 0 | 3.148438 | 20.635978 |
| ANT2 starboard | 3.2188 | 3.148438 | −2.726562 |
| ANT3 stern | 0 | 3.148438 | −22.564042 |
| ANT4 port | −3.2188 | 3.148438 | −2.726562 |
| 30 / 32 aft turbines | ±9.43452 | 0.784920 | −11.928162 |
| 73 / 78 forward turbines | ±9.136148 | −2.792319 | 8.298384 |

The three hull stations use z = −24, 0, 32 m with weights 0.32, 0.44 and 0.24. Their weighted arm vanishes in uniform flow. These are engineering choices. Each samples velocity plus angular velocity crossed with the arm. The four modules each supply up to 21 MN, preserving 84 MN total. Four 1.838507 MN turbines retain combined 2°/s tilt and swivel travel. Axial resistance gives 275 km/h at full level power. Descent or external impulses may exceed this speed.

## Balance diagnostic

Unity batch physics with 0.02 s steps, no rendered models, still air. Local log `Logs/S70Balance.log`. S-70 started at 210 m, assisted, throttle held from idle. Speeds at 39.98, 40 and 240 s were 199.9507, 200.0130 and 274.9857 km/h. Altitude remained 210 m to logged precision. At twice normal mass the bow module reaches capacity. At 40 s the overloaded run measured 118.5829 km/h, 209.3928 m and 0.52° pitch. Recon started at 3,000 m, 125 m/s, 11.7633% power with neutral input. At 20 s the logged altitude and speed were unchanged.

Windows build log `Logs/S70Windows.log` lists both meshes and ReconFlight.bytes. Visual alignment in motion, combat, network play and off-trim handling were not assessed in this diagnostic.
