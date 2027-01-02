# Map packages

The Windows player discovers immediate subfolders of `Azure Front_Data/StreamingAssets/Maps` on first use. Restart after editing. Keep the two default packages installed. To add a variant, copy a complete package to a new folder, set its lowercase folder name as `id`, change `label` and edit the data. Use a distinct label. The sandbox and skirmish lobby share this list. No Unity rebuild is required for a player-side variant using an existing template. Back up mods outside the build folder before rebuilding.

## Optional presentation fields

Set `weather` to a WeatherProfile resource name and `grade` to a MissionGrade name under Resources/Grades. For example, use `"weather": "Highlands", "grade": "Neutral"`. Omitting both retains template defaults. Unknown weather uses the template. An explicit missing grade resolves to neutral. LaunchRequest.grade takes precedence over the map grade. These fields control presentation only.

## Archipelago v2

[Straits](Decisions/Straits.md) uses `version` 2, `template` archipelago and a 500000 m span. It shares the entry and registry conventions below. Heights.gz, Splits.gz, Relief.png and Normals.png are its runtime payloads. With `civil` set to true, a tiled map also requires Civil.gz for road and port geometry. Omit the flag for an existing terrain-only package. The [civil authoring plan](../Tools/StraitsPlan.json) is offline input. Change it and rebake the full dependent package to move roads or coastlines. Keep Attribution.txt with the package. Reserves.json records graded terrain for future construction.

## Version 1 manifest

See [fjord](../Assets/StreamingAssets/Maps/fjord/map.json) and [sunrise](../Assets/StreamingAssets/Maps/sunrise/map.json). Use version 1. The registry sorts by numeric `order` then ordinal ID. Presets store the ID and still read the old numeric choice. Missing preset IDs fall back to Fjord. Invalid optional manifests are logged and skipped. The built-in IDs are required for default launch and menu behavior.

- `template` selects the highlands or ocean scene. Test Range is a separate laboratory.
- `span` is the centered square chart width in metres. `margin` is the inward fleet placement buffer. Version 1 templates allow at most 81,920 m and require at least 36,500 m between center and fleet limit. Both version 1 charts are 75,000 m across.
- `entries` contains two positions in metres and yaw in degrees. X points east, Z north and Y up. Ocean uses the vehicle's launch altitude. Highland entries may use the terrain border. Skirmish uses its own formation settings.
- `templateForest` enables the scene's baked woodland layout. Leave it false for unrelated terrain. Alpine shading and other scene resources still belong to the template.

## Terrain files

Ocean requires only map.json. Highlands needs the four files below in the same folder. Keep them synchronized when changing terrain. Validation checks binary lengths, the PNG signature, site IDs and coordinates. It cannot establish that the chart, terrain, entrances and site grading agree.

| File | Meaning |
| --- | --- |
| Heights.bytes | 4097 × 4097 little-endian unsigned R16, west to east from the south row, 20 m spacing. Elevation = sample × 5000 / 65535 − 1000 m. |
| Splits.bytes | One adaptive subdivision rank per height sample. Regenerate alongside heights using the [terrain bake](Decisions/FjordTerrain.md). |
| Relief.png | North-up overview of the playable square, excluding the outer terrain border. |
| Sites.json | Object with a sites array. Each site has unique id, x, y, z, yaw and airfield. B and R prefixes identify friendly service sites for the respective teams. |

## Ownership and limits

[MapRegistry](../Assets/AzureFront/Maps/MapRegistry.cs) discovers packages. [MapView](../Assets/AzureFront/Lab/MapView.cs) binds a scene and projects the chart. [HeightField](../Assets/AzureFront/Maps/HeightField.cs) owns the collider, elevation upload and 320 m peak cache. Gameplay uses [ITerrain](../Assets/AzureFront/Maps/ITerrain.cs). Layer 30 is reserved for terrain visibility queries. Open water uses the sea plane with no heightfield.

Only the selected highlands package loads its full grids. Graphical sessions read the grids and PNG on a worker and upload heights on the main thread in strips. Headless sessions read heights and sites without constructing the visual surface, ranks or chart. Discovery still checks all package files. Visual LOD does not affect collision. The full selected height grid remains resident. Larger tiled terrain and arbitrary world projections are outside v1.

In the editor the shipped Fjord data stays in [the bake folder](../Assets/AzureFront/Fjord). [MapPackaging](../Assets/AzureFront/Editor/MapPackaging.cs) stages those four files into the player at build time. Other packages live entirely under Assets/StreamingAssets/Maps. The scene templates remain part of the build. Peers must have matching files. The session key identifies the map, without content synchronization or integrity negotiation.
