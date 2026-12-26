# Static cloud sampling

The previous ray march shifted samples per screen pixel to hide bands. Near the horizon this gave adjacent pixels different opacity even at rest. Varying the start and end distances also moved all samples when terrain entered a ray.

Use concentric distance intervals shared by adjacent rays. Clip only the boundary intervals to the layer and opaque depth. The step grows with distance from the nearest possible cloud plane. Above the layer, rays spend less of their path inside it. Reduce interval growth gradually to 52% at five kilometres above the top to preserve distant shapes. This leaves the cost below the cloud base unchanged. Filter the baked field by stride and fade secondary noise once the stride exceeds its features. A moving camera needs no history buffer or reset.

Cloud shadows on the ground and sea sample two representative heights along the sun direction. This keeps the pattern related to the actual sky at low cost. They approximate direct light and do not shadow vehicles or change detection. Avoid grading away distant silhouettes. Check the same ridge and high-altitude views after adjusting either profile.
