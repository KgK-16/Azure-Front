# Azure Front implementation and verification history

[Current build notes](Areas/10.md) cover the latest local work. The entries below retain the original conditions and limitations. Named logs are local records, and historical checks or launch instructions may refer to a different build.

## Earlier architecture build · 0.2.5

Unity 6000.3.28f1 completed AzureFront.Editor.LabBuild.Windows with exit code 0 in Logs/ArchitectureWindows.log. The build entry now checks the BattleTuning asset, keyboard action asset and common HUD stylesheet along with scene inputs. The previous compile found an unqualified FormattableString in HostSession. Using the System namespace fixed it. The final log reports Build Successful and no C# compiler or shader errors. The local Windows folder contains the launcher, UnityPlayer, data and six AzureFront runtime assemblies. The editor-only Tests assembly stays outside the player.

[Architecture](Decisions/Architecture.md) describes the scope. Player probe and benchmark implementations are compiled under UNITY_EDITOR or AF_DIAGNOSTICS. The regular player rejects probe and bench launches. Historical measurements and checks below predate this change. There was no gameplay run, benchmark, paired process check, screenshot or GPU capture for this revision. Compilation does not establish parity, network recovery or a performance gain.

## 0.2.5 review corrections

Unity 6000.3.28f1 built Windows with AzureFront.Editor.LabBuild.Windows (exit 0, local Logs/ReviewWindowsFinal.log). That earlier player used Assembly-CSharp.dll. The 0.1 s maximum timestep caps catch-up at five 20 ms steps. GridBench derives default spacing from Battery.Reload. No benchmark was run.

| Review IDs | Implementation and evidence |
|---|---|
| B1, B3, B4, B8 | CombatChecks.DiagnoseReview returned 0 (local Logs/ReviewFailures2.log). HE disabled the near turbine while preserving the hull and far turbine. Follow-up AP through the destroyed turbine cost 300 hull HP. Radar detected all 360 aft bearings at 7 km with proximity and optics disabled. The initial CIWS correction aligned 0/40 steps (Logs/ReviewFailures.log). With inbound range-rate correction the pre-aimed mount aligned 40/40 steps at 480 m/s from 1,500 m. This measures readiness only. |
| B2, B5 | CombatOperations.DiagnoseSupply returned 0 (local Logs/ReviewSupply.log). A HUD-free 1v1 launched a missile, consumed a flare and powered radar. Injected stock depletion and sampled ticks confirmed AI refill at 2,500 ticks and no refill one tick early. Exhaustion waited for an active missile, then scored 9,000/9,000 above 15,000/30,000 after cancellation. No navigation or full battle was simulated. |
| B6, B7, B9, B11, B14, B19 | [Pilot behavior](Decisions/Duel.md), [surface damage](Decisions/Flight.md) and [turn drag](Decisions/Projectiles.md) reviewed in source. Coefficients and balance remain provisional. |
| B10, B15–B18, B20, B23 | [Controls and HUD](Areas/07.md), [audio and interpolation](Areas/08.md) reviewed in source. No rendered player or physical input checks. |
| B12, B13, B21, B22 | [Loopback](Areas/09.md), time settings, reload interval and [render settings](Areas/06.md) checked in source. No live socket, frame or GPU measurement. |

The focused diagnostics preceded final integration edits, including the equivalent catalog-based ammunition penetration check. The Windows build covers the final code. Prior combat percentages below predate these changes.

## Missile lead point comparison

[Lead point run](FighterChecks/AirCombatLead.csv) versus the [previous focus run](FighterChecks/AirCombatFocus.csv) used the same 124 trials and 130 shots. The main set retained 54/54 damage cases without flares and 36/36 radar damage cases with a flare. IR with one flare changed from 13/18 to 16/18, including 5/6 pursuit, 5/6 crossing and 6/6 head-on. Both versions recorded 14 diversions. Extra IR timings stayed at 6/7. Only SAR missed after launcher radar shutdown. Both proxies took damage in all mutual trials. These scripted inputs do not establish gameplay probabilities.

