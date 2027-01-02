# Straits terrain · package v2

The 500 × 500 km play area is a flat local game grid with north along +Z and a central origin. The working name is Straits. The supplied 2000 × 2000 sketch in new map.kra (SHA-256 5B8B29A7535F27369EAEDE878F8206E3A20C3F9BCF84B25B21029B50D75FF35E) guides the four island regions and reserve types. Its contours and elevation colors do not constrain the resulting coastline.

## Reproduction

The source is a collage of actual topography. See [attribution](../../Assets/StreamingAssets/Maps/straits/Attribution.txt), [Mapzen terrain](https://registry.opendata.aws/terrain-tiles/) and [source checksums](../../Tools/StraitsDEM.json). Use the 42 compressed Skadi files named by the checksum keys. For each key K, fetch https://s3.amazonaws.com/elevation-tiles-prod/skadi/L/K.hgt.gz with L equal to the first three characters of K, into Logs/K.hgt.gz. Files are big-endian signed 3601 × 3601 heights. The baker verifies each checksum. The player runs offline.

From the project root, with Python, NumPy, OpenCV, SciPy, Pillow and Shapely 2.1.2

```
python -B Tools/BakeStraits.py collage finish pack
python -B Tools/StraitsAtlas.py
python -B Tools/StraitsCivilAtlas.py
```

[The baker](../../Tools/BakeStraits.py) assembles sixteen coastal cutouts and six inland windows. Taiwan, Negros, Leyte and Bali provide the principal watersheds. Overlapping terrain includes Hong Kong, Ha Long, Thai islands and Vietnamese coasts. Interior masks blend mountain and basin sections from China, Vietnam and Thailand. Relative orientation, horizontal and vertical scales and datum vary by region. This is fictional terrain. No third-party game geometry or map textures are used.

Logs/collage.npy holds the ungraded north-up mosaic. The finish pass lowers two passages, closes small gaps, slopes the shelf and smooths joins to produce Logs/shelf.f32. From an unchanged shelf run `python -B Tools/BakeStraits.py works pack` to regenerate the civil works, final grid, normal field, chart and both terrain payloads. Do not mix an old road mask or height file with a new plan.

## Civil works

The road and harbor sketch in map info.kra (SHA-256 0FA347BC58F755C019364A2F2E63597F81B7B99ECB537338B6FAD205E767D1CC) supersedes the first set of reservations. The [plan](../../Tools/StraitsPlan.json) uses kilometres east and south of the northwest corner. Site tuples contain name, type, east, south, yaw clockwise from north and platform height in metres. Half width, half length and grading margin are in metres. The [21 output reservations](../../Assets/StreamingAssets/Maps/straits/Reserves.json) use game coordinates. They include five cities, two international, two military and four small airfields plus eight helipads. These are level footprints without buildings, runways, service or gameplay logic. Directional names are working identifiers.

Each route has a class and control points. M and T have two lanes per direction on a 25 m section including shoulders and median. R carries one lane each way on a 10 m section. Repeat an endpoint in another route to connect a junction. The [compiler](../../Tools/StraitsWorks.py) rounds bends and samples longitudinal profiles at up to 36 m spacing. It grades the ground under surface roads, cuts portals into high ground and uses decks over water and deep valleys. T explicitly requests a covered link. The chart dashes show buried routes. Portals have dark closed faces, with no playable tunnel interior. No vehicle routing graph, city street grid, traffic or small settlements are included. The cross-section approach draws on the earlier Meridian road study. No game assets or alignments were imported.

Port pieces are rectangles or polygons. The compiler unions them, removes cuts, adds outer works and grades land and dredged water independently. A concrete cap, fascia and coping give the quays a hard edge beyond the height grid resolution. Kang-Lao uses a series of reclaimed terminals and detached breakwaters. Facility has an enclosed industrial basin and a separate western chain of yards. Reference layouts include the [Tokyo terminal plan](https://www.kouwan.metro.tokyo.lg.jp/documents/d/kouwan/39289_port_of_tokyo2024#page=5) and [Diego Garcia lagoon](https://eol.jsc.nasa.gov/Collections/EarthFromSpace/printinfo.pl?PHOTO=STS038-86-104). Coast and terminal scale are fictional.

The civil manifest flag enables [Civil.gz](../../Assets/StreamingAssets/Maps/straits/Civil.gz). The gzip member contains AFC1, an int32 batch count, then a contact byte, int32 vertex count and int32 index count per batch. Each vertex is six little-endian float32 values for XYZ, UV in metres and surface code. Indices are local int32 triples. Codes 1 through 7 select road, divided highway, apron, wall, trim, dark portal and junction respectively. [CivilWorks](../../Assets/AzureFront/Maps/CivilWorks.cs) uploads shared-material meshes by 10 km centroid district. Structural meshes have layer 30 collision and contribute to peak queries independently of land occupancy. Graded terrain supports ordinary roads. Headless loading keeps only collision batches. The civil layer is resident and frustum culled, without distance streaming or destruction.

## Runtime and geometry

[IslandTerrain](../../Assets/AzureFront/Maps/IslandTerrain.cs) and the existing relief renderer share one quantized 12801 × 12801 source grid at 39.0625 m intervals. The package uses the Fjord scene for its sky, sea and material resources. A separate linear normal and occlusion image replaces Fjord's terrain field. The tropical material excludes alpine snow and the baked forest layout.

The grid is partitioned into 25 × 25 cells of 20 km, each with 513 × 513 samples. Cells wholly below sea level have no terrain payload. Heights.gz and Splits.gz each contain a gzip member with ASCII AFH2, a little-endian 32-bit cell count and records of unsigned byte X, Z and row-major samples from southwest. Heights use the same R16 encoding as Fjord. Ranks are bytes. Neighboring records share their outer samples. Preserve the same record coordinates in both files.

Physics uses terrain colliders and 625 m conservative peak blocks. Graphics builds 10 km sections with four nested error thresholds at 1.35, 5, 18 and 60 m. Coasts, graded margins and shared edges are protected. The baker processes the global diamond hierarchy in row batches to bound temporary memory. See [Fjord terrain](FjordTerrain.md). Coarse meshes are prepared in batches before flight. Mesh LOD varies with the camera. All occupied cells remain resident, including those outside the view. Headless loading omits rank and texture decoding. No floating origin or long-distance streaming is included.

[The atlas](../../Tools/StraitsAtlas.py) reads the actual compressed package, checks shared rows and columns plus reserve flatness, and draws topographic views in Logs/Straits. Water tint indicates distance from land. Oblique views have equal axes and illustrative shading. These are offline authoring plates, independent of Unity rendering.

## Baked counts

Logs/CivilPack.log records 33,997,394 / 15,464,024 / 6,099,796 / 3,652,346 visual triangles for uniform terrain levels 0 through 3 before culling. Across 391,655 reserve core samples only 3,504 have nonzero split rank at the finest level. Counts describe adaptive split demand, not triangles per frame. Pinning road shoulders increases distant mesh cost compared with the earlier terrain-only bake.

The authored centre lines total 1,114.32 km of divided highway and 1,876.97 km of two-lane roads. These include approximately 343.46 km of bridge and viaduct sections and 278.52 km of covered alignments. There are 49 junctions, 288 elevated runs including 13 cable crossings, and 157 covered runs. Civil meshes add 482,373 visual-only triangles and 146,176 shared contact and visual triangles after the [rendering review](Rendering.md) in Logs/VisualCivil.log. The full map occupies 87,982,905 bytes excluding metadata. See [build verification](../Areas/10.md).
