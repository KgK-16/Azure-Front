# Azure Front 0.2.3 · Projectile flight and collision

Historical measurements. The JSON numbers below predate [protocol 3](Areas/09.md). The optional diagnostic build now encodes a binary full body sample with an empty shot batch, excluding event traffic and transport headers. The [hybrid benchmark](HybridBench.md) covers the current collision system.

With 20 continuous bursts at 3,000 m, the grid took 0.618 ms per 20 ms step. Proximity queries took 1.352 ms and direct rays took 1.684 ms. The game uses the grid. See [collision decisions](Decisions/Projectiles.md).

## Method

Windows x64, Unity 6000.3.28f1, Core i7-11700F. Each gun fires 50 rounds per second horizontally over water with a plate 5 m beside its trajectory. Each pair has a FireRange and registers its own plates. The PhysX scene contains all plates. The historical run rotated three 100-step blocks per mode after 300 warmup steps, excluding 10 steps before each block. It reported the upper middle timing and final-step rays.

The current runner rotates through every mode position. Each block records 100 steps after 10 excluded steps. Rays sum over measured steps. Median averages the middle pair and p95 uses nearest rank. The historical numbers below have not been regenerated.

| Guns | Altitude, m | Rounds after step | Grid, ms | Nearby, ms | Direct, ms |
|---:|---:|---:|---:|---:|---:|
| 1 | 210 | 253 | 0.031 | 0.065 | 0.079 |
| 2 | 210 | 506 | 0.063 | 0.133 | 0.162 |
| 10 | 210 | 2530 | 0.303 | 0.667 | 0.823 |
| 20 | 210 | 5060 | 0.598 | 1.326 | 1.632 |
| 20 | 3000 | 5060 | 0.618 | 1.352 | 1.684 |

Values are median CPU time per step. With 20 guns at 3,000 m the p95 values were 0.700 ms for Grid, 1.624 ms for Nearby and 1.897 ms for Direct. The step processes 5,080 segments. Twenty rounds expire on their 254th tick, leaving 5,060.

Timing covers Fire and Step, including motion, collisions, grid, water and effect list preparation. It excludes AI, ship dynamics, rendering, audio and networking. Sparse contacts over water favor rejection. These figures cannot predict match FPS with 200 vehicles or mass explosions.

## Candidate searches

- **Grid** marks 64 m cells intersecting registered bounds expanded by 32 m. Short segments need only their start cell. Longer segments always cast. Hash collisions add queries. Storage is about 64 KiB per FireRange. The final 20-gun step cast 83 rays.
- **Nearby** runs OverlapSphere around each segment before casting if a candidate exists. The final step used 5,080 proximity queries and 20 rays. The sphere only selects candidates.
- **Direct** casts 5,080 rays without filtering each steady-state step.

All modes choose the nearest eligible segment hit and check water separately. A full buffer triggers a larger retry. Targets are sampled at query time so a crossing between steps can be missed.

## Round state

The measured revision used a 28-byte Shell. Current slots also store a four-byte launch ID. Two vectors hold position and velocity. Tick age uses two bytes, type and owner one each. Gun rounds have no physical radius. Lifetime lives in the shared profile. APDS lasts 254 ticks and 203 mm AP and HE last 4304. Expiry never triggers a blast.

SegmentChecks verifies the first reference step crossing 3 or 40 km. Gameplay does not accumulate distance. Platform motion and elevation can change range. A separate test checks silent expiry with inherited velocity beyond the old map boundary.

Ricochet removes the round immediately. Only the fading reflected tracer moves for another 0.4 s without collision or damage. BindOrdnance registers a missile or bomb collider with HP and armor. Call UnbindOrdnance before removal. Tests use dummy volumes. Actual missile and bomb flight is pending.

## Snapshot cost

Two guns produced a 28,741-byte JSON snapshot with 164 effects and range state. At 25 snapshots per second this is about 719 kB/s per recipient before protocol headers. Mean encoding time over 300 runs was 0.341 ms. Delivery and decoding were excluded.

## Reproduce

From the Windows build directory in PowerShell:

```powershell
Start-Process -FilePath '.\Azure Front.exe' -ArgumentList '-batchmode -nographics -afBench -logFile ShootingBench.log' -WorkingDirectory $PWD.Path -WindowStyle Hidden -Wait
Select-String -Path .\ShootingBench.log -SimpleMatch '[AF BENCH]'
```

The benchmark lives in Assets/AzureFront/Diagnostics/ShootingBench.cs. [Ballistics.csv](Ballistics.csv) holds trajectory values. AzureFront.Editor.FlightChecks.Run includes the trajectory checks.