Logs/PointCheckFinal.log records 37 checks, including lead at release for five missile profiles, no cruise altitude bias, stationary observations, temporary loss, interrupted recovery and moving decoy prediction. The duel uses IR, AR and SAR only. No full optical or emitter engagement was simulated. Both lead point runs produced identical CSVs. AzureFront.Editor.LabBuild.Windows returned 0 (Logs/PointBuild.log).

## Earlier air combat comparison

The original 124 scenarios (130 shots) were replayed with identical initial conditions and input schedules. The [steering-only run](FighterChecks/AirCombatSteering.csv) retained the old flare logic. The [combined run](FighterChecks/AirCombatFocus.csv) and its repeat matched byte for byte. All rounds terminated. Compare rows by the first eight columns. The unchanged probe records diversion and permanent loss separately. A temporary diversion does not imply a miss.

| Damage cases | Original | Steering only | Combined |
|---|---:|---:|---:|
| Pursuit, no flare | 18/18 | 18/18 | 18/18 |
| Crossing, no flare | 0/18 | 18/18 | 18/18 |
| Head-on, no flare | 9/18 | 18/18 | 18/18 |
| IR with one flare | 0/18 | 0/18 | 13/18 |
| AR and SAR with one flare | 18/36 | 36/36 | 36/36 |
| Additional IR timings | 0/7 | 0/7 | 6/7 |

In the main paired set IR diverted 14 times and still damaged the proxy in nine of those cases. The other four shots never diverted and all four damaged the proxy. The IR change left every radar shot and every no-flare row identical to the steering-only run. Only SAR missed when the launching radar went silent. Both aircraft took damage in all six mutual trials. The 28 sensor checks passed (Logs/FocusSensors.log), including temporary distraction, continuity, flare reuse and track recovery. Results cover the stated key schedule only. The lack of misses without decoys merits separate balance review. AzureFront.Editor.LabBuild.Windows returned 0 (Logs/CombatWindows.log).

## Original two-aircraft combat measurements

[AirCombatProbe.cs](../Assets/AzureFront/Diagnostics/AirCombatProbe.cs) is an editor-only batch fixture. Use Unity 6000.3.28f1 with `-batchmode -nographics -quit -projectPath "<project>" -executeMethod AzureFront.Lab.DuelProbe.Run -logFile Logs/AirCombatProbe.log`. Compare Logs/DuelProbe.csv with the [recorded rows](FighterChecks/AirCombat.csv). Two complete runs returned 0 with identical CSV bytes. Each covered 124 trials and 130 shots. The six mutual trials have two rows each sharing the final HP.

Two Seablade rigid bodies start at 3,000 m, 150 m/s and 500 HP each. Their trigger boxes measure 9 by 3 by 13 m. Missile trigger radius is 1 m. Simulation runs at 50 Hz. The second aircraft starts ahead at 1, 3 or 5 km, flying parallel, across or toward the first. Both use 60% power and keyboard guidance. With keys enabled the second aircraft receives D for ticks 0 through 34 and S for ticks 50 through 174. The fixture injects axes directly, uses actual flight solvers, sensors, release, flare, missile and damage routines, and substitutes a second aircraft rack for the fleet launcher. It calls private release and decoy handlers directly and primes the reverse radar contact in mutual trials. No rendering, terrain, physical input, AI decisions, station damage callbacks or post-hit survivability assessment. Both aircraft use the shared default heat calculation. This fixture does not add a playable aircraft duel.

The first 108 rows compare 54 pairs with and without one flare from aircraft 1 at tick 50. Damage means HP decreased. All three profiles without flares scored 6/6 in pursuit, 0/6 crossing and 3/6 head-on. Only neutral head-on targets took damage. IR diverted on all 18 flare trials and scored 0/18. AR and SAR retained 9/18 each with identical paired telemetry. Seven additional IR pursuit trials at 3 km with different flare times also diverted. In three pursuit trials with the launcher radar switched off after one second only SAR lost track and missed. In simultaneous head-on launches at 3 km both took damage without flares. With a flare from aircraft 1 only IR spared that aircraft. These deterministic cases are not probability estimates.

CSV age and lockTicks are counts. Event ticks start at zero and -1 means absent. minCenterM is the smallest sampled missile to target center distance before the aircraft physics step, not swept surface clearance. hp0 and hp1 describe whole proxy HP. Heat, Active and SemiActive denote IR, AR and SAR. A diverted missile may continue moving for many seconds.

