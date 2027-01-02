# Aircraft flight

[Vehicle settings](Vehicles.md) · [Forces and contacts](../Decisions/Flight.md) · [Controls](../../README.md)

StationFlight evaluates local airflow at the surviving stations every 20 ms. Translational velocity and the angular contribution at each offset determine incidence. Density, section coefficients and surface deflection determine force. Each offset from the mass center contributes torque. Keep station ownership consistent with detachable model groups.

## XFA Recon

The controller maps pitch intent to estimated normal load, translates it into incidence and pitch rate, and feeds the tail command forward. A small per-aircraft curve corrects high-speed trim. Empirical coefficients describe these airframes only. Neutral uses projected gravity and acceleration compensation without a stored altitude. Roll feedforward is scaled by available authority. Yaw input sets a slip bias. The normalized intervention setting blends residual feedback while retaining neutral trim.

Keyboard and mouse guidance share the same controller. L switches incidence protection. Surface travel remains rate-limited. Edit [aircraft tables](Recon/Aircraft.csv), [stations](Recon/Stations.csv), [controls](Recon/Controls.csv), [engines](Recon/Engines.csv) and [systems](Recon/Systems.json). The common input tables are Atmosphere.csv, Body.csv and Polars.csv in this folder. Run python -B Tools/BakeFighter.py from the repository root. The Windows build checks the compiled resource against these inputs.

## AF-20 Seablaze

[Seablaze](../FighterChecks/Seablaze.md) uses its own SP2 fit and direct input. It has no FBW or automatic trim. The pilot load response is independent of the control scheme. Keep the fit record alongside changes to its source geometry.
