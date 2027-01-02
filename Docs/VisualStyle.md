# Azure Front | Visual direction

[Developer guide](START.md) · [Implementation order](GraphicsRoadmap.md) · [Current renderer](Decisions/Rendering.md) · [First sortie](Roadmap.md)

**Atmospheric stylized realism** describes the world. **Stylized hard-surface realism** describes its machines. These are working art direction terms. The visual goals below guide production. Techniques, colors, distances and budgets are starting points for evaluation. See [current rendering](Decisions/Rendering.md) for what ships in 0.1.

## What should survive a reduction in quality

The sky is playable space. A viewer should recognize Azure Front from a frame of sky, archipelago and water with the HUD hidden. A bright, peaceful tropical environment can frame heavy, restrained industrial machines. Preserve readable silhouettes, scale, atmospheric depth, sun direction, weather, navigation and combat cues at every quality level. Reduce sample counts, secondary detail and cosmetic density first.

- Let clear sky, shallow water, sunset and illuminated cloud edges carry strong saturation. Keep colors related within each scene. Reserve vivid paint and lights on vehicles for small functional accents. Avoid a permanent grey military filter.
- Establish scale with several nested sizes of cloud, layered mountain silhouettes, city districts, tiny bridge traffic, large moving shadows, waves and physically consistent inertia. Avoid equally sized trees, uniform sharpness to the horizon, aggressive depth of field and instant motion that suggest miniatures.
- A dark silhouette can carry a distant ship. Preserve readable control surfaces, material differences and contact shadows up close. Keep detail where it communicates motion, construction, size or damage.
- Judge the ungraded image first. Lighting, geometry, normals, materials and air must carry the composition before the finishing grade. Keep the HUD and its configurable player, ally, enemy and warning colors outside world grading. Pilot blackout and redout retain their own gameplay controls.
- Simulation owns forces, collisions, weather relevant to play, detection and damage. Presentation consumes available state. Neither visual quality nor a cosmetic mood preset changes a sensor result. Never expose a hidden network entity or create a contact from a light sprite.

## Reference translation

Use original ASCW designs and assets. These references describe qualities to study. No dependency on clipboard files, third-party game assets or reverse-engineered art is required.

