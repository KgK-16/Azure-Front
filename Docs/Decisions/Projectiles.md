# Projectile collision and lifetime

## Ordered module damage

AP hits collect intersections along the same body up to 500 m from entry. Damage falls with incidence and each module's absorption. A block or ricochet ends the chain. Blasts retain their own hull shielding check. Splash scales by 1 - (distance / radius)², using the nearest point of each collider. Direct impacts use the full payload once. This approximation does not continue through a second vehicle.

[Weapons](../Areas/02.md) · [Network replay](../Areas/09.md)

## Contact search

Azure Front uses ContactSearch.Hybrid in [FireRange](../../Assets/AzureFront/Combat/FireRange.cs). At 50 Hz, integrate each point, select bodies in 64 m cells, filter by sphere, and test the actual one-tick segment against the surviving shapes. The nearest eligible surface supplies the impact and normal. The host resolves damage. Clients replay gun tracers from launch events and authoritative visible IDs.

## Why sweep a segment?

At 50 Hz a 1,000 m/s round covers roughly 20 m on its first tick. Testing the endpoint alone can miss a thin surface. A ray along the traveled segment covers the whole step without a rigidbody, mesh or finite-radius sweep per bullet. Gun rounds cannot be intercepted. Missiles and bombs register a volume with HP so the same segment test can hit them.

Use the closest eligible hit before terrain or water. A filled hit buffer may omit the closest collider, so grow and retry. Moving targets use their pose at query time. A fast target can cross between ticks. This is an accepted accuracy limit for CIWS. Revisit only if measured interception behavior warrants the extra work.

## Why a padded grid?

[ContactGrid.cs](../../Assets/AzureFront/Combat/ContactGrid.cs) groups the ship's hull and engines. Other volumes share a body if bound on the same transform. Rebuild the union of live collider bounds on each active physics tick. Index the occupied 64 m cells after adding 32 m padding. A new range starts at 1,024 hash slots and grows to 32,768 above 32 bodies. At up to 32 bodies an additional world-bounds reject avoids lookups in distant empty space. For paths shorter than the padding, the start cell covers every possible hit. Sample longer paths in pieces shorter than the padding. A query stamp removes repeats from multiple cells or hash aliases.

Filter candidate bodies by the squared distance between the swept segment and the center of the enclosing sphere. Include 2 cm of numerical margin. Dense lists use a four-wide Burst kernel with a scalar tail. Cast the full tick segment only against the remaining colliders. Check owner, HP and nearest distance before applying damage. Clip against terrain and sea independently. A sphere crossing alone never deals damage.

## Why expire by age?

SegmentChecks accumulates distance once per calibration trajectory, fired horizontally from a stationary carrier in free space. The first ticks reaching 3 km and 40 km are 254 and 4304. In play compare age only. Inherited velocity and elevation can change the range. Recalibrate after changing timestep, drag, gravity or muzzle speed. Verify the [reference data](../Ballistics-reference.csv) separately from the [current profiles](../Ballistics.csv).

## Damage boundary

At 70 degrees from the normal or more, remove the shell and emit a harmless reflected trace for 0.4 s. No second hit or explosion. Expiry is also silent. For HE impacts keep the direct collider out of the radius pass to avoid a double hit. The prototype assumes one collider per HP pool. ClosestPoint chooses a vehicle armor gate before the radius pass. Each affected collider also keeps its own armor floor. Reject spent turbines in both passes and in direct sweeps. A ray to each affected turbine raises the threshold to the hull armor when the hull intervenes. This is a conservative approximation of shielding without per-fragment raycasts.

## Local armament foundation

[Weapon profiles](../Weapons.md) compile into indexed Armament values. Compact tracers encode the gun feed slot independently of catalog order. The 120 mm row is a non-firing calibration entry. Ammunition.For returns the same payload by reference. Hardpoints compile the union of allowed IDs and matching tags. Weapons do not instantiate script components for individual Shell rounds. Shell is never offered to sensors. Store the launch ID directly for removal so replay does not depend on age writeback order.

