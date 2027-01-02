# Fjord · Azure Front

[Fjord.unity](../Assets/AzureFront/Fjord/Fjord.unity) contains the bootstrap and resource references. On Play, [FjordMap](../Assets/AzureFront/Fjord/FjordMap.cs) creates Unity Terrain, a collider, water and sites. The editor initially shows only the bootstrap. All inputs are local. Play requires neither Python nor network access.

## Runtime preparation

[HeightField](../Assets/AzureFront/Maps/HeightField.cs) uploads the [package](Maps.md) height grid to TerrainData in 128-row strips with deferred LOD synchronization. The final row is uploaded separately. Rendered launches yield every 512 rows and after surface setup. Headless construction skips presentation and completes the same heightfield without frame waits. Block peaks serve navigation and conservative woodland culling. Source bytes and TerrainData remain resident.

## Flight

- Red enters from the southwest at 1,450 m on heading 045°. Blue enters from the northeast at 2,050 m on heading 225°. Both start 300 m beyond each edge of their corner. Hold Shift to accelerate.
- M opens the 75 × 75 km chart with north up and a 15 km grid. In solo mode click to move the ship 440 m above land or water with velocity and throttle reset. In multiplayer the chart is view-only. Simulation continues.
- M or Esc closes the chart. R resets the flight. F2 loads Fjord and F3 cycles registered maps.
- The main altimeter reads above sea level. The bottom readout shows surface clearance. Assist does not avoid terrain automatically.

## Dimensions and data

The X and Z limits are −37,500 to +37,500 m, with north along +Z. The playable area contains 3751 × 3751 vertices and 28,125,000 full-resolution triangles. A 3,460 m border on each side extends the mountains and provides entry clearance. A HUD warning indicates the playable boundary. Land ends outside the border.

[Heights.bytes](../Assets/AzureFront/Fjord/Heights.bytes) contains 4097 × 4097 headerless unsigned 16-bit little-endian samples. The first row is south. Spacing is 20 m. Height in meters is `sample × 5000 / 65535 − 1000`. Center indices are (2048, 2048). Exclude 173 samples on each side for the playable field. [Adaptive terrain](Decisions/FjordTerrain.md) uses four visual levels while Unity Terrain retains full-resolution collision. Projectile tests first check cached peaks in 320 × 320 m blocks.

[Site coordinates](../Assets/AzureFront/Fjord/Sites.json) define the prepared locations. Each 2,500 × 60 m runway sits on a 3,500 × 1,200 m flat strip. Forward sites have a 620 × 620 m flat core. Slopes blend around the sites. Runways, markings and pads are visible. Buildings, garrisons, economy, repair, and cities are pending. Fjord now renders [woodland](Decisions/Alpine.md).

## Sources and adaptation

Reference center 68.425° N, 17.42° E. Terrarium z12 data were sampled at 20 m. Water outlines follow the original z9 atlas to preserve narrow land bridges and sites. Coastlines were refined procedurally. Underwater relief is approximate. Lowlands were raised above water. Slopes above 200 m were progressively amplified to 1.25× above 1,300 m source elevation. After procedural erosion the playable peak is about 2,339 m.

Run `python -B -X utf8 Tools/BakeFjord.py` with NumPy, SciPy and Pillow for an offline rebuild of the heightfield, chart, drainage, lighting, ecology and visual hierarchy. The original source and site generator `Tools/Fjord.py` replaces the checkpoint and Sites.json before running the same bake. It uses work/terrain and downloads missing source tiles. See [generation and geometry](Decisions/FjordTerrain.md).

Terrain Tiles was accessed on 2026-12-19 from [AWS Open Data](https://registry.opendata.aws/terrain-tiles/). [Mapzen attribution](https://github.com/tilezen/joerd/blob/master/docs/attribution.md). Norway terrain data © Kartverket. Europe terrain data produced using Copernicus data and information funded by the European Union – EU-DEM layers. Global ETOPO1 terrain data U.S. National Oceanic and Atmospheric Administration. Global GMTED2010 and SRTM terrain data courtesy of the U.S. Geological Survey.
