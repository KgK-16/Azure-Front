# Projectile collision and lifetime

**Implemented** · [Weapons](../Areas/02.md) · [Current benchmark](../HybridBench.md) · [Network replay](../Areas/09.md)

## Current decision and alternatives

Azure Front 0.2.5 uses ContactSearch.Hybrid in [FireRange](../../Assets/AzureFront/Combat/FireRange.cs). At 50 Hz, integrate each point, select bodies in 64 m cells, filter by sphere, and test the actual one-tick segment against the surviving shapes. The nearest eligible surface supplies the impact and normal. The host resolves damage. Clients replay gun tracers from launch events and authoritative visible IDs.

| Alternative | Reason for the decision |
|---|---|
| [Direct scene ray per tick](../HybridBench.md) | Keep as the correctness control. Mean scenario medians were 1.007 ms for Direct and 0.483 ms for Hybrid. |
| [Nearby overlap query before each ray](../ShootingBench.md) | The extra query per shot was expensive even on sparse misses. |
| [Occupancy-only grid](../HybridBench.md) | Keep as a baseline. It was slightly faster on sparse misses but took 0.521 ms on moving trials. The [cell sweep](../GridBench.md) tested 16–256 m on this earlier grid only. |
| [Scan every sphere](../SphereBench.md) | One-tick contacts matched Direct. Candidate search grew with shots times bodies. Use the grid to select candidates first. |
| [Cache a straight ray for five ticks or through the sphere](../SphereBench.md) | Both moving-frame variants missed 741 reference hits and added 1,410. Freezing the target pose missed 326 and added 457. Fewer rays did not preserve first contacts or ricochets. |
| Fixed path by age alone | Would lose arbitrary launch attitude and carrier velocity. Bake response coefficients and retain a live velocity vector. |
| Per-bullet solid or multiple rays | Design tradeoff only. Gun rounds intentionally have zero width. Missiles and bombs retain interceptable volumes. |

Use comparisons within each report. Earlier tests included CIWS gravity. The current benchmark checks discrete target poses, excludes terrain and networking, and uses moving proxies in place of guided flight. It cannot establish full-match performance.

## Baked point flight

The launch vector combines the rotated muzzle direction times profile speed with linear carrier velocity and angular velocity crossed with the muzzle offset. This must be sampled at firing time. No mass multiplier is applied to inherited velocity. Only the flight point and velocity evolve during free flight. Use the actual swept direction for the armor angle and keep the hit normal from the closest collider.

[BakeFlight.py](../../Tools/BakeFlight.py) prepares [FlightSteps.bytes](../../Assets/AzureFront/Lab/Resources/FlightSteps.bytes) for the 50 Hz step. Run `python -B -X utf8 Tools/BakeFlight.py` from the root after changing drag or world gravity. The loader checks profile coefficients and fixed vertical gravity. The six-float header stores step, gravity impulse and four fitted drag constants. Main AP and HE use one curve. APDS, cruise and glide each use their own. Free-fall shares glide drag. Each curve contains 256 linear intervals per power of two in squared speed, between speeds of 1/256 and 8192 m/s. At the bottom the first interval extends to zero, at the top the lookup clamps.

At the midpoint speed select one interval for drag and external impulse response. Fixed coefficients let the acceleration vary with speed and direction. Gravity gives equal acceleration independent of mass. CIWS omits gravity while retaining vertical launch velocity and drag. Restore gravity for historical CSV checks. The old integrator is kept for comparison only.

## Moving ordnance

[OrdnanceFlight.cs](../../Assets/AzureFront/Combat/OrdnanceFlight.cs) uses the same lookup and integration as gun rounds. The launcher supplies owner, carrier state, an active independent collider, profile, warhead, HP, optional destination and armor. Its transform establishes the release position and axis. Use a stationary parent and no Rigidbody. Keep the collider alive until the range disables it on completion, or unbind it before pooling. External movement remains available through BindOrdnance.