The existing ship probe source was reconstructed after a filename collision. Ordered method signatures, instruction listings and debug line positions for both coroutines and the local projection function matched the pre-test editor assembly. The text fingerprint changed. The ship probe was not executed.

## Radar source and cone correction

The focused Unity editor reproduction AzureFront.Combat.GuidanceChecks.SensorIsolation passed 23 assertions (Logs/SensorIsolation.log). It covers ally-only illumination, source loss and restart, a fresh source ping, front and rear at launch for six guided profiles, AR without team visibility, changing velocity with fixed bearing, bearing drift, signal loss, reacquisition and slot reuse. The check calls the sensor and guidance code directly. It does not measure intercept outcomes or frame cost. LabBuild.Windows returned 0 (Logs/GuidanceBuild.log).

## Armament foundation

Unity 6000.3.28f1 LabBuild.Windows completed with exit code 0. The installed player assembly contains Armament, CombatOperations, Guidance, PhysicsPoint, FireAssessment, PowerBus and HudArmament. Build log in Logs/Armament.log. Static integration review only. No playthrough, numerical flight trial, combat regression, multiplayer or performance measurement was run for this revision. Earlier measurements are historical.

## SP2 recorder

[Permanent recorder and pulse comparison](FighterChecks/Recorder.md) adds passive sampling, 12 free windows and 27 constrained measurements in one SP2 launch. The short AF comparison is editor-only. Two native Seablade maps passed coverage checks. The 240 m/s, 24 degree block was noisy.

## SP2 comparison

[Seablade study](FighterChecks/SeabladeStudy.md) covers the recorder, editor-only paired probe, 32 runs per simulator, scenario limits and reproduction. No runtime tuning.

## Load control revision

[Updated envelope probe](FighterChecks/Envelope.md) completed 108 traces including 88 repeated cases and 36 additional static sweeps. Logs/ControlRevision.log covers the Windows build.

## Keyboard envelope

[Envelope measurements](FighterChecks/Envelope.md) cover 52 paired-mode cases plus 36 controls with the editor-only EnvelopeProbe.cs. All reached the expected duration. No runtime edits.

## Fighter foundation

LabBuild.Windows succeeded in Logs/FlightFoundation.log. Logs/PitchDiagnosis.log covers the model-free trim and held pitch investigation only. FighterMeasures.cs provides opt-in scenarios. TestFighter.py copies Systems.json for isolated edits. The complete historical suite and performance checks were not run.

## UI and detection timing

LabBuild.Windows succeeded after restoring the original UI timing (Logs/UiRollback.log). The packaged Assembly-CSharp.dll matched the Unity player assembly by SHA-256. No new gameplay run was performed.

The following diagnostics cover the staggered detection change before the UI rollback. Logs/CadenceLobby.log passed the 2 vs 4 lobby and the corrected timing fixture. The fixture isolates radar, optical and proximity checks at ticks 50, 100 and 150, verifies live movement while out of range, loss and reacquisition every 200 ticks, then immediate destruction. Logs/CadenceDuel.log passed the seeded 3 vs 3 Fjord chart selection, fire and evasion diagnostic after allowing for the first staggered acquisition. Both runs reported a D3D12 info queue query failure. Actual UI redraw cadence and frame cost were not measured.

## Audit corrections for 851be03

LabBuild.Windows validates required inputs without creating assets. Removed obsolete folder metadata and the archived report dependency on an ignored player. The duel check uses a fixed formation seed, explicit contact checks and real-time deadlines. See [shooting statistics](ShootingBench.md) and [sphere windows](SphereBench.md).

Logs/AuditFinal.log records a successful Windows build. The delivered Assembly-CSharp.dll matched the Unity player assembly by SHA-256. Logs/AuditFjordDuel.log records a passing -afDuelProbe on Fjord with six ships, target 3, 2060.193 m order, firing and evasion. D3D12 reported a failed info queue query. This diagnostic calls the chart handler directly. It does not establish physical input, visual quality, sustained performance or collision avoidance.

The audit ridge at (-34800, -28960) reaches 1714.73 m at +440 m east. An independent calculation on the source samples gives a conservative floor of 1816.72 m over 1100 m. All 65536 overlapping block maxima matched the reference calculation.

