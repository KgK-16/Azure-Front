# Keyboard envelope investigation

## Rate and load controller revision

Run AzureFront.Lab.EnvelopeProbe.Run in Unity batch mode. Logs/Envelope.csv now has 108 finite traces at 50 Hz. Logs/FlightBefore/Envelope.csv retains the 88 original runs. Logs/Envelope.html overlays previous protected runs. Logs/Envelope.zip includes both raw datasets. Direct runs bypass FBW. NoTrim now removes the new feedforward contribution before protection. These controls are diagnostic, not player options.

| Measure | Seablade before → after | Recon before → after |
|---|---|---|
| Full power neutral height gain in 60 s, m | 6400.64 → 14.96 | 2934.89 → 2.58 |
| 240 m/s neutral height gain in 10 s, m | 368.88 → 19.48 | 263.70 → 39.64 |
| Reference roll over seconds 2–3.5, deg/s | 89.99 → 140.78 | 74.71 → 111.61 |
| 240 m/s roll over seconds 2–3.5, deg/s | 76.62 → 140.29 | 65.91 → 115.39 |
| 240 m/s protected pull peak g | 3.68 → 6.38 | 4.51 → 7.49 |
| Resting pitch, degrees | 1.33 → 1.33 | −3.65 → 0.27 |

Neutral uses gravity projection and the current density, mass and speed. No altitude target exists in gameplay. The separate level case uses scripted altitude feedback. Sustained turn uses a scripted 40 degree bank and vertical speed correction. After 30 s bank reached 40.02 and 40.03 degrees, with 48 and 12 m height loss respectively. Roll integration reached one revolution in about 3.0 and 3.64 s after command onset. This is body-axis rotation. A roll alone does not maintain altitude.

Departure commands retraction above 8 m. Approach starts 55 m above a flat plane with gear up and scripted speed and flare control. Both modes touched down near −1.30 and −1.38 m/s respectively and stopped within 50 s. The separate stress launch leaves gear down deliberately. No rendered gear clearance check. The original turn input now loses 95 m on Seablade, gaining 26 m on Recon. The original script offers no vertical correction. Slip during full roll rose to 7.0 and 5.7 degrees. Further coordination work may be useful.

36 static sweeps span 500, 3000 and 6000 m, four fuel fractions and available flap states. The lift-only estimate uses peak vertical force at 100 m/s with neutral controls, including tail force. It does not impose moment equilibrium. At 3000 m full mass the implied minimum speeds were 88.1 m/s clean and 83.2 m/s flapped for Seablade and 63.9 m/s for Recon. Do not treat these as certified stall speeds. Full throttle neutral results above apply to the loaded starting configuration. No player input, performance or general envelope guarantee.

## Archived pre-revision investigation

Unity batch entry AzureFront.Lab.EnvelopeProbe.Run. Editor only. Aircraft and controller files unchanged. Outputs in Logs/Envelope.csv and Logs/Envelope.log. 50 Hz scripted physics, separate fresh body per run, no renderer, input hardware or mouse. All 88 traces reached the intended length with finite numeric samples. First 52 combinations comprise two aircraft, 13 maneuvers and both AoA switch positions. Remaining 36 include high-speed starts, direct actuator requests and neutral trim isolation. Direct bypasses control laws. NoTrim subtracts only the final trim contribution after mixing on neutral trajectories. It is an approximation if output clips.

Reference atmosphere at 3000 m, loaded mass, 150 m/s Seablade or 125 m/s Recon. Most tests last 10 s with a 0.5–3.5 s positive axis step. Turn requests 35% pitch and 65% roll for the first 0.48 s of that step, then pitch alone. Stall starts at 85 m/s with idle power and five seconds of pull. Engine, left wing and first store events occur at 0.5 s. Recon has no store. Climb uses full power. Acceleration lasts 60 s without steering. Landing starts at 3 m with 65 m/s forward and 2 m/s down, brakes held. Launch starts at 2.5 m, full throttle, pitch up while forward velocity exceeds 62 m/s. Both use a flat plane for 20 s without retracting gear. These are open-loop probes, not complete pilot procedures. Sampled poses precede integration by one tick. Left wing alpha is unreliable at rest or after removal.

## Diagnoses

- At a 240 m/s level start the initial normal loads were 2.56 and 3.69 g. Initial nose-up moments were only 0.43 and 262 Nm. The trajectory bent upward before appreciable pitch rotation. After ten seconds neutral FBW gained 369 and 264 m, identical with protection disabled. Direct neutral gained 577 and 809 m. Removing trim correction gained 518 and 694 m. Current trim helps but cannot find equilibrium from rate feedback alone.
- Solving vertical force and pitch balance with the actual station solver at 240 m/s gave body incidence −3.080° and −2.704°, normalized pitch −0.273 and −0.192, tail angles 3.83° and 8.24°. This is instantaneous normal balance with the starting throttle. Axial acceleration is unconstrained. Both solutions are within travel. Schedule neutral incidence and tail feedforward by speed, density, mass and configuration. Keep a separate body-rate loop and do not force altitude.
- At 240 m/s mean roll over 2.0–3.5 s was 76.6 and 65.9 deg/s against requests 140.4 and 111.7. Direct full ailerons reached 254.7 and 313.7 deg/s over the same window. Rate feedback loses authority as speed rises. Use an inverse steady roll model plus feedback, retaining rate caps. Pitch and yaw require separate tuning. Do not equate pitch rate with trajectory turn rate during changing incidence.
- At low speed the limiter reduces peak incidence and improves height retention. It does not explain weak fast response. Nominal 9/7 g requests exceed available lift in some regimes. Validate achievable load before changing polar slopes. Investigate near-zero speed angle reporting, launch rotation and overspeed gear loss separately.

No gameplay or model changes, player build or performance claims. The scripted launch does not issue a gear-up command. Seablade with protection crossed 135 m/s and lost the gear as configured. Recon store release is a negative control.
