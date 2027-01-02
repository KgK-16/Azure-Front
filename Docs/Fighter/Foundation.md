# Aircraft flight foundation

[Controls](../../README.md) · [Flight area](../Areas/01.md) · [Seablade profile](Systems.json) · [Recon profile](Recon/Systems.json)

## Scope and implementation status

Decision numbers follow the approved 122-item review. Seablade and Recon run the new path in solo Sandbox. Spear retains its four thrust vectors, four vertical loads, three resistance stations and existing networking. Ship migration is future work. The original implementation uses AF coefficients and the owner's craft data.

| Decision | Delivered behavior and boundaries |
|---|---|
| 1–8 | One rigidbody, typed station data, shared baked profiles and visual ownership. The 50 Hz step reads pilot input, requests rates, moves actuators, schedules panels, calculates propulsion and hull, sums loads, then submits forces and wheel contacts. F8 records samples. No electronic delay or articulated debris. |
| 9–15 | Three shared polars sampled every degree, interpolated and wrapped. Existing knots are all integral degrees. Wing samples share the parent actuator and area. One to three symmetric samples per half-wing, two for Seablade and one for Recon. Optional local flow offset defaults to zero. Pressure uses the chord and normal projection. |
| 16–24 | Existing static stall peaks at 15 degrees. Flaps and slats modify the curve. Incremental induced drag is relative to the authored clean trim. Body side and vertical drag supplement axial drag. No dynamic center of pressure, Cm, hysteresis, deliberate asymmetric stall or wake simulation. Existing reverse-flow coverage retained without a new model. |
| 25–33 | Height and interpolated density. Constant sound speed of 1225 km/h for the simple supersonic wing correction. Ground proximity reduces incremental induced drag. No temperature, variable sound speed, transonic ramp, weather or water dynamics. Water remains an impact boundary. |
| 34–42 | Keyboard first. Rate feedback on three axes, mass-independent demand scheduling by density and speed. Control travel is limited by the physical actuator. No rate-error integral, electronic slew, failure simulation or pressure sensor. L toggles the soft predictive AoA protection alone. |
| 43–52 | Positive and negative maneuver requests scale with speed. Bank rate is bounded. Slip correction, coordinated yaw, neutral pitch trim and per-profile intervention remain active with L off. Positive and negative load accumulate separate signed exposure according to the [pilot profile](Vehicles.md). At full exposure controls lock for 3.5 s. This gameplay effect uses body normal force over weight, excludes wheel shocks and never clamps physical g. |
| 53–64 | Mouse and Keyboard share FBW. The mouse controller blends nose and velocity error, rolls before pulling, anticipates angular travel and moderates low-speed demand. Independent key overrides return over 0.22 s. No automatic altitude hold or terrain escape. Three-second terrain projection gives a visual and spoken warning during descent with gear up. Full manual is reserved for the development probe. |
| 65–74 | Mixed rate-limited actuators, visual hinge motion, split brakes and aggregate lift/drag effects. F cycles automatic, up and down on Seablade. Auto travel varies from 67 to 109 m/s. Fowler translation and slat extension are approximate. Spoiler and sweep coefficients are optional foundations with no fitted current hardware. No jam or hinge load simulation. |
| 75–86 | Per-engine state, start/stop, altitude and speed curves, thrust lag, no jet RPM simulation. Optional boost above 95% throttle and vector angle are zero on both aircraft. Recon has a simplified shaft-power cap, RPM estimate, pitch scale, windmilling and feather command. Propeller pitch changes thrust, not individual blade meshes. No propwash or torque. |
| 87–94 | Loaded mass, station and store estimates. Structural removals change balance and diagonal inertia. Fuel is consumed continuously and affects scalar mass at 75, 50, 25 and 0 percent. Tank support includes optional external fuel on stores. Loaded reference already includes store drag. J releases one of six Seablade stores, subtracting its drag and mass. No firing, tank selection or fuel transfer. |
| 95–104 | XML wheel tracks fitted to deployed centers. Runtime rods, wheels and bay plates are proxies. Gear commands reverse during travel. Only fully extended, commanded-down gear receives drag, contact or overspeed damage. Above 135 m/s the extended gear is lost. Simple spring/damper, tire slip, brake and steering forces use terrain height or the range strip. No ground-specific FBW mode. Optional deck impulse and arrest logic requires a carrier profile. No actual carrier or hook mesh. |
| 105–116 | The local combat proxy routes damage through FlightSystems.Hit and Detach. Damage reduces structural reserve and panel efficiency with modest extra drag. Controls remain functional until separation. Engine hits stop thrust. Wing stores and the Recon tail chain follow removal. Affected mesh groups disappear without debris physics. No automatic stress fracture, leaks, fires, avionics failures or active damage compensation. The nearest station is an approximation. |
| 117–121 | Full and reduced sample counts share all state. Detail uses distance hysteresis and an acceleration gate. Only local fighters exist today. Parallel Burst panel jobs use persistent native buffers for active aircraft. Completion precedes ordered reduction. No strategic mode or measured performance gain. |
| 122 | Model-free batch diagnostics in FighterMeasures.cs. Use Unity batch mode with -executeMethod AzureFront.Lab.FighterMeasures.Measure and optionally -pitchOnly. CSV files are written to Application.persistentDataPath. Available scenarios include trim, pull, roll, yaw, stall, engine loss, wing loss, store release, turning, climbing, acceleration, landing and takeoff. These short input sequences are diagnostics, not certified performance envelopes or automated pass criteria. |

## Current rate and load controller

The controller maps pitch intent to estimated normal load, translates it into incidence and pitch rate, and feeds the tail command forward. A small per-aircraft curve corrects high-speed trim. Empirical coefficients describe these airframes only. Neutral uses projected gravity and acceleration compensation without a stored altitude. Roll feedforward is scaled by available authority. Yaw input sets a slip bias. The normalized intervention setting blends residual feedback while retaining neutral trim. See [current measurements](../FighterChecks/Envelope.md).

## Historical pitch investigation

The isolated Unity physics scene ran at 0.02 s, no models, from 3000 m with Keyboard FBW and the limiter enabled. S-equivalent demand was applied for three seconds after 0.5 s at neutral. Hold is the min–max left wing incidence during the last 1.5 s of the pull. Peak includes the entire eight seconds. Both aircraft held 3000.0 m at displayed precision in separate eight-second neutral runs at their own reference speeds.

| Initial m/s | Seablade peak ° | Seablade hold ° | Recon peak ° | Recon hold ° |
|---|---:|---:|---:|---:|
| 100 | 13.10 | 11.72–11.94 | 12.00 | 10.91–10.99 |
| 150 | 11.38 | 10.69–10.87 | 9.11 | 8.75–9.11 |
| 200 | 9.15 | 8.84–9.12 | 6.34 | 5.92–6.33 |
| 240 | 7.47 | 7.08–7.46 | 5.00 | 4.74–5.00 |

See Logs/PitchDiagnosis.log. This checks one historical pitch problem. It does not evaluate mouse tracking, rendered aircraft, landing, blackout, failures, LOD transitions or frame cost. Profile gains, strengths, tank density, gear loads and speed thresholds are provisional. The airframes are still prototype meshes.

