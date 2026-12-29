# Projectile flight and sphere benchmark

Historical comparison with gravity on APDS. The archived timings use the upper middle sample. Current medians average both middle values for even sample counts. Correctness covers all launches including warmup. Timing and work counters exclude warmup. The [hybrid benchmark](HybridBench.md) supersedes this choice of contact search.

Azure Front 0.2.5, Unity 6000.3.28f1, Windows x64, i7-11700F, headless player with Burst enabled. [Raw results from both processes](SphereResults.csv).

**Decision.** Keep Grid with precomputed flight profiles and one-tick segments. It took 11.4% less time than OldGrid across this workload and matched every reference contact. The flight loop alone fell from 131.97 to 74.20 microseconds per tick (43.8%). Scanning every actor sphere cost more overall even when cached forecasts cut detailed box tests by 65%. Full saved 2.2% over Sphere and took 55% longer than Grid. The sphere modes remain experiments.

## Time per physics tick

Mean of 54 scenario medians per mode, equally weighted across two processes and 27 cases. The p95 column averages the individual 95th percentiles. Query counts are per measured tick. Scene rays and per-actor rays do different work.

| Mode | Median (µs) | p95 (µs) | Scene rays | Actor rays | Box queries |
|---|---:|---:|---:|---:|---:|
| Direct | 926.1 | 1061.5 | 2443.85 | — | — |
| OldGrid | 532.5 | 632.4 | 360.65 | — | — |
| Grid | 472.0 | 565.9 | 360.65 | — | — |
| Sphere | 749.0 | 865.1 | — | 40.11 | 162.76 |
| Five | 733.8 | 858.8 | — | 16.78 | 57.18 |
| Full | 732.6 | 853.4 | — | 16.64 | 56.46 |
| Frozen | 737.7 | 862.7 | — | 17.16 | 56.94 |

Mean median time in microseconds per tick over three seeds and two processes per row.

| Fire load | Width (m) | OldGrid | Grid | Sphere | Five | Full | Frozen |
|---|---:|---:|---:|---:|---:|---:|---:|
| air4 | 8000 | 246 | 223 | 283 | 276 | 274 | 276 |
| air4 | 3000 | 244 | 221 | 286 | 279 | 279 | 281 |
| air4 | 900 | 236 | 213 | 277 | 269 | 268 | 271 |
| air16 | 8000 | 762 | 668 | 1151 | 1129 | 1129 | 1138 |
| air16 | 3000 | 760 | 670 | 1163 | 1141 | 1138 | 1149 |
| air16 | 900 | 735 | 644 | 1135 | 1101 | 1103 | 1109 |
| mixed16 | 8000 | 573 | 505 | 798 | 787 | 783 | 788 |
| mixed16 | 3000 | 610 | 544 | 823 | 811 | 810 | 815 |
| mixed16 | 900 | 627 | 561 | 827 | 811 | 810 | 813 |

## Contact differences from Direct

Each process fired 165,915 rounds per mode with 17,679 reference hits. All non-timing CSV fields matched across processes. Counts below cover one process.

| Mode | Missed | Extra | Wrong part | Wrong tick | Ricochet changes | Max point difference (m) | Max angle difference (°) |
|---|---:|---:|---:|---:|---:|---:|---:|
| OldGrid | 0 | 0 | 0 | 0 | 0 | 0.00573 | 0.00938 |
| Grid | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Sphere | 0 | 0 | 0 | 0 | 0 | 0.00098 | 0 |
| Five | 741 | 1410 | 3 | 315 | 215 | 9.55102 | 80.98872 |
| Full | 741 | 1410 | 3 | 315 | 215 | 9.55102 | 80.98872 |
| Frozen | 326 | 457 | 18 | 17 | 30 | 5.80001 | 66.94469 |

A separate editor check over 45 full-lifetime paths compared [baked flight](Decisions/Projectiles.md) against the original integrator. Peak position and velocity differences were 3.088 mm and 0.000070 m/s for AP203 and HE203, 1.711 mm and 0.000306 m/s for APDS20. This measures trajectory drift. Contact points can differ by more at shallow incidence.

## Scope and reproducibility

The Windows player uses [SphereBench.cs](../Assets/AzureFront/Diagnostics/SphereBench.cs) with the [GridBench workload](GridBench.md). Each mode receives identical launches, then evolves its own point projectiles until a target, water, lifetime or the 510-tick observation boundary. No damage despawn. The 27 scenarios use three layouts, three sector widths (8,000 / 3,000 / 900 m) and three fire loads (4 CIWS, 16 CIWS, or 8 CIWS and 8 ground streams). Every case also includes staggered AP fire. There are 232 moving proxies with 296 boxes and fixed rotation, constant target velocities and scripted volleys. No acceleration, steering, terrain, wind or HE splash in this comparison.

Time the integration and first-contact kernel including index rebuilding, candidate generation, prediction cache, detailed queries and recording the first part, tick and contact. Exclude target movement, shot generation, damage, effects, networking, rendering and AI. This isolated comparison does not time the entire FireRange.Step path of the older benchmark. Costs are wall time on the main thread. The sphere scan runs a synchronous Burst job, with a flat array, an X-interval reject and a squared point-to-segment test. No cell lookup. Each sphere encloses all boxes on one actor with a 2 cm numerical margin. The scan repeats each tick even for cached forecasts so newly encountered targets remain eligible.

- Direct uses scene rays on every segment with the new table. OldGrid uses the original integrator and end velocity for incidence. Grid uses the new table and the swept segment. Both use the same 64 m TargetGrid, 32 m padding and scene raycasts.
- Sphere uses a single tick segment for each candidate and queries individual boxes with Collider.Raycast. One ray through a ship can require five box tests. A Grid or Direct ray is a single scene query. Internally PhysX may inspect multiple objects.
- Five and Full project the current segment in the translating target frame until either five ticks or sphere exit, respectively, bounded by lifetime. Frozen projects to sphere exit in the current pose. Cache both positive and negative results per projectile and target. A forecast may only land on its scheduled tick while still a candidate. Earlier targets and water can preempt it. These are experimental approximations.
- Compare first contacts by shot ID against Direct, including warmup. Missing and extra contacts refer to this observation window. Wrong part includes a different unit. Wrong tick and ricochet changes are measured for the same part and can overlap. A continuous relative-motion forecast and a current-pose test have different time semantics. Disagreement measures compatibility with current play, not physical ground truth.
- Timings discard the first 270 ticks and sample 240 more per layout. Rotate mode order each tick. CSV median_us is the upper middle sample, p95_us the nearest-rank 95th percentile, flight_us the upper middle integration time, rays and part_tests totals over the 240 measured ticks. Error counts cover the full 510. Compare rows within this report. Two separate launches repeat the same seeds.

Run the rebuilt player with `-batchmode -nographics -afBench -afSpheres -logFile Sphere.log`. Require exit 0 and `[AF SPHERE] PASS`. Copy SphereBench.csv from the logged temporary path before each repeat. The run fails on a Grid vs Direct mismatch. Check the CSV separately for experimental mode differences.
