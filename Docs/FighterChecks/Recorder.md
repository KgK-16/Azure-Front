# SP2 Flight Recorder 2

SP2 records local aircraft motion. Keep direct-control measurements separate from assisted AF flight.

## Routine use

- In ordinary play the mod samples the local aircraft at about 20 Hz and wing summaries at 2 Hz, with no control overrides. Each session writes local CSVs below %USERPROFILE%/AppData/LocalLow/Jundroo/SimplePlanes 2/FlightRecorder. Nothing is sent over the network by the recorder. Files accumulate until removed. Use python -B Tools/SP2/Summary.py --passive on a closed flight. This reports observed peaks with gear commanded up above 30 m/s. It does not estimate limits from an unexcited axis.
- Use Tools/SP2/Map.ps1 from PowerShell with SP2 closed. It reads the current named editor snapshot, starts one local flight, checks that the name matches, runs the test, exits SP2 and summarizes the data. The launcher checks snapshot SHA-256 before and after. It does not swap saves. Do not use the test arguments during ordinary play. A different aircraft may require different speeds or limits.
- For a rebuild run Tools/SP2/Build.ps1 then Tools/SP2/Install.ps1 with the game closed. The installer backs up AppSettings.xml and any previous recorder in Logs/SP2Kit. Normal launch uses Mods/Recorder.sp2-mod. To disable it, turn off SP2 Flight Recorder in the game's mod settings. Run.ps1 -Aircraft Recon requires the installed mod and stages and restores the editor snapshot.
- For a matching AF run use Unity batch mode with -executeMethod AzureFront.Lab.PairedProbe.Profile -quit, then python -B Tools/SP2/Summary.py --af. The comparison accepts the Recon ledger hash only. Supply a specific folder as the positional argument to review a prior recording. Re-run the editor probe after changing AF. Pulse files are overwritten and not automatically tied to an AF revision.

## Short measurement protocol

A single spawn covers 110, 150 and 240 m/s, 3,000 m, 60% power and retracted gear. Each speed gets a neutral baseline, pitch, roll reversal and yaw. The free windows last 3.5 s each. The command starts near 0.5 s, roll reverses near 1.6 s, release begins near 2.5 s. SP2 uses 100 Hz and AF 50 Hz with keyboard FBW and AoA protection. SP2 repositions one aircraft and retains engine state, actuator history and fuel use. AF creates fresh instances. Do not treat pulse peaks as sustained rates or compare directly with longer holds.

The constrained sweep sets body-relative inflow and zero angular velocity before successive native physics steps. It measures the next step from mass-weighted body velocity and body rotation rate, discarding the first half of each 40-step block. Eight incidence values from -4 to 24 degrees plus a second zero point are repeated at each speed. Body-normal g includes propulsion and removes gravity. Axial acceleration includes thrust. These measurements do not identify separate wing lift, thrust, drag, exact stall or a trimmed equilibrium. Reject noisy points before fitting. The noise flag marks within-block standard deviation above 3 deg/s² or 0.05 g.

The summary contains a scaled connected-body mass estimate and composite inertia in the right/up/forward frame, with the origin at the craft position. The tensor uses parallel-axis shifts and available principal rotations. It is an estimate because SP2 can diffuse inertia across joints. Native solver summaries area-weight the live section values per wing. Raw slope and lift parameters are diagnostic only. No raw coefficient tables are applied to AF.
