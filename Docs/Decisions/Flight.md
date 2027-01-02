# Flight forces and control authority

**Spear** · [Flight](../Areas/01.md) · [Tuning](../../Assets/AzureFront/Lab/Resources/Spear.asset)

A scripted turn after losing a turbine would produce yaw even when the failed engine had zero thrust. Instead, remove its contribution and let the rigidbody integrate the remaining forces at their actual attachment points. The instructor has limited gyro authority and can redistribute available thrust. It cannot restore a missing force directly.

Anthrite chamber mounts rotate with the hull. Their lift stays vertical in world space by design. Rotating that force with the hull would convert a bank into unintended lateral thrust. Apply all four forces separately. ANT2 and ANT4 share half the load. Solve ANT1 and ANT3 with the actual asymmetric longitudinal arms. In assisted flight compensate thrust pitch and the elevated mounts’ bank moment within each module’s capacity. Manual mode retains static balance only. See [SP2 coordinates](../Fighter/Transfers.md).

## Surface contacts

[HullImpact](../../Assets/AzureFront/Flight/HullImpact.cs) runs on simulated S-70 hulls. Use the largest absolute normal component of relative speed at contact entry. Above 4 m/s, round three times the squared excess to hull damage. This avoids scaling the threshold with a multi-million-kilogram ship mass. The tuning is provisional. Assisted altitude has a local 10 m terrain floor up to the ceiling. This cannot anticipate every slope.

FighterModel extracts left, right, forward and aft extrema at load. FighterLab rotates them with the physics body and checks terrain and sea level at each point alongside the center clearance check. These fixed points approximate the intact shape and do not follow individual control deflections or detached parts.
