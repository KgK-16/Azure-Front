# Flight forces and control authority

**Spear** · [Flight](../Areas/01.md) · [Tuning](../../README.md)

A scripted turn after losing a turbine would produce yaw even when the failed engine had zero thrust. Instead, remove its contribution and let the rigidbody integrate the remaining forces at their actual attachment points. The instructor has limited gyro authority and can redistribute available thrust. It cannot restore a missing force directly.

Anthrite chamber mounts rotate with the hull. Their lift stays vertical in world space by design. Rotating that force with the hull would convert a bank into unintended lateral thrust. Apply all four forces separately. ANT2 and ANT4 share half the load. Solve ANT1 and ANT3 with the actual asymmetric longitudinal arms. In assisted flight compensate thrust pitch and the elevated mounts’ bank moment within each module’s capacity. Manual mode retains static balance only. See [SP2 coordinates](../Fighter/Transfers.md).

Measure the 200 km/h crossing from throttle input, including spool-up. The timer never prescribes velocity. For S-70 derive axial resistance from total thrust divided by squared maximum level speed. Fit thrust to the acceleration target. Mass still changes acceleration. Sample local flow at three longitudinal stations with a zero weighted arm to avoid spurious moments in uniform flow.

Run Editor/FlightChecks.cs. Confirm zero-throttle failure produces no turn, mirrored failures produce opposite yaw, the joint travels 2 degrees in one second, and the 4,000 t baseline crosses 200 km/h on tick 2000.

## XFA Seablade 6.1

[Table guide](../Fighter/Guide.md). The solver works in the orthonormal aircraft frame. Rotate the center velocity minus wind and the angular velocity into that frame once. Use each local arm from the actual mass center for both rotational velocity and moment. Sum six projected surface loads, two thrust lines and full-flow body drag. Rotate those sums back and submit once each to Unity. This preserves asymmetric failure moments without duplicating gravity or borrowing Spear's gyro.

Both wings use positive local up and geometric incidence. The canted fin normals both point predominantly right. Elevator and rudder commands change lookup incidence while the lift direction remains perpendicular to the actual section flow. Elevated fins produce a small pitch moment from profile drag even at zero sideslip. Tail trim and wing incidence share the correction to preserve total lift.

The saved reference area includes all eight wing panels. Keep separate main and horizontal tail stations. Combine the upper and lower fins on each side at the area-weighted quarter chord and use the dominant upper panel normal. This preserves the nine-station contract but approximates the smaller ventral fins' vertical coupling.

Both player schemes use a common normal-load and rate controller. Preserve physical lift, fixed wing incidence and 50 Hz. Use inverse trim and roll feedforward to avoid steady rate error. See [validation](../FighterChecks/Envelope.md). Per-axis manual overrides precede FBW. Only the diagnostic path can bypass it. L disables incidence protection independently. Rate errors use current physics data without simulated electronics lag. [Decisions and measurements](../Fighter/Foundation.md) describe aircraft settings, exclusions and feature boundaries.

## 0.2.5 surface contacts

[HullImpact](../../Assets/AzureFront/Flight/HullImpact.cs) runs on simulated S-70 hulls. Use the largest absolute normal component of relative speed at contact entry. Above 4 m/s, round three times the squared excess to hull damage. This avoids scaling the threshold with a multi-million-kilogram ship mass. The tuning is provisional. Assisted altitude has a local 10 m terrain floor up to the ceiling. This cannot anticipate every slope.

FighterModel extracts left, right, forward and aft extrema at load. FighterLab rotates them with the physics body and checks terrain, water and the test runway alongside the original center check. These fixed points approximate the intact shape and do not follow individual control deflections or detached parts.
