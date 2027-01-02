# Azure Front | Graphics implementation order

[Visual direction](VisualStyle.md) · [Current renderer and evidence](Decisions/Rendering.md) · [First combat sortie](Roadmap.md) · [Map packages](Maps.md)

This is the recommended sequence for new work. Numbers are stable work references. Earlier numbers have priority within each stage. The After column identifies hard dependencies so independent tasks can advance. Each row describes a missing increment and its acceptance evidence. Items 1–7 have a first implementation. Item 8 has a staged Fjord review. Full sortie acceptance depends on the shared encounter and ground route in Roadmap.md. See [coverage and limitations](Decisions/Rendering.md#p0-route) before closing acceptance. No new milestone dates are implied.

## Starting point and scope

Unity URP already provides HDR, depth, post-processing, SRP batching and four cascades over 420 m in the PC asset. WorldRendering controls Off, FXAA and SMAA Medium or High. FjordSurface already refines terrain for the primary view. Straits has sparse relief, roads and engineered ports. Geometry and physics data remain resident. Atmosphere selects Sunrise or Highlands. CloudFeature already integrates a single volume at half width and height on Low and Medium or full resolution on High. The cloud shader fades distant density over 30–58 km. RocketSmoke already uses a 4,096-slot pool and soft WorldBillboards. GunneryView and combat audio have independent owners. See [verified coverage](Areas/10.md).

Extend these owners and the existing registry, package and shader paths. Keep one primary terrain driver. Auxiliary views must not thrash terrain selection. Use explicit RenderGraph dependencies for transient textures. Keep persistent history per view. A single global weather environment is acceptable until an independent view requires separate inputs. Keep visual work off the headless path and independent of the 50 Hz simulation. Avoid a central graphics manager, a new pipeline or a universal effect abstraction without measured need.

**First sortie boundary.** Deliver the small route-specific portions of 1–8 for AF-20 Seablaze and S-70 on Fjord. Keep the existing playable loop and fallback rules in [the milestone](Roadmap.md). Seablade on Straits is the art comparison, separate from the playable aircraft. Full weather, cities and extended VFX do not block that sortie. If a later stage fails, retain the last stable quality path and record the failing scene and cost in the owning area.

## P0 · Establish a readable playable route

| No. | After | Deliverable | Acceptance evidence |
|---:|---|---|---|
| 1 | — | Establish fixed cameras, sun, scale, resolution and hardware. Reuse RenderReview, the runway approach, a ship silhouette and a launch. Record CPU, GPU, memory, frame-time spikes and visible workload separately. | Reproducible baseline distinguishes isolated rendering from live flight. Compare identical views with HUD on and off. |
| 2 | 1 | Define common world lighting inputs for sun direction, radiance, sky fill, ground bounce and haze. Audit custom shaders, lit vehicles, water, pavement and particles. | Rotating the sun changes lit sides consistently. Range and menu transitions leave no previous sky bindings. |
| 3 | 2 | Separate physical weather, lighting and mission grade. Keep existing map defaults. Add data overrides, bounded exposure and a neutral fallback. | Switching mood in identical weather leaves physics, visibility rules, HUD colors and pilot effects unchanged. Missing overrides preserve existing maps. |
| 4 | 2 | Set minimum material response on runway, ship and aircraft. Establish paint, dark recess, glass, rubber and metal examples. Restore contact where needed with baked occlusion and near shadows. | Wheels sit on the runway, aircraft silhouette reads against hills and ship engines remain distinct in shade. |
| 5 | 2, 3 | Introduce height-dependent aerial perspective across terrain, water and vehicles. Match horizon and sky. | Mountain layers separate from sea level and altitude. No hard fog wall or double haze on opaque surfaces. |
| 6 | 4, 5 | Check launch, impact, splash and tracer scale on the sortie route. Reuse pooled smoke and transient shots. Preserve event timing through chart suspension. | Ejection, motor ignition and impact are distinct. A flash disappears on the next empty frame. Audio continues independently. |
| 7 | 4, 6 | Bind one S-70 propulsion group and hull backing plus an aircraft hit indication to authoritative module state and hit position. Add local scar and pooled debris. | Engine loss stops its exhaust. Re-entry restores the scar without replaying the burst. No collision holes, replicated debris or damage from cosmetic fragments. |
| 8 | 3–7 | Review takeoff, engagement, recovery, loss and retry on the proposed route. Retain accessible low settings. | No stale effects, missing geometry, ghost lights or obscured objectives. Record unresolved failures separately from art polish. |

## P1 · Establish the signature sky and night combat

| No. | After | Deliverable | Acceptance evidence |
|---:|---|---|---|
| 9 | 3–5 | Compare Seablade treatments A/B/C from the style guide at fixed Straits views. Include roll, zoom, noon, dusk, low settings and a distant target. | Record selected treatment and rejected artifacts before converting a fleet. Keep B with restrained C as the candidate. |
| 10 | 3, 5, 9 | Author Azure, Pacific, Rose Dawn, Amber, Monsoon, Steel, Ash, Twilight and Midnight. Blend grades in time and space. | Horizon, reflected sky and aircraft share the palette. Changing grades does not shift interface color or cause exposure pumping. |
| 11 | 2, 5 | Derive distant mountain visibility from terrain horizon data across sun headings. Add broad occlusion. Preserve near cascades. | Rotate sun over ridge and port. Shadow direction follows, with no sudden cutoff at the near shadow limit. |
| 12 | 3, 5 | Extend the existing raymarch with a weather map, local bases, thickness, density, wind and distinct cloud families. Mix high sheets, fly-through cumulus, towers and distant banks. | Below, inside and above views agree. Crossing the existing fade range produces no conspicuous ring. |
| 13 | 12 | Add self-shadowing, bright sunward edges, approximate multiple scattering and coherent extinction. Expose cloud transmittance for world effects at their depth. | A light in front of a cloud remains clear. A light within it fades with optical depth. A light behind a dense bank disappears. |
| 14 | 11, 13 | Project shared moving cloud shadows onto land, ships, ocean and aircraft. Trial 5–15 Hz map updates with interpolation and stable anchoring. | The same patch crosses land and water continuously during fast flight. No visible stepping or camera-locked shadows. |
| 15 | 12, 13 | Bound cloud cost with empty-space skipping, adaptive steps and depth-aware reconstruction. Trial per-view temporal reuse with rejection on cuts, zoom, weather changes and disocclusion. | Compare Low through High during cloud entry and rapid turns. Retain a history-free fallback if trails persist. |
| 16 | 3, 5, 6 | Add a shared, batched distant-light path driven by source data. Use an HDR mask before bloom, stable subpixel coverage, natural color and depth testing. | Subpixel lights remain stable under zoom. Terrain and ships block them. No fixed-size marker, team tint, false sensor track or disclosure of unavailable entities. |
| 17 | 10, 13, 16 | Couple powered emission to actual motor state where available. Attenuate by angle, range, exposure, haze, rain and cloud transmittance to source depth. | Day/night and front/side/rear views differ. Direct nozzle light can vanish while side smoke remains visible. Cutoff removes powered emission. Document any remote approximation. |
| 18 | 6, 10, 17 | Bake original smoke flipbooks with six directional lighting responses. Shade via sun, ambient and the parent motor contribution. Separate hot emission, lit smoke and cold residuals. | Fresh smoke lights up at ignition and loses warmth with separation. Old smoke follows environmental light. No Unity light per motor. |
| 19 | 17, 18 | Join near puffs to deformable world-space ribbons and distant sprites using projected size, fading, hysteresis and exposure. Separate exhaust from aerodynamic condensation. | Follow a salvo through turns, cutoff, camera reversal and optical zoom. No dotted gaps, duplicated brightness, permanent glow or ribbon flips. |
| 20 | 16–19 | Allocate a capped set of nearby real lights by visible contribution. Blend priorities. Reuse distant sources for afterburners, gun flashes, beacons, runway, ports, cities and fires. | A crowded night launch lights nearby surfaces without a light per source. Distant lights remain visible within the same occlusion rules on Low. |

## P2 · Make Straits readable at altitude before mass production

| No. | After | Deliverable | Acceptance evidence |
|---:|---|---|---|
| 21 | 1, 5 | Audit precision near map edges and long flights. Compare camera-relative rendering, local tile origins and the need for coordinated origin shifting. | Measure jitter, depth seams and marker drift near ±250 km. Any simulation or networking change needs separate design review. |
| 22 | 11, 21 | Bake geographic macro color, land cover, moisture, vegetation, urban density and shallow-water masks from shared map coordinates. Include filtered mips and tile borders. | Coast, estuaries, rock, valleys, farms, urban areas and runway pads register with authoritative terrain and chart at several altitudes. |
| 23 | 21, 22 | Define versioned optional visual tiles, fallback summaries, residency limits, asynchronous reads, bounded upload and eviction. Retain collision and gameplay availability. | Repeated high-speed approaches, reversals and teleports show coarse coverage while loading. Memory stabilizes. Old packages and headless simulation still work. |
| 24 | 22, 23 | Add landscape-scale variation, rock strata and shore transitions. Introduce instanced ecological groups, distant canopy coverage and protected clearances. | No repeating checkerboard or camera-attached forest. Roads, airfields and city pads remain clear. |
| 25 | 22, 23 | Author a Kang-Lao waterfront and Facility sample with district height bands, roof colors, landmark silhouettes, road hierarchy, bridge and quay connections. | Identify both areas from high altitude with labels off and from a low approach. Protect the planned megastructure footprint. |
| 26 | 25 | Build HLOD from buildings to blocks, districts, skyline proxies and macro surface. Preserve logical IDs, landmark damage, harbor lights and district masks. | Sweep through all levels in both directions. No doubled lights, floating roofs, disappearing bridges or destroyed landmarks returning. |
| 27 | 11, 14, 26 | Add simplified district shadow casters, roof occlusion and light masks. Integrate runway patterns, towers and street clusters with distant lights. | District mass reads from altitude by day and night. Shadows remain aligned without extending near cascades across the island. |
| 28 | 10, 14, 22 | Integrate ocean depth color, sun and sky reflections, near waves, foam and wakes. Budget reflection views independently. | Cloud and sunset colors continue in water. Horizon is stable in a bank. Reflections do not drive primary terrain LOD. |
| 29 | 23–28 | Expand validated layers across selected regions, including fields, industrial zones, roads, islands and airports. | High-altitude and low-route comparisons pass before repeating the pattern elsewhere. Record resident bytes and worst tile-upload frame. |

## P3 · Scale the asset and effect library

| No. | After | Deliverable | Acceptance evidence |
|---:|---|---|---|
| 30 | 4, 9 | Standardize SP2 import finishing, surface normals, selective bevels, panel masks, decals, material slots, LODs, animation pivots and damage groups. | Compare silhouette, highlights and full control travel to the author's source. No accidental changes to physics or hardpoints. |
| 31 | 7, 18, 30 | Extend sectional visual damage to supported vehicles. Add scorch, closed exposed interiors, persistent fires and brief nonphysical fragments. | Distinguish loss, shutdown and destruction. Revisit from a distant LOD without restoring a lost module or replaying effects. |
| 32 | 18–20 | Populate pooled flipbooks for launch, impact, airburst, fire, splash and detonation. Add mesh spray, hot exhaust distortion, sparks, wing condensation and high-altitude trails. | Effects differ in scale and duration. Replay of a shared event does not double-emit. Each effect has a cheap far representation. |
| 33 | 19, 32 | Bound transparent pixel coverage and material batches. Trial half-resolution smoke with depth-aware upsampling. Keep flashes and thin sparks sharp. | Compare nearby launches and overlapping salvos. No silhouette halos or missing critical visual cues under load. |
| 34 | 13, 20, 33 | Trial a camera-space volumetric grid for valley mist, rain shafts, industrial haze, rays, lightning and fire illumination. Reserve true local smoke volumes for large events or fly-through exposure. | Demonstrate a visible improvement over layered sprites within budget. Fall back to analytic haze and lit impostors. Ordinary missile trails and far blasts remain cheap. |

## P4 · Finish and qualify

| No. | After | Deliverable | Acceptance evidence |
|---:|---|---|---|
| 35 | 10, 12, 28 | Add condition-driven halos, circular rainbows, glories, sunset trails and intermittent cloud illumination. | Correct sun and observer geometry. Rare events do not cover aiming cues. |
| 36 | 9, 15, 33 | Tune restrained bloom and tone mapping. Trial optional TAA, resolution scaling, sharpening and subtle optical effects only where justified. | Inspect fast silhouettes, wires, ribbons and lights. Require working motion vectors and history reset before TAA. Preserve SMAA and a blur-free option. |
| 37 | 8, 20, 29, 31–36 | Qualify quality tiers on the same scenes. Include chart suspension, restart, replay, local pair, weather changes, a busy port, salvos, cloud crossings and long flights. | Publish measured CPU/GPU distributions, VRAM and peak spikes with build, device and settings. Explicitly record deferred optional effects and fallbacks. Compare visibility and authoritative outcomes across tiers. |

## Working limits and decision rules

All values below are hypotheses for trials. Preserve the [existing evidence](Areas/10.md) separately. A 60 Hz frame lasts 16.67 ms, 90 Hz 11.11 ms and 120 Hz 8.33 ms. Evaluate a full representative frame on RTX 3070 at 1920 × 1080 as a starting reference. Record GPU pass timings, CPU main and render threads, median, 95th and 99th percentiles, memory, overdraw and scene counts. An isolated camera loop cannot establish battle FPS.

| Candidate GPU category | Trial ms per visible category per frame |
|---|---:|
| Static sky / procedural atmosphere | 0.05–0.15 / 0.1–0.4 |
| Simple particles / ribbons / flipbooks | 0.1–0.4 / 0.05–0.25 / 0.1–0.5 |
| Six-way smoke | 0.3–0.8 |
| Volumetric fog / cloud layer | 0.5–1.5 / 1.5–3.0 |
| Optional local smoke volumes | 1–3, only with demonstrated headroom |

These categories overlap and some are alternatives. Never allocate every maximum at once. If budgets fail, first reduce secondary particle coverage, volume samples and update frequency, then proxy detail. Retain stable silhouettes, weather occlusion, motor state and readable HUD. Keep changes reversible by stage.

- **Cities** — trial separate geometry below 1 km, instances to 4 km, blocks to 12 km, districts to 30 km, skyline to 80 km, then macro coverage and surviving landmarks. Select by projected size, visibility and zoom.
- **Missiles** — trial full near effects below 300 m, simplified body to 1.5 km, strips and puffs to 5 km, light plus thin trail to 15 km, then eligible light only to 40 km and beyond if detectable visually. Never guarantee visibility at a fixed distance.
- **Shadows** — try contact detail over 50–150 m, nearby cascades over 0.5–1.5 km only if justified, simplified building shadows to 5–15 km, district approximation to 20–40 km, horizon-based terrain farther out.
- **Surface storage** — 8,192 samples across 500 km give about 61 m per texel, 16,384 give 30.5 m. An 8K BC7 layer with mips is about 85 MiB. Compare tiled compression and residency before increasing resolution. Keep high-frequency data local.
- **Technical reading** — [Guerrilla cloud rendering](https://www.guerrilla-games.com/read/the-real-time-volumetric-cloudscapes-of-horizon-zero-dawn), [Unity six-way lighting](https://unity.com/blog/engine-platform/realistic-smoke-with-6-way-lighting-in-vfx-graph), [Skull & Bones smoke](https://realtimevfx.com/t/smoke-lighting-and-texture-re-usability-in-skull-bones/5339), [NVIDIA particle overdraw](https://developer.nvidia.com/gpugems/gpugems3/part-iv-image-effects/chapter-23-high-speed-screen-particles), [Valve responsive smoke](https://www.youtube.com/watch?v=_y9MpNcAitQ). Use for technique comparisons only.
