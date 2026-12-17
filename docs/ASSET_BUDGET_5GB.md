# HOLLOWVEIL — 5.0–6.0 GB Asset Budget (what the size actually is)

A 5–6 GB game is not one file. Android will not install a monolithic 5 GB APK, and a
browser/Unity build padded with dummy bytes gains nothing. The size that matters is
**real content**: uncompressed source project + compressed delivery packs.

## Delivery budget (target, once real assets are dropped in)

| Content | Uncompressed project | Delivery (ASTC/LZ4HC packs) |
|---|---:|---:|
| 4K PBR families (7 base families × BaseColor/Normal/MaskMap/Height + floor/room variants, 4096²) | ~2.6 GB | ~0.9 GB |
| Baked lightmaps + reflection/light probe data (9 floors, Room 903, gali) | ~0.9 GB | ~0.45 GB |
| Environment meshes (11 OBJ modules, dense kona-kona props, LODs) | ~0.8 GB | ~0.35 GB |
| Locked entity GLB + animation source | ~0.05 GB | ~0.02 GB |
| 7-track spatial audio (rain/building/tape/sari/radio, uncompressed WAV masters → OGG delivery) | ~0.7 GB | ~0.18 GB |
| Scenes, materials, VHS/volume profiles, misc | ~0.15 GB | ~0.08 GB |
| **Total** | **~5.2 GB** | **~2.0 GB installed via base + packs** |

## How to reach it honestly

1. Generate the 4K set: `tools/generate_pbr_4k.py --size 4096` (or restore the Drive
   `HOLLOWVEIL_approved_PBR_materials_2K.zip` + textured environment zips into
   `Assets/Art/`). Add per-floor variant tinting in materials, not duplicate textures,
   where memory matters.
2. Import the 11 OBJ modules into `Assets/Art/Environment/Modules/`.
3. Import the 7-track soundset WAV masters into `Assets/Audio/`.
4. Bake with `HV_BAKE_LIGHTMAPS=1` on a release run (lightmap EXRs are LFS-tracked).
5. Build: base APK/AAB stays small; the four asset packs carry the weight and stream
   per chapter/floor. Verify with the CI artifact listing — never claim a GB figure
   from an unbuilt project.

Generated in this pass instead: all C# gameplay/editor systems, procedural fallback
environment with the full route, URP camcorder volume, CI pipeline, and the texture
generator — so the GBs above become real the moment the Drive art/audio is dropped in.
