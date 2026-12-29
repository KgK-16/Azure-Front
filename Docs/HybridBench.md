# Hybrid contact benchmark

Azure Front 0.2.5 · Windows x64 · Unity 6000.3.28f1 · i7-11700F · [results by case](HybridResults.csv)

**Decision.** Use ContactSearch.Hybrid in gameplay. Across 27 moving-target scenarios in two processes, Hybrid averaged 482.785 µs per step versus 521.079 µs for occupancy Grid. Each process recorded 15,308 impacts in the measured window for each method. Damage, shell and trace counts matched the unfiltered scene queries on every tick. The sparse miss-only test still favors occupancy Grid slightly.

## Measurements

Time in microseconds per 20 ms simulation step. Each entry averages six medians over three layouts and two launches. Savings compare Hybrid to Grid.

| Fire load | Width (m) | Direct | Grid | Hybrid | Saved |
|---|---:|---:|---:|---:|---:|
| air4 | 8000 | 364.0 | 252.7 | 238.9 | 5.5% |
| air4 | 3000 | 362.2 | 251.6 | 235.6 | 6.4% |
| air4 | 900 | 349.3 | 242.8 | 233.7 | 3.7% |
| air16 | 8000 | 1383.9 | 673.9 | 638.0 | 5.3% |
| air16 | 3000 | 1403.6 | 693.5 | 647.4 | 6.6% |
| air16 | 900 | 1364.7 | 665.6 | 653.8 | 1.8% |
| mixed16 | 8000 | 1542.9 | 682.8 | 623.8 | 8.6% |
| mixed16 | 3000 | 1339.2 | 686.7 | 582.7 | 15.1% |
| mixed16 | 900 | 949.7 | 540.1 | 491.1 | 9.1% |

Mean of the 54 per-case medians and p95 values, with counts per measured step.

| Mode | Median (µs) | p95 (µs) | Shots in flight | Scene casts | Sphere tests | Segments sent to surfaces | Collider tests |
|---|---:|---:|---:|---:|---:|---:|---:|
| Direct | 1006.613 | 1199.854 | 2581.80 | 2581.80 | — | — | — |
| Grid | 521.079 | 637.902 | 2581.80 | 371.02 | — | — | — |
| Hybrid | 482.785 | 604.791 | 2581.80 | — | 443.67 | 45.99 | 177.97 |

Hybrid reduced mean median time by 7.35% relative to Grid. The two processes measured Grid at 512.49 and 529.67 µs, Hybrid at 473.23 and 492.34 µs. Non-timing counters repeated identically.

In a separate sparse -afBench run with 20 streams missing isolated plates, Grid took 0.4608 and 0.4638 ms median at 210 and 3,000 m, respectively. Hybrid took 0.4801 and 0.4742 ms. These trials use ten small independent ranges. The extra bookkeeping can outweigh the cost of rare scene queries. An intermediate version tracked touched slots and global bounds even in large fights. It cost about 2% more than Grid on the moving trials. The final implementation uses a small initial table, bounds rejection for up to 32 bodies, and a fast single-candidate path. The threshold is provisional.

## Method and limits

- Run the player twice with `-batchmode -nographics -afBench -afHybrid -logFile Hybrid.log`. Require exit 0 and `[AF HYBRID] PASS`. Save HybridBench.csv from the logged temporary path between runs. Summarize with `python -B -X utf8 Tools/HybridReport.py run1.csv run2.csv --out results.csv`. See [GridBench.cs](../Assets/AzureFront/Diagnostics/GridBench.cs).
- Direct casts against the physics scene every step. Grid uses the earlier occupancy-only TargetGrid. Hybrid indexes bodies, filters their bounding spheres and raycasts individual colliders. Both grids have 64 m cells and 32 m padding. Each mode gets the same shots, profile data and poses. Rotate mode order each tick.
- Use the [grid workload](GridBench.md) with 232 moving proxies and 296 boxes, including 32 missile proxies. Four or sixteen CIWS streams, or eight CIWS and eight ground streams, plus staggered main guns. APDS retains drag and ignores gravity in all three modes. In this test remove the legacy 10 m vertical aim offset for air targets and aim at ground targets with ±3 m vertical noise. Earlier reports used gravity on CIWS and different workloads.
- Time FireRange.Step on the main thread including grid rebuilds, ballistics, collision, damage and trace generation. Exclude target movement, spawning, synchronization, rendering, networking, sensors and AI. No terrain, HE splash or actual guided flight is timed. Costs are specific to this workload.
- Compare remaining HP by part, live rounds and visual trace counts, kinds, sizes and endpoints after every tick, including warmup. Hybrid allows 5 mm of endpoint difference between individual collider and scene raycasts. Direct and Grid require exact endpoints. This measures agreement with discrete current-pose sampling. A fast object can cross between poses.
- Warm up 270 ticks and measure 240. The CSV holds one row per mode, scenario and process. Medians average the two middle observations. P95 uses nearest rank. Hits count newly emitted surface impacts during the measured window. Average segments, rays, sphere tests and individual collider tests are per tick. A Hybrid ray count denotes a segment reaching the detailed stage. Scene ray calls and individual shape calls do different work.
