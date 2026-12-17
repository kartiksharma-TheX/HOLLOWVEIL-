# Art drop-in folders

- `Environment/Modules/` — the 11 OBJ location modules (gate, lobby/lightwell,
  Floor 2 sealed wing, Floor 4 drums, Floor 5 drying gallery, Floor 7 sealed flats,
  Floor 8 generator/Gangu, stairwell/manual lift, anomalous ninth, boiler, mid-floor
  gallery). `BuildHyperRealChawl` instantiates every `.obj` here with MeshColliders.
  If the folder is empty, a procedural chawl with the same route is built instead.
- `Textures4K/` — 4K PBR families named `<family>_BaseColor/_Normal/_MaskMap/_Height.png`
  (see `tools/generate_pbr_4k.py`). Import: BaseColor = sRGB, Normal = Normal Map type,
  MaskMap = URP MaskMap packing (R Metallic, G AO, B Detail, A Smoothness),
  Android texture compression = ASTC. Drive source: `HOLLOWVEIL_approved_PBR_materials_2K.zip`
  and `HOLLOWVEIL_textured_environment_v1.zip` (regenerate/upscale to the 4K convention).

RED RULE: do not author red albedo/emissive here. Red is hers (sari), the seven diyas,
and sindoor/blood story marks only — `BuildHyperRealChawl` materials obey this; keep it.
