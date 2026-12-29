# Target grid cell size · Azure Front 0.2.5

Historical occupancy-only comparison with gravity on APDS. See the [hybrid results](HybridBench.md) for the current search.

**Keep the 64 m default.** On an i7-11700F, Unity 6000.3.28f1 Windows x64 headless, 64 m and 128 m were close overall. The 128 m grid saved up to 0.0052 ms per step in sparse conditions. At 900 m mixed traffic it cost 4.46% more than 64 m and lost all six paired blocks. The tail latency comparison was mixed. No full-match frame rate is implied.

## Measured CPU time

Each entry is median / p95 in milliseconds per 20 ms simulation tick. The [full summary](GridSummary.csv) includes mean segment and ray counts, impacts and occupancy. Both final runs passed all per-tick comparisons. The standard [sparse benchmark](ShootingBench.md) and editor regression checks also passed.

| Scenario | Width, m | 16 m | 32 m | 64 m | 128 m | 256 m | Direct |
|---|---:|---:|---:|---:|---:|---:|---:|
| air4 | 8000 | 0.5414 / 0.6970 | 0.3275 / 0.4364 | 0.2695 / 0.3481 | 0.2643 / 0.3578 | 0.2811 / 0.3777 | 0.3589 / 0.4763 |
| air4 | 3000 | 0.5386 / 0.7149 | 0.3311 / 0.4460 | 0.2707 / 0.3719 | 0.2700 / 0.3616 | 0.3003 / 0.4055 | 0.3589 / 0.4758 |
| air4 | 900 | 0.5003 / 0.6900 | 0.3056 / 0.4164 | 0.2600 / 0.3460 | 0.2603 / 0.3545 | 0.2844 / 0.3966 | 0.3481 / 0.4705 |
| air16 | 8000 | 1.5448 / 1.9835 | 0.9746 / 1.2415 | 0.7904 / 1.0121 | 0.7856 / 0.9910 | 0.8537 / 1.0912 | 1.4441 / 1.7695 |
| air16 | 3000 | 1.5072 / 1.8913 | 0.9625 / 1.2347 | 0.7944 / 1.0243 | 0.7998 / 1.0011 | 0.9143 / 1.1191 | 1.4323 / 1.7403 |
| air16 | 900 | 1.3590 / 1.5779 | 0.8814 / 1.0455 | 0.7630 / 0.9111 | 0.7811 / 0.9372 | 0.9020 / 1.0636 | 1.3916 / 1.6050 |
| mixed16 | 8000 | 1.2341 / 1.6039 | 0.7605 / 1.0049 | 0.6089 / 0.8043 | 0.6066 / 0.7939 | 0.6634 / 0.8595 | 1.1225 / 1.4335 |
| mixed16 | 3000 | 1.2151 / 1.5313 | 0.7578 / 0.9865 | 0.6482 / 0.8296 | 0.6643 / 0.8424 | 0.8084 / 1.0367 | 1.1239 / 1.3827 |
| mixed16 | 900 | 1.1727 / 1.5440 | 0.7654 / 1.0308 | 0.6826 / 0.9132 | 0.7130 / 0.9118 | 0.7891 / 1.0308 | 1.1320 / 1.4594 |

The unweighted means of the nine scenario medians were 1.0681, 0.6741, 0.5653, 0.5717 and 0.6441 ms respectively, versus 0.9680 ms for Direct. These averages describe this test matrix only. The 64 m setting won five of nine medians. At high density more rounds can hit and leave the list early, so compare sizes within a row.

At a fixed 32 m margin, smaller cells require more writes per padded box. The fixed-capacity table averaged 69.54% occupied slots at 16 m, 21.21% at 32 m, 6.20% at 64 m, 2.76% at 128 m and 1.45% at 256 m at the final tick. Occupancy counts hash slots rather than physical space. At 16 m many unrelated cells share the same slots. At 256 m a single marked cell covers considerable empty space. The mean number of rays across the matrix was 1,677, 636, 361, 392 and 625 respectively, versus 2,444 without filtering. See [the padding rule](Decisions/Projectiles.md).

## Reproduce

Build the Windows player using [the verification instructions](Areas/10.md). Run from the repository root in PowerShell. Use different log names for independent player processes and run them sequentially. The player writes a fresh GridBench.csv in Application.temporaryCachePath and prints the path on startup.

```powershell
$exe = Join-Path $PWD 'Builds/Windows/Azure Front.exe'
$csv = Join-Path $env:TEMP 'Azure Front/Azure Front/GridBench.csv'
foreach ($i in 1,2) {
    $log = Join-Path $PWD "Logs/GridSweep$i.log"
    $flags = '-batchmode -nographics -afBench -afGrid -logFile "' + $log + '"'
    $p = Start-Process -FilePath $exe -ArgumentList $flags -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode -ne 0 -or !(Select-String -Path $log -SimpleMatch '[AF GRID] PASS' -Quiet)) { throw "Run $i failed" }
    Copy-Item -LiteralPath $csv -Destination "Logs/GridSweep$i.csv"
}
python -B -X utf8 Tools/GridReport.py Logs/GridSweep1.csv Logs/GridSweep2.csv
```

## Workload

[GridBench.cs](../Assets/AzureFront/Diagnostics/GridBench.cs) replays 200 moving vehicle proxies and 32 missile proxies in four sectors centered near X/Z ±14.5 km on a flat sea-level plane. Each sector starts with 40 ground vehicles, six aircraft, four Spear hulls with four turbine boxes each, and eight missiles. All 296 boxes are registered together in each search mode. High HP keeps population constant. Every part uses the same unarmored target handler to isolate collision cost. These are geometry and traffic assumptions for a future match, not production AI or recorded telemetry.

- Width is the side of the nominal starting square per sector for ground vehicles, ship formations, two aircraft and missiles. Four more aircraft per sector cross the firing lanes at a fixed initial forward offset of 1,100 m. Actors keep moving and can leave their starting square. Boxes can overlap. Density labels refer to initial placement, not a uniform 3D distribution.
- **air4** fires one CIWS per sector. **air16** fires from all ships. **mixed16** uses eight ship streams and eight low ground streams aimed toward other ground vehicles. Each stream fires 20 mm APDS every tick. All modes include staggered 203 mm AP shots from 16 hulls at 325-tick intervals. Shots are injected from scripted positions and directions to bypass the two-pilot limit.
- Each layout uses the same deterministic motion, ammunition and aim sequence across all cell sizes and direct raycasts. Grid padding stays at 32 m, the hash table at 32,768 slots, and physics at 50 Hz. The direct baseline uses the same hit processing without the grid. Cell 0 in the CSV denotes Direct.
- Time only FireRange.Step on the main thread, including grid reconstruction, projectile motion, water, raycasts, damage and trace preparation. Exclude input generation, transform synchronization, verification, logging, graphics, network, AI and vehicle dynamics. No terrain collider, HE blasts or simulated missile guidance. Do not extrapolate these timings to full-match FPS.
- Run 270 warmup and 240 measured ticks per layout, rotating the order of six modes each tick. Three layout seeds and two player launches give 1,440 timings per table entry. The repeated launches use the same layouts. Report pooled median, nearest-rank p95, mean raycasts and mean hash occupancy at the final tick of each layout. Occupancy is sampled outside the timer. Results cover this CPU and workload only.
- After every tick, including warmup, compare remaining projectile count, every target HP value and all trace types, endpoints and sizes against Direct. A mismatch fails the run. The report also checks measured segment and impact counts. Impacts count newly emitted target impact effects, including ricochets. No tracking of sub-tick relative motion is added.
