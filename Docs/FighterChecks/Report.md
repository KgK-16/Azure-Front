# Twin-Fin Fighter · historical Windows verification

**Archived baseline.** The executable at the delivery path now contains [XFA Seablade 6.1](../Fighter/Guide.md). The captures, controls, measurements and hashes below apply only to the earlier Twin-Fin build.

Unity 6000.3.28f1, project 0.2.5, Windows x64, URP. The player at `Builds/Windows/Azure Front.exe` was tested in the delivery folder. Keep its companion files together. [File hashes](Windows.sha256) cover the 170 files present after verification.

[Controls](../../README.md) · [Editing and assumptions](../Fighter/Guide.md) · [Flight code](../../Assets/AzureFront/Flight/StationFlight.cs) · [Model source](../../Assets/AzureFront/Lab/FighterModel.cs) · [Player adapter](../../Assets/AzureFront/Lab/FighterLab.cs)

## Flight and import evidence

[Editor results](Editor.txt) · [Rejected inputs](Import.txt) · [Simulation checks](../../Assets/AzureFront/Editor/FighterChecks.cs)

| Check | Observed |
|---|---|
| Independent 10 m² section at 100 m/s, 1.225 kg/m³ | 12.5° interpolated CL 1 and CD 0.0925. Lift 61,250 N, drag 5,665.625 N |
| Changed CSV in isolated bake | Doubling forward hull CD changed the baked bytes and solver Z force from −7,976.475 to −15,952.95 N. The source aircraft stayed unchanged |
| Validation | Ten malformed copies rejected with table, line and field. Fresh bake matched the installed resource |
| Flow | Zero, spanwise, reverse, stationary rotation and 6 m/s crosswind passed. Static thrust remained available. Lift was orthogonal to flow and drag power nonpositive |
| Neutral level | 185,938.5 N upward. Roll and yaw moments 0.000 N m. Residual pitch 0.172 N m |
| First tick at full pitch up, roll right or yaw right separately | −63,811.46 about X, −94,962.56 about Z, +21,586.61 about Y, all N m |
| Roll rate +0.1 rad/s | Left 4.102834°, right 3.846913°. Resisting roll −21,603.38 N m |
| Left / right wing removed | +299,575.8 / −299,575.8 N m roll |
| Left / right engine removed | −10,558.81 / +10,558.81 N m yaw |
| Rightward flow component 6 m/s | Restoring yaw +74,728.63 N m with both fins and +37,726.09 with only the right fin |
| Allocation check | 0 managed bytes on the calling thread during 1,000 warmed StationFlight.Step calls in the editor. Excludes UI, rendering and physics integration |
| Still-air hands-off trim | 1,000 steps of 0.02 s, 150 m/s, 3,000 m, heading 000°. Peak speed deviation 0.000000%, altitude 0.000000 m, bank 0.000000° at logged precision. This is a single equilibrium test |
| Stall sweep | Wing CL/CD at 14°, 15°, 16°, 22° were 1.26/0.128, 1.28/0.15, 1.25/0.18, 0.80/0.34. Negative angles, interpolated peak shoulders and ±180° wrap passed |
| Pitch recovery | Editor pull 50 ticks, push 20, center 330. Peak 38.02°, final 3.91° at 2,961.6 m and 136.36 m/s. Vertical speed was −14.46 m/s. Attached flow returned while the aircraft was descending |

The first trim trial drifted 11.57 m vertically. Fin profile drag acted above the mass center. Adjusting wing incidence and tail trim reduced the initial pitch imbalance from about −1,355 N m to +0.172 N m. No attitude or velocity correction runs during flight.

## Windows evidence

[Player results](Player.txt) · [Spear regression](Spear.txt) · [Probe source](../../Assets/AzureFront/Diagnostics/FighterProbe.cs)

The actual player ran at 1280 × 720 with UI Toolkit submit events and virtual keyboard input. [Sandbox](Sandbox.png) opened on Spear. Changing vehicle launched the [range](FlightLab.png) airborne. The run opened and closed F4, raised throttle, rolled and yawed right, restarted and flew through stall with S then W. Left wing incidence fell from 37.96° to 4.15° at 2,989.1 m after centering. R restored trim. F3 reached [Sunrise Ocean](Sunrise%20Ocean.png) and [Fjord](Fjord.png) with the same aircraft. Escape restored the menu and the default [Spear](Spear.png). The separate Spear player probe passed camera, failure, restart, aim and gun checks. Editor FlightChecks, CombatChecks and SegmentChecks passed including the 200 km/h crossing on tick 2,000.

The hidden player's camera and UI render targets were captured separately and composited by the probe. No physical input devices, other resolutions, new multiplayer behavior or long-duration stability were tested. The diagnostic camera and station overlay require the explicit probe launch. Normal play uses the chase camera.

## Reference comparison

[Supplied image](../References/FighterReference.jpg) · [High oblique](Oblique.png) · [Aft quarter](Aft.png) · [Top](Top.png) · [Side](Side.png) · [Rear](Rear.png)

The high view uses 47° elevation and −128° yaw in range daylight. The nose runs lower right with one canopy, broad swept wings and separate shorter tailplanes. The aft view shows the two exhausts and outward fin cant. The new skin reads lighter in daylight. The tip stores are simplified, and the cockpit interior, smaller underwing stores and editor graphics are omitted. The reference provides no orthographic dimensions. The top projection shows the load centers inside the swept panels. The side view shows the tail and fin lever arms. From behind, each engine marker is centered in its own exhaust and each fin marker lies on its canted panel. Cyan marks stations, white marks the mass center, colored axes show visible local components and yellow arrows project normalized force directions. Coincident or edge-on vectors can overlap or disappear.

## Repeat

Run the [table checks](../Fighter/Guide.md), then [VerifyAndBuild](../Areas/10.md). From the repository root run each player separately. Wait for exit code zero and the PASS markers. Captures go to Logs/FighterShots. Use fresh log names to preserve prior results.

~~~powershell
$exe = Join-Path $PWD 'Builds/Windows/Azure Front.exe'
foreach ($probe in 'afFighterProbe','afProbe') {
    $log = Join-Path $PWD ('Logs/' + $probe + '-' + (Get-Date -Format yyyyMMdd-HHmmss) + '.log')
    $flags = '-' + $probe + ' -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "' + $log + '"'
    $run = Start-Process -FilePath $exe -ArgumentList $flags -WorkingDirectory $PWD -WindowStyle Hidden -Wait -PassThru
    $run.ExitCode
    Select-String -Path $log -Pattern 'FAIL|Exception|PASS'
}
~~~