PhysicsPoint stores center and velocity and evaluates local flow at an offset. StationFlight and SpearFlight use that same rigid motion law, as can future ground carriers. A free bomb integrates one point. Guided or lifting stores sample one more point a meter aft. Exponential relative density scales drag and authority. The controller slews a bounded angular velocity, then applies transverse acceleration. The provisional lift budget is 0.00174 times relative density times speed squared. Limit commanded acceleration to this budget plus 20 m/s². Deduct up to 35% of the lateral acceleration along the velocity axis, scaled by the fraction of lift used. Both angular rate and combined turn acceleration are limited. Thrust is an acceleration budget for a fixed number of ticks. No fin mesh solver, variable motor mass or independent attitude rigidbody is required. Paths and signatures are provisional gameplay parameters.

| Sensor | Local tracking contract |
|---|---|
| IR | Heat, view and terrain. A competing flare must overcome accumulated focus. When diversion ends, only the original designation can be observed again. |
| AR | The designated target must pass the missile’s own cone, signature, ECM, range and terrain checks. No post-launch team updates or launcher dependency. |
| SAR | Launch and continued observation require an actual return from the launching unit’s radar. Optical, proximity and allied radar contacts cannot substitute. The missile also checks its own field of view and visibility. |
| AAR | Requires an emitting target. Radar silence matters even when proximity detection still works. |
| Optical | Visibility, view and terrain. The same sensor supplies the cruise and glide controllers. |
| None | Ballistic release without a target. |

Targets are fixed at release. After the initial turn a tracked missile closing faster than the configured threshold can use proportional navigation. Glide rounds and decoy diversion keep their own aim points. The common seeker test uses a cached cosine for the configured half-angle (60 degrees by default). Range and cone reject candidates before the terrain query. A vertical cell can use the frozen launch cue to turn, with no blind lock or launch-time cone exemption. AR uses its catalog range scaled by the target signature and passive ECM. Its private observation runs on the flight step. Fleet pings follow the adaptive scan queue.

Missiles have one steering destination. The launch snapshot provides an initial prediction using detected track motion. Subsequent estimates use successive observed world positions. The game forecasts a waypoint each step with an approximate travel time. It does not simulate the future turns of either actor. The cone only gates visibility. Glide bombs retain their own descent profile. A stationary contact has zero predicted displacement.

Temporary loss freezes the last predicted point for at most 60 ticks. Reacquisition needs two uninterrupted observations before steering resumes. A second gap during recovery cannot reuse the previous prediction. Diversion uses the active flare's predicted point. Only the original designation is eligible for recovery. Proximity uses closest approach along the relative sweep using observed target velocity. Interpolate the actual store segment to locate the burst. Successful interception and expiry suppress warhead damage. The training drone is a stationary proxy. Press U only after its next radar update. The 16 flares have eight visual slots per carrier. Reuse invalidates old seeker references. Each IR flight maintains separate competition scores per flare. Brightness and overlap sustain competition while established contact adds resistance. Decoy expiry or loss of visibility triggers a fresh observation. Failure ends guidance immediately because the old position predates diversion.

The detection manager prioritizes newly registered ordnance within the ray budget. A reused slot invalidates old Track objects so designation cannot transfer. Local Skirmish reserves 32 ordnance slots per ship, shared across both teams. Sandbox has 48 extra slots. A full pool refuses launch before consuming stock.

The aircraft solver starts with the baked loaded reference. AF-20 has eight source positions. Recon has two empty provisional external positions. Removed reference mass changes first moment and inertia. Changed drag area changes local load. Internal racks suppress signature and drag. S-70 uses 16 provisional aft positions and its fully loaded scalar mass as reference. Only a loaded cell contributes physical store mass. One reserve becomes available after 600 ticks. Reserve stock has no mass or location. Service replaces the selected kit if requested and refills the current configuration. No in-flight rebuilding of a detached wing.

A carrier bus regenerates one percentage point per second and an operating radar consumes 0.6. Radar is the only fitted continuous load. PowerBus.Spend and otherDraw support future loads. CombatOperations.SetCountermeasures connects to passive attenuation and allied area coverage without adding live jammer equipment. No missile economy is assumed.

AI evaluates observed danger and assignment pressure independently of gun alignment and operator permission. Planned gun targets and surviving guided rounds influence ranking. Retaliation and explicit orders still take precedence. Existing fire permissions remain independent. Auto-launch uses the AI main designation, a seven-second interval and at most two currently guided commitments. Player salvos prioritize recent compatible designations. Gun counts are decremented only on release. See [local controls](../../README.md).