The prototype profiles use acceleration in m/s². Glide applies up to 8 of transverse lift. FreeFall has no lift. Cruise starts with 40 m/s of ejection, adds 25 of thrust for 2,000 ticks, and allows up to 32 of transverse guidance toward the supplied destination. The lift and steering terms fade below 60 m/s. These are provisional game values. LoseGuidance permanently removes steering. Other forces continue. There is no autonomous acquisition.

Update volumes and sync transforms before building the grid. Resolve gun fire first so an intercepted round cannot deliver its warhead later in the tick. Surviving ordnance sweeps its center segment, ignoring its own volume. Its collider supplies the target volume for other shots. Sweeps use the current target pose. There is no continuous relative-motion solver. Pilot launch input, silo inventory and network replication of these volumes are outside this prototype.

## Why sweep a segment?

At 50 Hz a 1,000 m/s round covers roughly 20 m on its first tick. Testing the endpoint alone can miss a thin surface. A ray along the traveled segment covers the whole step without a rigidbody, mesh or finite-radius sweep per bullet. Gun rounds cannot be intercepted. Missiles and bombs register a volume with HP so the same segment test can hit them.

Use the closest eligible hit before terrain or water. A filled hit buffer may omit the closest collider, so grow and retry. Moving targets use their pose at query time. A fast target can cross between ticks. This is an accepted accuracy limit for CIWS. Revisit only if measured interception behavior warrants the extra work.

## Why a padded grid?

The [sphere benchmark](../SphereBench.md) showed fewer detailed rays with one envelope per actor, but scanning every sphere cost more overall. Cached long rays also changed first hits on moving targets. Keep the 64 m grid and one-tick incidence direction for gameplay.

See the [moving-target comparison](../GridBench.md) for cell sizes 16–256 m at fixed padding and hash capacity.

[ContactGrid.cs](../../Assets/AzureFront/Combat/ContactGrid.cs) groups the ship's hull and engines. Other volumes share a body if bound on the same transform. Rebuild the union of live collider bounds on each active physics tick. Index the occupied 64 m cells after adding 32 m padding. A new range starts at 1,024 hash slots and grows to 32,768 above 32 bodies. At up to 32 bodies an additional world-bounds reject avoids lookups in distant empty space. For paths shorter than the padding, the start cell covers every possible hit. Sample longer paths in pieces shorter than the padding. A query stamp removes repeats from multiple cells or hash aliases.

Filter candidate bodies by the squared distance between the swept segment and the center of the enclosing sphere. Include 2 cm of numerical margin. Dense lists use a four-wide Burst kernel with a scalar tail. Cast the full tick segment only against the remaining colliders. Check owner, HP and nearest distance before applying damage. Clip against terrain and sea independently. A sphere crossing alone never deals damage. See [measurements](../HybridBench.md).

The earlier TargetGrid stores occupancy only. Its long-path fallback and scene rays remain available as ContactSearch.Grid. Direct and Nearby are controls. The normal mode is Hybrid.

## Why expire by age?

SegmentChecks accumulates distance once per calibration trajectory, fired horizontally from a stationary carrier in free space. The first ticks reaching 3 km and 40 km are 254 and 4304. In play compare age only. Inherited velocity and elevation can change the range. Recalibrate after changing timestep, drag, gravity or muzzle speed. Verify the [reference data](../Ballistics-reference.csv) separately from the [current profiles](../Ballistics.csv).

## Damage boundary

At 70 degrees from the normal or more, remove the shell and emit a harmless reflected trace for 0.4 s. No second hit or explosion. Expiry is also silent. For HE impacts keep the direct collider out of the radius pass to avoid a double hit. The prototype assumes one collider per HP pool. Hull shielding of nearby modules remains a [design requirement](../Design.md).

Run Editor/SegmentChecks.cs and CombatChecks.cs through FlightChecks.Run. Cover all four search modes, moving launch platforms, blast radius equality, ricochet and harmless expiry.
