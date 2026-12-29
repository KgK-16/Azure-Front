# XFA Seablade 6.1 flight comparison

## Scope and evidence

The local SP2 0.7.11.104f sandbox and AF editor physics ran all 20 schedules and 12 controls each. Only Seablade is covered by this report. Source XML SHA-256 matches [the ledger](../Fighter/Seablade.json). The named save and editor snapshot were identical for this aircraft. The recorder used the built-in SP2 GameMod loader in a local solo session. The first series used a development host to iterate on the recorder. The packaged standalone mod loaded and recorded in SP2. The complete series was not repeated through the packaged launcher. No SP2 binaries are included.

The AF probe is editor-only. It runs FighterFlight, the keyboard instructor with angle protection, and WheelContact on a flat plane. No flight coefficients, control laws or gameplay assets were changed. Output under Logs/SP2/SeabladeStudy includes Seablade.html, Results.csv and 64 raw CSV files. The archive is Logs/SP2/SeabladeStudy.zip. No player build is required.

## Interpretation

- **Speed.** At 3,000 m, level flight from 240 m/s reached 718.72 m/s in SP2 and 331.32 in AF at 230 s. Changes over the last 10 s were +0.07 and 0.00 m/s, with final height errors below 0.3 m. These are configuration-specific plateaus. The 120 s trial alone understated the gap. A level run from 150 m/s reached 337.04 versus 296.12 m/s in 30 s. Check thrust versus speed and high-speed drag separately before tuning. Speed differences alone cannot identify either coefficient.
- **Roll.** At 110, 150 and 240 m/s initial speeds, peak rates were 90, 114 and 170 deg/s in SP2 versus 118, 145 and 143 in AF. Reversing at 2 s took 0.30 versus 0.60 s to change the sign of rotation. Inspect the rate request, reversal damping and available authority together. A single scale factor would worsen one end of the range.
- **Pitch.** At 150 m/s the peak rate was 25.82 versus 19.46 deg/s. At 240 m/s it was 45.53 versus 45.12 deg/s, yet normal acceleration peaked at 9.95 versus 6.43 g. Body rotation and path curvature are separate calibration targets.
- **Neutral.** With 60% power and zero axes from 150 m/s, SP2 lost 1,040 m over 15 s and AF lost 0.95 m. From 240 m/s SP2 lost 906 m and AF gained 24 m. The inputs do not represent the same control law. Do not copy the dive into AF. Establish comparable trim and check the longitudinal axis before attributing the difference to wing incidence or mass placement.
- **Energy and turns.** The 25 s zero-throttle run lost 23.87 versus 30.84 m/s, but SP2 also lost 23.54 m versus 0.92 m. The final 10 s glide ratios in card 5 were 12.01 versus 10.70 near 105 m/s. These are path ratios during deceleration. The banked run held about 45 degrees but continued accelerating, so it did not identify a steady turn radius.
- **Slow flight and runway.** The slow pull reached 25.28 versus 7.72 degrees of body incidence. Neither this maximum nor the minimum speed of card 32 establishes a stall. The first 1 m rise came after 687 versus 512 m. At the approach height threshold the descent rates were 17.76 versus 0.71 m/s. SP2 bounced and lost all but one part. AF repeatedly bounced and was still moving at 96 m/s at 25 s. Reject both as reference landings. An independent stop from 60 m/s took 483 versus 417 m to below 1 m/s.

## Protocol

Each card uses a fresh aircraft, heading 50 degrees, full initial fuel, and a common pilot schedule in [PairedProbe.cs](../../Assets/AzureFront/Diagnostics/PairedProbe.cs). SP2 settles for 1 s, then preconditions airborne cases for about 4 s at 60% power before resetting pose and velocity. Engine state and small fuel consumption persist. AF starts from its native spawn reset. Ground starts use different resting references. The SP2 sandbox uses its own scenery. SP2 ran accelerated at 100 physics steps per simulated second, AF at 50. Rendering, input scheduling and control response can differ. An AF repeat matched 31 files byte for byte. Card 16 varied by at most 0.001 per recorded channel. There is no statistical uncertainty estimate for SP2.

Each row records time in seconds, height in meters, world velocity magnitude and vertical speed in m/s, body angles in degrees, local pitch/roll/yaw rates in deg/s, estimated normal acceleration in g, integrated horizontal distance in meters, normalized requests and remaining fuel. The first g sample is a placeholder. Incidence uses the aircraft body frame and world velocity. SP2 main cockpit orientation differed by 4 degrees at rest. This is neither cockpit AoA nor panel AoA. Wind was not independently measured. Gear and flap channels are commands. Control feedback follows the same schedule in both games and can produce different commands. The SP2 input override uses negative pitch for nose up. AF uses positive pitch.

| Card | Test | Measured scope |
|---|---|---|
| 1–2 | Full power and height correction | 30 and 120 s, start 150 m/s |
| 3 | Zero throttle | 25 s, vertical speed correction. No separate engine cutoff |
| 4 | Climb | 25 s, speed-dependent climb request |
| 5 | Glide | Zero throttle with speed feedback |
| 6–7 | Pull and roll | Full input from 0.5 to 3.5 s |
| 8 | Banked turn | Full power and 45 degree target for 36 s |
| 9–10 | Roll reversal and yaw | Reverse at 2 s or hold full yaw for 3 s |
| 11 | Release | 65% pitch from 0.5 to 1.3 s |
| 12–13 | Neutral | 150 and 240 m/s for 15 s |
| 14–15 | Slow pull and recovery attempt | Start 110 m/s, pull until 6 s, card 15 then requests level flight |
| 16 | Ground launch | Rotate above 85 m/s. Gear stays requested down, so late overspeed data are unsuitable |
| 17–18 | Flap and gear requests | Original start exceeds AF gear limit. Use 25–27 for the comparison |
| 19 | Short final | Start 16 m above reference, 101 m/s forward, 3 m/s down, brake below +0.2 m |
| 20 | Braking | Separate ground start at 60 m/s |
| 21–24 | Rate checks | Pull and roll at 240, rolls at 110 and 115 m/s |
| 25–27 | Clean, gear, flap | Matched starts at 101 m/s, zero power. Path divergence prevents direct drag inference |
| 28 | Extended level speed | 230 s from 240 m/s |
| 29–31 | Glide samples | 101, 126.25 and 151.5 m/s starts |
| 32 | Deceleration | 80 s at zero throttle with level request |

## Reproduction on the tested Windows installation

Use the [permanent installation](Recorder.md) and Tools/SP2/Run.ps1 -Aircraft Seablade for a new solo series. SP2 may select the editor snapshot even when given a named craft. The wrapper backs up AppSettings.xml and __editor__.xml to the run folder before temporarily staging the selected craft. It restores the editor snapshot on exit and leaves the mod installed. Keep the backup if interrupted. Ordinary game launches without -afRecorder do not activate the test pilot. The launcher wrapper was syntax checked. The measured runs used manual staging.

Run the Unity editor in batch mode on the AF project with -executeMethod AzureFront.Lab.PairedProbe.Run -quit. Then run python -B Tools/SP2/Compare.py with the SP2 output directory as argument. Without an argument it reads Logs/SP2. The analysis uses NumPy, validates durations and sample intervals and writes a downsampled chart plus full-rate CSVs. The landing annotation describes the recorded baseline. Reassess it before interpreting new runs.
