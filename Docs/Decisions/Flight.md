# Flight forces and control authority

**Spear** · [Flight](../Areas/01.md) · [Tuning](../../README.md)

A scripted turn after losing a turbine would produce yaw even when the failed engine had zero thrust. Instead, remove its contribution and let the rigidbody integrate the remaining forces at their actual attachment points. The instructor has limited gyro authority and can redistribute available thrust. It cannot restore a missing force directly.

Anthrite chamber mounts rotate with the hull. Their lift stays vertical in world space by design. Rotating that force with the hull would convert a bank into unintended lateral thrust. Apply the two forces separately to retain pitch moments.

Measure the 200 km/h crossing from throttle input, including spool-up. The timer never prescribes velocity. Keep mass in kilograms and tune thrust and drag independently so that a heavier configuration accelerates more slowly.

Run Editor/FlightChecks.cs. Confirm zero-throttle failure produces no turn, mirrored failures produce opposite yaw, the joint travels 2 degrees in one second, and the 4,000 t baseline crosses 200 km/h on tick 2000.

## XFA Seablade 6.1

[Table guide](../Fighter/Guide.md). The solver works in the orthonormal aircraft frame. Rotate the center velocity minus wind and the angular velocity into that frame once. Use each local arm from the actual mass center for both rotational velocity and moment. Sum six projected surface loads, two thrust lines and full-flow body drag. Rotate those sums back and submit once each to Unity. This preserves asymmetric failure moments without duplicating gravity or borrowing Spear's gyro.

Both wings use positive local up and geometric incidence. The canted fin normals both point predominantly right. Elevator and rudder commands change lookup incidence while the lift direction remains perpendicular to the actual section flow. Elevated fins produce a small pitch moment from profile drag even at zero sideslip. Tail trim and wing incidence share the correction to preserve total lift.

The saved reference area includes all eight wing panels. Keep separate main and horizontal tail stations. Combine the upper and lower fins on each side at the area-weighted quarter chord and use the dominant upper panel normal. This preserves the nine-station contract but approximates the smaller ventral fins' vertical coupling.

Steering owns a persistent world direction independent of the filtered camera. Each held key owns only its axis until release. The instructor asks for bank toward the horizontal error and pull in the banked lift plane, using body rates and air-relative velocity for damping. Keyboard bypasses direction tracking. Mouse assist and Keyboard apply the same incidence cap and pitch-rate feedback after axis arbitration. Applying the damper before arbitration would disable it on key presses. The mouse controller supplies a desired pull rate, leaving measured-rate feedback to the shared stage to avoid double damping. Full manual bypasses guidance and protection. These commands use existing stabilators only. The camera transports its previous basis near vertical and limits horizon correction to avoid instantaneous flips.
