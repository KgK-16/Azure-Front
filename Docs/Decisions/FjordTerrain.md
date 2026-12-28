# Fjord terrain and surface hierarchy

The AF terrain concept ranks landforms, coast and selective triangulation first, long-range stability and built sites second, and vegetation third. This implementation uses the Flight Maps recipe. All game inputs are local. Neither the plugin nor reference mods are player dependencies.

## Data ownership

Run `python -B -X utf8 Tools/BakeFjord.py` from the project with NumPy, SciPy and Pillow. Tools/FjordSource.npz is a lossless checkpoint of the previous graded and coast-adjusted R16 DEM, SHA-256 6DA2EF88308D8C43D31C3530143FA0AC4EC2D1A9B1EE802401FEF473A20D736B. Decode dx with cumulative unsigned 16-bit addition across columns. A new upstream source or moved site requires changing Tools/Fjord.py and regenerating the checkpoint and Sites.json together. See [source attribution](../Fjord.md). A normal rebuild starts from the checkpoint, never from an already eroded output.

BakeFjord routes water to the steepest downhill neighbour on a smoothed grid, allowing diagonal travel and local sinks. Repeated path doubling accumulates upstream area. Local slope, convergence and convexity distinguish banks, gullies, cliffs and crest shoulders. Nine downstream transfers approximate fans and talus. Sediment is neither conserved nor intended to reconstruct historical glaciation. Broad valley shapes come from the DEM. Damping protects the coast and flat sites. The bake rejects changed land/water signs, changed protected samples, invalid ranges or entry clearance below 100 m.

The south-first Heights.bytes drives TerrainCollider, height queries, peaks, the tree height texture and visual meshes. Terrain rendering is disabled. The headless path retains physics and skips visual construction. The chart crops to 75 km and flips north up. [Alpine](Alpine.md) uses regenerated normals and occlusion. Drainage.png stores channel influence, debris, remapped convexity and grading freedom in linear RGBA at 40 m per texel. Catchments uses these channels for moisture. Folded beds fade by pixel footprint. Existing canopy records remain aligned with individual tree ranks.

## Adaptive geometry

FjordSplits.py uses nested right-triangle bisection. Each shared midpoint has a deviation score from endpoint interpolation, bounded below by the largest child's score times 1.075. Diagonal centres consider both orientations. Thresholds 0.55, 3.2, 12 and 42 m are refinement scores, not maximum surface errors. Shore crossings, nonflat breaks inside protected strips and needed tile-border vertices persist at every level. The R8 ranks cost about 16 MiB. Fully submerged tiles can be omitted. On this map each 5120 m tile contains at least one non-submerged node. A single water quad covers the map. Only the rendered seabed is clipped to -6 m.

FjordSurface builds one mesh per 256-cell tile. A midpoint splits where rank exceeds the level. Retain a coarse mesh from initial construction, then refine on first camera use. Subsequent camera calls replace up to two tiles, giving refinement priority. Selection uses distance to the tile box adjusted by vertical projection scale, ranges 3.8, 10.3 and 26.8 km, and 180/480 m hysteresis. In the last 26% of a transition the vertex shader collapses disappearing vertices to interpolated parent heights. Depth and color use the same positions. Persistent edges stay fixed. All cameras share the currently selected mesh, so widely separated simultaneous views could compete. Teleports may temporarily show coarse tiles.

Each runway and forward site uses a single quad with a shared pavement material. Local metre coordinates define the runway, taxi links, apron, service lane, concrete joints, touchdown wear, team paint and helipad. Clipping is shared by the color and depth passes. Collision stays on the graded field. New buildings, strategic roads, and district generation are outside this revision.

## Recorded generation and build

The 4097-square result spans -234.68 to 2338.75 m. The submerged fraction is 5.0587% including margins. Entry clearances were 1019.58 and 516.48 m. Fixed-border and parent-rank checks passed. For a filled tile at a uniform level the predicted face count equals twice the retained vertex count minus the boundary vertex count minus two.

| Uniform level | Predicted faces across all 256 tiles | Mean density in flat windows | Mean density in mountain windows |
|---|---:|---:|---:|
| 0 | 16,114,540 | 134.3 | 1357.8 |
| 1 | 4,919,852 | 32.1 | 448.7 |
| 2 | 1,573,406 | 18.0 | 134.7 |
| 3 | 797,764 | 14.9 | 59.3 |

Density distributes the vertex weights of the same formula across 640 m windows. Dry windows with relief below 30 m and over 200 m are listed separately. These are estimates before visibility culling. A fully tessellated 81.92 km grid would have 33,554,432 faces. The previous Unity renderer already used variable LOD, so this comparison cannot establish a speedup.

LabBuild.Windows succeeded, including checks of the map bindings and eight level sites. No playthrough, capture or timing run was made. Initial mesh construction, frame times during refinement, camera cuts, contact between visual land and physics, forest transitions, pavement readability and horizon appearance remain unmeasured. Historical timings in the map notes belong to earlier renderers.