## Radar revisit regression

LabBuild.Windows succeeded in Logs/RadarFix173115.log. Logs/RadarFixCheck.log reports a passing 2 vs 4 lobby run and timing=True. A single observer acquired two targets on ticks 0 and 150 with a 150-tick search and 100-tick tracking period. Returns disappeared on ticks 200 and 250 respectively. No frame-time benchmark was run.

## Singleplayer lobby delivery

LabBuild.Windows succeeded in Logs/Lobby170316.log. The short -afLobbyProbe navigation check passed in Logs/LobbyCheck.log. It submitted Singleplayer, PvE Skirmish, Defaults, Sunrise Ocean, one friendly AI and four enemies, then set the enemy profile to 9,500 HP and 95 km radar and launched. The player retained 9,000 HP. Detection and enemy selection were active. The probe bypasses lobby preference writes. No full match, visual comparison or stress test was performed. FighterProbe navigation now includes Singleplayer.

## Earlier Fjord Skirmish delivery

LabBuild.Windows succeeded in Logs/Skirmish165633.log. The short -afDuelProbe player run in Logs/SkirmishCheck.log passed with six 9,000 HP hulls, projected chart selection, right-button wheel preview and release, independent attack assignment, gun release and an evasive yaw command. The probe calls the chart handler directly. Physical input, visual match, arrival, full battle and performance were not measured.

## Earlier Fjord Duel delivery

LabBuild.Windows succeeded in Logs/Duel163421.log. A short standalone -afDuel launch (Logs/DuelStartup.log) initialized D3D12 and PhysX without managed exceptions during the observation window. D3D12 reported a failed info queue query before device initialization completed. This startup check did not establish hits, AI performance, frame allocations, controls or match completion. No full suite or benchmark was run.

## Optional diagnostics and previous results

S-70 updates the isolated speed targets, mirrored failure timing, collision fixtures and menu labels. The specific [balance diagnostic](Fighter/Transfers.md) ran separately from the optional suites. LabBuild.Windows packages both new mesh resources and ReconFlight.bytes.
Seablade 6.1 built with LabBuild.Windows using the normal bake preprocessor. Logs/FighterSeablade1.log records success. No runtime tests or captures were run. The later [pitch diagnosis](Fighter/Guide.md) used the live steering code and a bare Rigidbody in batch mode. The optional FighterProbe now cycles to Full manual for its deliberate stall, leaving the saved preference intact. [Prior results and file hashes](FighterChecks/Report.md) describe the earlier build only.

AzureBuild passed VerifyAndBuild after a clean Unity import. AzurePerformanceProbe, AzureProbe, AzureOceanProbe and AzureFjordProbe all passed at 1280 × 720 on Windows. The player data folder and app.info match the Azure Front product name. All three scene GUIDs were preserved.

WoodsBuild4 passed VerifyAndBuild in Builds/Windows. WoodsTest4 and WoodsRepeat4 used -afFjordProbe and WoodsOcean4 used -afOceanProbe separately at 1920 x 1080 on RTX 3070. All passed. With a 100 FPS cap, entry measured 94.9 and 99.9 FPS, fjord 100.0 and 99.9, airfield 99.9 and 99.8. See [06](Areas/06.md) for the Medium image checks.

For three seconds after 0.75 s warmup, render each terrain view offscreen with VSync and the frame cap disabled. Low flight starts at (-440, 105, 1540) moving at (130, 0, 90) m/s. Forest edge starts at (-32077, 330, -15480) moving at (110, 0, 45) m/s. Cliff is static. Whole-frame results in FPS follow.

| View | WoodsTestBase | WoodsTest4 | WoodsRepeat4 |
|---|---:|---:|---:|
| Cliff | 755.1 | 640.1 | 687.9 |
| Low flight | 743.5 | 666.2 | 745.8 |
| Forest edge | 702.6 | 650.4 | 750.3 |

Before near-first ordering and conservative screen culling, the same forest edge run measured 537.4 and 505.9 FPS in WoodsTest3 and WoodsRepeat3. Short runs include both CPU and GPU variation. No isolated GPU timing or sustained combat run was performed.

