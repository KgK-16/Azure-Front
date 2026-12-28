# Fjord surface lighting

The [adaptive terrain](FjordTerrain.md) retains a 20 m collision field and renders separate visual meshes. The main viewing case is flight. The closest layer uses a 256 m faceted tile with a separate 362 m fracture tile. There is no separate ground-level layer.

Run `python -B -X utf8 Tools/BakeFjord.py` for height-dependent layers. BakeAlpine and BakeHighlands also contain the standalone generators for repeating detail assets. Material maps use linear data, mipmaps and BC7 compression. Stand uses uncompressed linear RGBA32 without mipmaps. The Windows build checks dimensions, compression, addressing and material bindings.

* Massif covers 81920 m from southwest to northeast with one texel per cell. RG stores the horizontal components of the cell normal. B approximates visible sky from eight sampled horizons. A stores half the positive horizon slope towards the Highlands sun, capped at 1. This gives distant ridges a soft shadow at low cost. Elevation changes use the same horizon. Turning the sun away from heading -52 degrees fades this approximation out. It cannot resolve narrow occluders between ray samples.
* Bedrock uses a periodic triangulation of 494 irregularly spaced points. Bake a 2048-square heightfield and average 4 by 4 samples into a 512-square texture. RG stores projected normal offsets, B sky visibility and A relative height blended with the mean height of each face. This retains the planes in shade. Only the texture uses these triangles.

The previous material faded out both detail layers by 11 km. The new material blends in a single top projection over 1.9 to 9 km and keeps it beyond both triplanar layers. The broad 2350 m tile is warped to break up repetition. This adds one filtered sample and may stretch on steep distant walls. Keep mipmaps for movement. Highlands haze is 0.017 per km, down from 0.036, so distant slopes retain more contrast. The preset also affects the water and sky in Fjord.

AO attenuates ambient light. The sun uses perturbed normals, the terrain horizon and cloud shadows. Material transitions use local relief so rock protrudes through snow. Keep the terrain depth passes geometric for atmosphere rendering.

## Hybrid terrain

The procedural catchment map follows local slopes in both directions. RG encodes a perturbation of the normal, B marks ridges and gullies, and A marks tree cover at 40 m spacing. This approximates drainage visually without hydraulic simulation. Cover tapers near snow, water, cliffs and the eight site rectangles. The separate fracture tile breaks up smooth facets on steep slopes. Its channels follow Bedrock.

## Woodland transition

The old uniform grid shrank every tree across the same 540–930 m interval. The new mesh has 16 slots per 40 m block at close range. The CPU builds concentric discs once, padding each radius by 57 m so snapping the grid to the next block keeps every visible slot. The vertex Y field packs whole metres, four bits of rank and two bits of corner. The mesh contains 31620 quads versus 36864 previously. Each rank has a separate maximum distance from 420 to 1900 m. Within the rank, the shader varies the cutoff by position. Taller trees tend to persist farther.

The CPU emits blocks in square rings from near to far once when loading Fjord. Opaque cutouts can then reject hidden fragments using the depth buffer. The vertex shader skips light samples outside the screen. A sphere around the card center uses 0.76 times the tree size, slightly larger than half the 0.91 by 1.19 diagonal. The sum of the clip axis and W row lengths bounds the projected extent against each screen edge. Update that radius when changing the card proportions.

Stand has 32 rows of 32 blocks, each with 16 texels. RG stores local XZ, B controls height and A packs a 4-bit variant and a 4-bit density threshold. After quantization the bake resamples stems closer than 3 m, including across block and tile boundaries. This avoids coincident cards without per-frame spacing checks. Pines contains eight conifers and eight broadleaf variants seen from two angles. The shader blends the views as the camera moves overhead. Canopy projects the same overhead crowns at their recorded positions. R stores brightness, G broadleaf contribution, B crown relief and A approximate shade for the Highlands sun. The pattern repeats every 1280 m, masked by the map-specific tree cover. Individual cutouts and the ground projection cannot exactly match at grazing angles. The shadow tile assumes a full stand and can shade openings near the edge.

Meadow supplies moisture, dry grass, tuft variation and irregular patch boundaries. Rotated sampling at two scales and terrain concavity control the color mix. These variations have no effect on flight or collision.