| Reference | Carry into Azure Front |
|---|---|
| Author's SimplePlanes 2 Seablaze | Smooth pointed nose, wing roots, simple planes of paint, dark exhausts, restrained turquoise lights, moving gear and controls |
| Helix and Double-Tap weapon sheets | Small bevel highlights, large clean surfaces, dark recesses, selective seams and markings |
| Mecha 209 and 619 illustrations | Uneven detail density, mechanical weight, shadow masses, local wear, slate with amber or ivory with vermilion. Retain playable shadow detail |
| Train under a towering white cloud | Tiny bridge and train against immense vertical cloud growth, saturated blue sea, cool shadows |
| Boats under pink clouds | Dark silhouettes, receding blue ridges, peach light reflected in water |
| Aircraft over a rose cloud deck, amber storm tower, halo and tropical shore | Distinct light above and below clouds, dark teal against warm edges, rare optical events, clear tropical noon |
| [ANANTA](https://store.playstation.com/en-ca/concept/10009022) | Read the waterfront, skyline landmarks and sunlit district masses from altitude |
| [Ace Combat 7](https://www.bandainamcoent.com/games/ace-combat-7/) and Project Wingman | Cloud crossings, speed and memorable mission palettes |
| Nuclear Option | Combat scale, legible systems, localized visual consequences and distant readability |

## Vehicle production

Start from the author's SP2 design and exported smoothed geometry where available. Preserve proportions, taper, surface continuity, pivots, center references, markings and functional separation. Repair gaps, unwanted overlaps and blunt silhouettes before adding detail. Spend triangles on the outline, reflected highlights and moving parts. Use smooth normals on airframes and missiles, weighted normals on large plates with narrow bevels and split normals at real seams. Try one or two bevel segments where they catch light. Preserve actual gaps at hinges. Avoid smoothing across independent components.

Model intakes, nozzles, pylons, optics, gear, wheels, doors, flight surfaces, rotors, turrets, hatches, antennae and substantial recesses as needed. Put shallow lines, small vents, fasteners, stencils, paint texture and localized dirt into masks, decals or normal maps. Use clean panels over most of a surface. Try 70% quiet area, 20% panel structure and 10% concentrated mechanisms. For paint start with 60/30/10 primary, secondary and accent, often reducing military accents to 2–5%. These are composition aids.

| Shared finish | Metallic | Roughness |
|---|---:|---:|
| Naval or industrial matte paint | 0 | 0.48–0.65 |
| Aircraft paint | 0 | 0.32–0.48 |
| Radome | 0 | 0.55–0.75 |
| Exposed steel | 0.9–1 | 0.28–0.50 |
| Heated nozzle metal | 0.8–1 | 0.40–0.70 |
| Rubber | 0 | 0.70–0.90 |
| Optical glass | 0 | 0.04–0.18 |
| Concrete | 0 | 0.70–0.95 |

Include asphalt and emissive finishes. Convert roughness to the shader's smoothness convention once. Use data to assign existing finishes, colors, masking, markings and wear. Paint covers the metal. Reserve chips for exposed edges, heat around nozzles, oil near moving joints, salt streaks on ships and fading on selected panels. Avoid uniform noise and universal white outlines. Test a gentle diffuse ramp, sky reflections and directional rim highlights while preserving smooth specular motion.

Candidate swatches in display space — recess #171D24, graphite #2D353E, steel #414F5C, slate #687E91, aviation blue #A6B6C7, ivory #D8D6C9, vermilion #C84A35, amber #E6A34C, turquoise #67EAD8. These do not replace interface colors.

| LOD0 planning envelope | Triangles per asset |
|---|---:|
| Small missile / large anti-ship missile | 500–2,000 / 2,000–6,000 |
| Pylon / bomb | 300–1,000 / 500–2,000 |
| Fighter / heavy aircraft | 15,000–40,000 / 30,000–70,000 |
| S-70 / large ship / turret | 40,000–100,000 / 100,000–250,000 / 3,000–12,000 |
| Ordinary building / landmark | 100–1,500 / 3,000–15,000 |

Use actual view size, material count and scene load to judge exceptions. Cosmetic damage follows module state. Expose a closed backing surface where collision remains intact. Use bounded non-colliding fragments. See the [sortie damage rules](Roadmap.md).

## Sky, weather and mission mood

Keep three inputs distinct. Weather describes sun position, air, wind, precipitation and cloud geometry. Environment lighting derives the sun, sky, reflected light, shadows and particle response. A mission grade controls exposure, contrast, saturation, shadow and highlight tint within readable limits. Blend presets without abrupt exposure jumps. Preserve independently authored physical visibility. The same weather should support multiple moods.

| Look | Zenith | Horizon | Lit cloud | Shade | Use |
|---|---|---|---|---|---|
| Azure | #17478B | #A2D8F4 | #FFFDF4 | #7899BC | Clear signature day |
| Pacific | #17658C | #B8E9E6 | #FFF8DC | #568C9C | Tropical coast |
| Rose Dawn | #7289B2 | #F7C6BE | #FFE3D4 | #687B98 | Soft dawn |
| Amber | #123E50 | #DE8651 | #FFB348 | #783F42 | Dramatic sunset |
| Monsoon | #263D50 | #91A5AE | #CDD5D5 | #344655 | Storm front |
| Steel | #445363 | #A8B5C0 | #DFE4E6 | #46515F | Cold operation |
| Ash | #55494A | #BC8B68 | #EAA56F | #392F32 | Aftermath |
| Twilight | #121E40 | #B87786 | #E9A598 | #293451 | Dusk |
| Midnight | #070F22 | #233B53 | #627C9D | #101928 | Night |

These display references need calibration after HDR exposure and tone mapping. Start with Azure and Pacific. Favor warm sun, cool sky fill, blue-grey shadows and gentle bounce from ocean or terrain. Allow bright cloud edges without clipping the whole cloud. Retain dark detail for spotting against mountains.

Design clouds at landscape scale. Try small cumulus 0.5–2 km across, larger forms 3–10 km, towers 8–15 km vertically, banks 20–100 km and fronts 100–300 km. Try 5–30 km pools of sunlight and 2–20 km rain cells. Mix broad quiet interiors with medium lobes and fine edge erosion. Use volumes where flight crosses them, sheets for high wisps and cheaper distant representations. Shape weather with maps and local regions. A full meteorological solver is outside scope.

## Reading Straits from altitude

The 500 × 500 km map needs four spatial scales. At 5–100 km read climate, mountain chains, drainage, coast depth, wetlands, plains, cities and industry. At 100 m–5 km read fields, forest boundaries, exposed rock, valleys, quarries, roads, runways and port basins. At a few metres to 100 m read roofs, tree clusters, surface transitions and bridges. Reserve sub-metre detail for close passes. Preserve the authoritative elevation, collision, sites and clearances when adding surface layers.

Kang-Lao needs a distinctive skyline and engineered waterfront. Facility should read as one immense industrial port. Use roof color, height bands, grouped shadows, vegetation breaks, road hierarchy and night masks. Keep major bridges, towers, cranes, stacks and navigational lights identifiable as districts merge. Let distant mountains lose contrast progressively, with denser air over water and valleys and clearer air aloft. Avoid using uniform fog to hide LOD transitions.

## Combat light and finishing

A night launch should reveal the ejection cloud, a pause, motor ignition and then a moving patch of illuminated smoke. The nozzle can be hidden while the plume is visible. Warm fresh exhaust cools into ambient smoke. After motor cutoff remove the powered glow and let residual material disperse. A flare can become visible before a HUD track exists, subject to available world state. World lights carry natural source colors. A sensor track may persist after visible light is gone.

Favor HDR, controlled tone mapping, restrained bloom, stable antialiasing and subtle grading. Use heat distortion, lens flare, grain, vignette and sharpening selectively. Motion blur should be optional. Reserve depth of field for menus and replays. Avoid persistent lens dirt, strong chromatic aberration, excessive halos, crushed shadows and blur that hides targets. Rare halos, rainbows, glories and illuminated cloud edges should depend on viewing conditions.

Compare three treatments with the same Seablaze, light, camera and Straits location. A is clean industrial PBR, B adds cinematic atmospheric light, C emphasizes graphic contrast and selective edges. Start with B and restrained elements of C. Keep the final choice open until moving views, distant targets and low quality have been compared.