Use -afPerformanceProbe alone for the menu or with -afFjord, -afOcean or -afLab for flight. It checks Off, compact FPS, Detailed and Off again via UI events and virtual F5 input. It temporarily caps the test at 100 FPS, explicitly renders during the detailed sample, logs the readings, and captures the UI layer in Application.temporaryCachePath/LabProbe/monitor-menu.png or monitor-flight.png. It does not write the performance preference. Check the logged Windows counters separately because a machine without GPU counters can still pass the UI check.

MonitorBuild3 passed VerifyAndBuild in Builds/Windows. MonitorMenu3 and MonitorFlight3 passed at 1280 x 720 with live counters and UI captures. MonitorFjord3 and MonitorOcean3 passed at the same size with the overlay off. Virtual keyboard tests in hidden players must enable the device and ignore focus in the probe. See [07](Areas/07.md).

SkyBuild4 passed VerifyAndBuild in Builds/Windows. SkyOcean4 and SkyFjord4 passed at 1920 x 1080 on RTX 3070, 99.9 FPS in the six measured views with the 100 FPS cap. The extra 10 km captures in OceanProbe exercise three cloud settings without timing them or changing preferences. The probe checks the simulation and produces camera images for manual comparison. It cannot certify image quality or GPU headroom.

Check the exit code, PASS markers and build result. Run player scenarios separately. -afProbe tests the range. See [09](Areas/09.md) for the network pair. -afFjordProbe and -afOceanProbe require graphics. -batchmode -nographics -afBench runs the [shooting benchmark](ShootingBench.md). Set the output path with -logFile. Logs are local and excluded from Git.

For cloud regressions, compare the camera PNGs under Application.temporaryCachePath/LabProbe. Fjord captures ridge-0/1/2 at Low, Medium and High, ridge-shift at Medium three metres east, and highlands at 10 km. Ocean captures sky-menu, sky-layer, sky-10km-0/1/2 and sky-10km-shift three metres higher at Medium. The extra two-second Medium run renders the same tilted 10 km view every frame. Both probes restore the selected cloud quality. Inspect the ridge for grain and horizontal seams. Compare the displaced view for sudden opacity changes. Captures are separate from the timed passes.

CloudBuild4 passed the editor checks and Windows build. CloudFjord4 and CloudOcean4 passed on RTX 3070 at 1920 x 1080. The regular map passes measured 99.8 to 99.9 FPS. The 10 km Medium ocean run measured 99.8 FPS with the same 100 FPS cap. These are short whole-frame measurements, with no isolated GPU timing or uncapped comparison. See [06](Areas/06.md) for the image checks.

0.2.5 results: Build54 succeeded. Fjord54, Ocean54 and Bench54 passed. At 20 guns and 3,000 m, Bench54 measured Grid at 0.6186 ms median per step with 83 rays. This synthetic test covers shooting. Maps reached about 100 FPS on RTX 3070 at 1440 × 900 with a 100 FPS cap. These numbers do not isolate HUD, full-match, AI or network costs.

English pass on 0.2.5: EnglishBuild.log reported success and EnglishProbe, EnglishFjordProbe and EnglishOceanProbe passed. These checks do not verify text layout in IMGUI.

Before delivery verify version, scenes, new .meta files, data and documentation. Exclude My project/. Include AGENTS.md, README.md, Assets, Docs, Packages, ProjectSettings and Tools in source packages. See [review instructions](START.md).

Use [the cell-size benchmark](GridBench.md) for controlled comparisons with moving targets. The original -afBench remains the separate sparse plate test.

The [sphere benchmark](SphereBench.md) uses -afBench -afSpheres. CombatChecks verifies the baked profiles against both CSV tables and compares 45 free-flight paths with the original integrator. The 0.2.5 Windows build passed FlightChecks, CombatChecks, SegmentChecks and the original -afBench after the table change.

Use -afBench -afHybrid for [moving-target parity and cost](HybridBench.md). SegmentChecks covers interceptable flight, dense candidates, a long sweep, motor cutoff and single-hit damage. CombatChecks validates dropped shot snapshots and resynchronization. HybridBuild9 passed the Windows build and checks. HybridRun9 and HybridRun10 passed all 27 scenarios each. HybridSparse9, HybridPilot9, the two-process probe and the rendered range check HybridRender9 passed.
