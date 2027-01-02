# Rendering and visual checks

See [visual direction](../VisualStyle.md) and [implementation priorities](../GraphicsRoadmap.md) for future work. This record describes the current implementation.

[WorldRendering](../../Assets/AzureFront/Lab/WorldRendering.cs) applies one URP camera policy to the menu, Sandbox, fleet and fighter. Depth and post-processing stay available when edge smoothing is off. Settings > Display switches Off, FXAA, SMAA Medium (default) or SMAA High immediately. AzureFront.AntiAliasing persists separately from the resolution confirmation. No MSAA or temporal history is required. The camera owns these switches. Atmosphere owns sky inputs, exposure and cloud volumes. PilotVision owns the temporary pilot grade. The cloud pass composites against scene depth before transparent effects.

## Ownership and extension points

WorldRendering lives on each primary camera. Its enable and disable callbacks pair the AA and URP subscriptions. A chart can suspend the Camera while the component still receives settings changes. Only the matching camera calls MapView.PrepareView. Auxiliary cameras can read the resident geometry without driving subdivision. The terrain selector skips identical position and projection scale only after pending upgrades and downgrades drain. Rotation is irrelevant to the current distance test. Revisit this cache if selection becomes directional.

Keep camera policy separate from effect work. Submit transient mesh effects to a specific camera. Use URP renderer features for passes needing scene textures, with explicit RenderGraph inputs, outputs and lifetimes as in CloudFeature. Persistent history would need a per-view owner and invalidation on resize, cuts and scene changes. Avoid retaining graph handles between frames. The PC pipeline already enables HDR, SRP batching and four shadow cascades. Custom terrain and pavement shaders implement their own lighting, so enabling pipeline shadows alone cannot make them receive every shadow.

The current scope is one active world with one primary terrain view. Weather parameters and the skybox are shared across the scene. The departing owner clears its texture bindings only if they have not been replaced. Independent simultaneous weather environments would require per-view shader inputs and volume masks. ChaseCamera uses the selected MapView water renderer and terrain.

## Visibility and shading

Pavement derives face normals from camera-relative positions. Color, depth and normals share the same vertex transformation. Median paint is footprint filtered and distant concrete panel noise fades before it becomes subpixel. The map decoder requests trilinear filtering and up to 4x anisotropy for normal fields. The relief selector keeps both priority candidates during one tile traversal. The first fill and the two replacements per subsequent camera invocation retain the existing distance thresholds and hysteresis.

## Effects

[WorldBillboards](../../Assets/AzureFront/Lab/WorldBillboards.cs) owns the mesh, material and reusable vertex lists for one effect batch. Begin with the active game camera, add world positions with radius, phase and tint, then submit once. Bound the number of quads at construction. The radius expands both the visibility test and draw bounds. The caller advances lifetime and motion regardless of visibility. RocketSmoke retains its 4,096 slots and reserves space for hot cores. Its shader softens intersections using scene depth. Depth conversion handles perspective and orthographic cameras. HudArmament owns the smoke pool from first missile use and releases it with its flare callback. With the chart open, particles age without submitting geometry. GunneryView submits a transient camera-specific mesh only for nonempty visible frames. The session owns CombatAudioBridge independently, so skipping visual work does not suppress audio. No transparent depth sorting across batches, GPU particle simulation or new gameplay forces are included.

## Reproduction

Build with AzureFront.Editor.LabBuild.RenderReview and run Builds/RenderReview/Review.exe -afRenderReview -force-d3d11 -screen-fullscreen 0 -screen-width 1440 -screen-height 900. This separate player defines AF_DIAGNOSTICS. [RenderReview](../../Assets/AzureFront/Lab/RenderReview.cs) drives the normal Straits loader and camera, renders explicitly to a 1440 x 900 target and writes PNGs to Frames next to the executable. Use render target readback for hidden windows. The unsuffixed image is SMAA Medium. Suffixes 0, 1 and 3 mean Off, FXAA and SMAA High. Camera sweeps use Medium. Smoke is a synthetic visibility and intersection fixture at the deck.

## Lighting and materials

Diagnostic poses are confined to [review builds](../Areas/10.md).
- Atmosphere sets the directional light, ambient colors and shared shader inputs. Sky.hlsl provides surface lighting and near shadow sampling for ground receivers. Lit vehicles use URP.
- WeatherProfile owns lighting, haze and cloud inputs. [Map defaults and overrides](../Maps.md#optional-presentation-fields) select a separate MissionGrade. Exposure is bounded to ±1 EV and contrast and saturation to ±30. Unknown grades reset to white and zero adjustments.
- Material finish is independent of pigment. Runway and terrain use near directional shadows. The staged gear view checks visual contact only.
- The opaque depth pass integrates two exponential density layers along the sightline. Transparent smoke samples air separately. Avoid applying the same haze again in opaque materials.

## Combat presentation

- GunneryView sizes tracers by projected depth and vertical field of view with world-space bounds. Splash uses a skirt and a column. Muzzle, direct hit and blast use separate sizes. RocketSmoke retains a single pool. Cold ejection dust, nose jets and first powered exhaust use distinct launch ages. Hidden cameras skip submission while live particles age.
- Only positive damage triggers local debris. FlightLab consumes disclosed BattleEvent data and FighterLab observes the existing damage callback. The first hull strike is stored in body space. ImpactMark searches the skin once when first presented, then parents a closed cosmetic patch to the receiving mesh. The mark survives chart hiding and resets on a new run. All four S-70 outlets use the same zero-health rule. With no hit event, a destroyed hull gets a representative mark. No new replicated fields, simulation entities or colliders. A client lacking past impact positions can reconstruct dead engines but cannot infer a missing historical strike.
## Scope and limits

The [P0 route](../GraphicsRoadmap.md) uses separate ship and aircraft sessions on Fjord. Use `-afFjord -afVehicle af20 -afRouteReview -afEffectsOnly` or substitute `s70` in the diagnostic player. These staged views cannot establish a full sortie, landing contact, long-range horizon matching or GPU performance.

Thin surfaces can clip a damage patch. A static mark cannot follow a detached control surface. Structural breakup and persistent debris are outside the current model.
