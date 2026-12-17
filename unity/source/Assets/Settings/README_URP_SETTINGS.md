# URP 17 settings (create once, commit the assets)

Assets → Create → Rendering → URP Asset (with Universal Renderer), then assign it in
Project Settings → Graphics. `AndroidBuildPipeline` auto-assigns the first URP asset
it finds, but the asset itself must exist in the repo.

Renderer (Universal Renderer Data):
- Rendering Path: Forward+ (mobile high tier) / Forward (low tier quality level)
- Depth Texture: On (SSAO + focus), Opaque Texture: Off (mobile perf)
- Add **Screen Space Ambient Occlusion (SSAO)** renderer feature: Intensity 0.6, Radius 0.35
- Shadow: keep the single sodium/tungsten shadow lights low-res (1024) — most lights cast none

Pipeline asset:
- HDR: On, MSAA: 2x (high) / Disabled (low), Render Scale 0.85–1.0
- Shadow Distance: 35, Cascades: 2, Soft Shadows: On
- Colour Grading via the scene Global Volume (`HV_CamcorderVolumeProfile`): ACES Filmic,
  desaturated monsoon palette, VHS chromatic aberration + film grain driven at runtime
  by `CamcorderController` (static rises inside 15 m of her), exponential fog is set in-scene

Graphics APIs: Vulkan only (set by the build pipeline). Lighting: mixed/baked lightmaps
+ Light Probes + Reflection Probes are placed by `BuildHyperRealChawl`; bake with
`HV_BAKE_LIGHTMAPS=1` on release CI runs.
