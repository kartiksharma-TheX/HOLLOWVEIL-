using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HOLLOWVEIL.EditorTools
{
    // Auto-assembles Chapter 1 from, in order of preference:
    //  1) the 11 real OBJ location modules dropped into Assets/Art/Environment/Modules
    //  2) a procedural Saraswati Chawl blockout with identical route/collision/interaction
    // Either way the same gameplay rig is wired: player, lift, doors, clues, entity, nights.
    public static class BuildHyperRealChawl
    {
        public const string ScenePath = "Assets/Scenes/Chapter1_NinthFloor.unity";
        public const string EntityAssetPath = "Assets/Models/entity_dl/lxh_ghost_final.glb";
        public const string EntityExpectedSha256 = "5de2929de320b1691f0c4293fe3919782f2fd29894cd89ea6d996a38fcf348f6";
        public const string ModulesFolder = "Assets/Art/Environment/Modules";
        public const string TexturesFolder = "Assets/Art/Textures4K";
        public const string SayuriAssetPath = "Assets/Models/Sayuri/Sayuri_dans.fbx";
        public const string SayuriTexturesFolder = "Assets/Models/Sayuri/Textures";
        public const string SayuriMaterialsFolder = "Assets/Models/Sayuri/Materials";
        // The 4K sources are kept for PC; Android imports them downscaled to this size (ASTC 6x6).
        private const int AndroidMaxTextureSize = 2048;

        private static readonly Color WetConcrete = new Color(0.29f, 0.31f, 0.28f); // #4A4E48
        private static readonly Color LimePlaster = new Color(0.86f, 0.83f, 0.75f); // #DCD3C0
        private static readonly Color MonsoonGreen = new Color(0.13f, 0.20f, 0.16f); // #22322A
        private static readonly Color SodiumAmber = new Color(0.79f, 0.54f, 0.23f); // #C98A3A
        // RED RULE: no material made here is red. Red exists only on the entity GLB,
        // the seven diyas, and sindoor/blood decals placed by story beats.

        private static Dictionary<string, Material> _mats;

        [MenuItem("HOLLOWVEIL/Build Hyper-Real Chawl (Chapter 1)")]
        public static void BuildFromMenu()
        {
            string path = BuildSceneForBuild();
            Debug.Log("[HOLLOWVEIL] Scene built: " + path);
        }

        [MenuItem("HOLLOWVEIL/Verify Locked Entity Hash")]
        public static void VerifyEntityMenu()
        {
            string err;
            bool ok = VerifyEntityHash(false, out err);
            Debug.Log(ok ? "[HOLLOWVEIL] Entity hash OK." : "[HOLLOWVEIL] Entity: " + err);
        }

        public static bool VerifyEntityHash(bool releaseBuild, out string error)
        {
            error = "";
            string full = Path.Combine(Application.dataPath, "Models/entity_dl/lxh_ghost_final.glb");
            if (!File.Exists(full))
            {
                error = "Missing locked entity at " + EntityAssetPath +
                        " (Drive file: lxh_ghost_final.glb). Place it there unchanged; do not substitute another model.";
                if (releaseBuild) Debug.LogError("[HOLLOWVEIL] " + error);
                else Debug.LogWarning("[HOLLOWVEIL] " + error);
                return false;
            }
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(full))
            {
                string actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                if (actual != EntityExpectedSha256)
                {
                    error = "Entity SHA-256 mismatch. Expected " + EntityExpectedSha256 + " but file is " + actual +
                            ". The locked Bai Sushumna asset must not be re-sculpted, re-rigged or replaced.";
                    Debug.LogError("[HOLLOWVEIL] " + error);
                    return false;
                }
            }
            return true;
        }

        public static string BuildSceneForBuild()
        {
            string unused;
            VerifyEntityHash(false, out unused);
            ConfigurePbrTextures();
            _mats = BuildMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.028f; // ~25 m monsoon visibility
            RenderSettings.fogColor = new Color(0.10f, 0.13f, 0.12f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.18f, 0.17f);

            var world = new GameObject("SaraswatiChawl_47_Elliott_Road");
            Transform playerSpawn;
            RouteRig rig;
            // The procedural chawl IS the playable route (doors/lift/clues/hiding wired in code).
            // Imported OBJ modules are placed as a dressed reference library beside it until an
            // artist re-dresses their geometry onto this route - they never delete gameplay.
            BuildProceduralChawl(world.transform, out playerSpawn, out rig);
            var moduleLibrary = new GameObject("ImportedModules_Library_NotRoute");
            moduleLibrary.transform.SetParent(world.transform, false);
            moduleLibrary.transform.position = new Vector3(70f, 0f, 70f);
            TryPlaceRealModules(moduleLibrary.transform);
            PrepareModules(moduleLibrary);
            BuildKonaKonaDetail(world.transform);
            CreateAmbientAudio(world.transform);

            CreateLightingAndProbes(world.transform);
            var volume = CreatePostVolume(world.transform);
            var player = CreatePlayer(playerSpawn);
            var entity = CreateEntity(world.transform, rig.patrolPoints);
            WireGameplay(player, entity, rig, volume);

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            return ScenePath;
        }

        // ---------- Materials: real 4K PBR if present, procedural fallback otherwise ----------
        private static Dictionary<string, Material> BuildMaterials()
        {
            var mats = new Dictionary<string, Material>();
            // walls
            mats["plaster"] = MakeMaterial("HV_LimePlaster", "lime_plaster", LimePlaster, 0.92f, 0f, 2.0f);
            mats["limewash"] = MakeMaterial("HV_LimeWash", "lime_wash", Color.white, 0.9f, 0f, 2.0f);
            mats["stained"] = MakeMaterial("HV_StainedPlaster", "stained_plaster", Color.white, 0.92f, 0f, 2.5f);
            mats["roughplaster"] = MakeMaterial("HV_RoughPlaster", "rough_plaster", Color.white, 0.95f, 0f, 2.0f);
            mats["greyplaster"] = MakeMaterial("HV_GreyPlaster", "grey_plaster", Color.white, 0.9f, 0f, 2.5f);
            mats["cracked"] = MakeMaterial("HV_CrackedWall", "cracked_wall", Color.white, 0.95f, 0f, 3.0f);
            mats["concwall"] = MakeMaterial("HV_ConcreteWall", "concrete_wall", Color.white, 0.9f, 0f, 3.0f);
            // floors / ground (monsoon: wetter than the dry scan, so gloss is boosted)
            mats["concrete"] = MakeMaterial("HV_WetConcrete", "damp_concrete", WetConcrete, 0.88f, 0f, 2.5f, null, 1.25f);
            mats["wornconcrete"] = MakeMaterial("HV_WornConcrete", "worn_concrete", Color.white, 0.9f, 0f, 2.5f);
            mats["moss"] = MakeMaterial("HV_MonsoonMoss", "moss_concrete", MonsoonGreen, 0.95f, 0f, 2.5f, null, 1.1f);
            mats["dirt"] = MakeMaterial("HV_GaliDirt", "gali_dirt", Color.white, 0.95f, 0f, 2.5f);
            mats["asphalt"] = MakeMaterial("HV_WetAsphalt", "wet_asphalt", new Color(0.16f, 0.17f, 0.16f), 0.65f, 0f, 3.0f, null, 1.3f);
            mats["tiles"] = MakeMaterial("HV_FloorTiles", "floor_tiles", Color.white, 0.6f, 0f, 1.5f, null, 1.1f);
            mats["greytiles"] = MakeMaterial("HV_GreyTiles", "grey_tiles", Color.white, 0.6f, 0f, 1.5f);
            // metal
            mats["iron"] = MakeMaterial("HV_RustedIron", "rusted_iron", new Color(0.20f, 0.19f, 0.18f), 0.55f, 0.65f, 1.5f);
            mats["rust"] = MakeMaterial("HV_RustCoarse", "rust_coarse", Color.white, 0.8f, 0.6f, 1.5f);
            mats["corrugated"] = MakeMaterial("HV_CorrugatedIron", "corrugated_iron", Color.white, 0.6f, 0.8f, 1.5f);
            mats["plate"] = MakeMaterial("HV_MetalPlate", "metal_plate", Color.white, 0.45f, 0.9f, 1.5f);
            mats["paintedmetal"] = MakeMaterial("HV_PaintedMetal", "painted_metal", Color.white, 0.6f, 0.5f, 1.5f);
            mats["pipe"] = MakeMaterial("HV_PipeIron", "rust_coarse", Color.white, 0.8f, 0.6f, 1.5f, new Vector2(0.5f, 3.2f));
            // wood
            mats["teak"] = MakeMaterial("HV_TeakDoor", "teakwood", new Color(0.32f, 0.22f, 0.14f), 0.72f, 0f, 1.2f);
            mats["peelingwood"] = MakeMaterial("HV_PeelingPaintWood", "peeling_paint_wood", Color.white, 0.8f, 0f, 1.5f);
            mats["planks"] = MakeMaterial("HV_OldPlanks", "old_planks", Color.white, 0.85f, 0f, 1.5f);
            mats["darkwood"] = MakeMaterial("HV_DarkWood", "dark_wood", Color.white, 0.7f, 0f, 1.2f);
            // cloth / leather / brass
            mats["cot"] = MakeMaterial("HV_CotCloth", "cotton", new Color(0.62f, 0.60f, 0.54f), 0.95f, 0f, 0.6f);
            mats["leather"] = MakeMaterial("HV_Leather", "leather", Color.white, 0.6f, 0f, 0.8f);
            mats["brass"] = MakeMaterial("HV_Brass", "brass_lift_panel", new Color(0.55f, 0.42f, 0.20f), 0.35f, 0.85f, 1.0f);
            mats["puddle"] = MakeMaterial("HV_WetPuddle", "damp_concrete", new Color(0.10f, 0.12f, 0.11f), 0.12f, 0f, 2.5f);
            mats["glass"] = MakeEmissive("HV_SodiumGlass", SodiumAmber);
            return mats;
        }

        private static Material MakeMaterial(string name, string textureFamily, Color tint, float roughness, float metallic = 0f,
                                              float tileMeters = 2f, Vector2? uvScale = null, float gloss = 1f)
        {
            string path = "Assets/Art/Materials/" + name + ".mat";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Art/Materials"));
            // Always rebuild: a material created by an earlier run (without textures) must pick up the 4K set.
            AssetDatabase.DeleteAsset(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 1f - roughness); // URP Lit
            mat.SetFloat("_Roughness", roughness);       // harmless Standard fallback
            mat.SetFloat("_Metallic", metallic);

            // 4K PBR convention written by tools/ci/fetch_pbr_library.py (Poly Haven CC0) and
            // tools/generate_pbr_4k.py (procedural brass):
            // <family>_BaseColor.jpg|png, <family>_Normal.jpg|png, <family>_MaskMap.png
            var baseMap = LoadPbrTexture(textureFamily + "_BaseColor");
            var normal = LoadPbrTexture(textureFamily + "_Normal");
            var mask = LoadPbrTexture(textureFamily + "_MaskMap");
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetColor("_BaseColor", tint); // tint multiplies the scan; keeps the monsoon palette
                mat.SetTextureScale("_BaseMap", uvScale ?? new Vector2(1f / tileMeters, 1f / tileMeters));
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_BumpScale", 1f);
                }
                if (mask != null && name != "HV_WetPuddle")
                {
                    mat.SetTexture("_MetallicGlossMap", mask);
                    mat.SetTexture("_OcclusionMap", mask);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.SetFloat("_Metallic", 1f);          // map R drives metallic (0 for non-metals)
                    mat.SetFloat("_Smoothness", gloss);     // map A (1 - roughness) drives smoothness
                    mat.SetFloat("_OcclusionStrength", 1f);
                }
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Texture2D LoadPbrTexture(string name)
        {
            if (Environment.GetEnvironmentVariable("HV_APPROVED_PBR_ASSETS") != "1") return null;
            foreach (var ext in new[] { ".jpg", ".png" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/" + name + ext);
                if (t != null) return t;
            }
            return null;
        }

        private static Material MakeEmissive(string name, Color color)
        {
            string path = "Assets/Art/Materials/" + name + ".mat";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Art/Materials"));
            AssetDatabase.DeleteAsset(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 3f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // Import settings for the 4K library: normal maps as normal maps, mask maps linear, and a
        // 2K cap on Android (the same 4K sources, downscaled at import so a phone can hold them).
        private static void ConfigurePbrTextures()
        {
            if (Environment.GetEnvironmentVariable("HV_APPROVED_PBR_ASSETS") != "1")
            {
                Debug.Log("[HOLLOWVEIL] PBR texture import is disabled until each external material is previewed and approved.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(TexturesFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                bool dirty = false;
                if (file.EndsWith("_Normal", StringComparison.OrdinalIgnoreCase) && ti.textureType != TextureImporterType.NormalMap)
                { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (file.EndsWith("_MaskMap", StringComparison.OrdinalIgnoreCase) && ti.sRGBTexture)
                { ti.sRGBTexture = false; dirty = true; }
                var android = ti.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.maxTextureSize != AndroidMaxTextureSize)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = AndroidMaxTextureSize;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(android);
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
        }

        // Planar world-space UVs in metres, so every surface gets the same texel density with the 4K
        // scans, plus a second UV set for lightmap baking. Triangles are unshared because each face
        // needs its own projection axis.
        private static void AssignPlanarWorldUVs(Mesh mesh, Matrix4x4 localToWorld)
        {
            var tris = mesh.triangles;
            var v = mesh.vertices;
            var n = mesh.normals;
            var verts = new List<Vector3>(tris.Length);
            var norms = new List<Vector3>(tris.Length);
            var uvs = new List<Vector2>(tris.Length);
            var outTris = new int[tris.Length];
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = localToWorld.MultiplyPoint3x4(v[tris[t]]);
                Vector3 b = localToWorld.MultiplyPoint3x4(v[tris[t + 1]]);
                Vector3 c = localToWorld.MultiplyPoint3x4(v[tris[t + 2]]);
                Vector3 fn = Vector3.Cross(b - a, c - a);
                Vector3 an = new Vector3(Mathf.Abs(fn.x), Mathf.Abs(fn.y), Mathf.Abs(fn.z));
                for (int k = 0; k < 3; k++)
                {
                    int idx = tris[t + k];
                    Vector3 p = localToWorld.MultiplyPoint3x4(v[idx]);
                    Vector2 uv = (an.y >= an.x && an.y >= an.z) ? new Vector2(p.x, p.z)
                              : (an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                    verts.Add(v[idx]);
                    norms.Add(n[idx]);
                    uvs.Add(uv);
                    outTris[t + k] = verts.Count - 1;
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            try { Unwrapping.GenerateSecondaryUVSet(mesh); }
            catch (Exception e) { Debug.LogWarning("[HOLLOWVEIL] UV2 generation skipped for " + mesh.name + ": " + e.Message); }
        }

        // The imported OBJ modules carry flat palette materials and 0-1 UVs. Swap in the 4K PBR set by
        // material name and give every face world-space UVs.
        private static readonly Dictionary<string, string> ModuleMaterialMap = new Dictionary<string, string>
        {
            { "lime_plaster", "plaster" }, { "wet_concrete", "concrete" }, { "monsoon_moss", "moss" },
            { "rusted_iron", "iron" }, { "teakwood", "teak" }, { "brass", "brass" }, { "wet_asphalt", "asphalt" },
            { "sodium_glass", "glass" }, { "cotton_white", "cot" }, { "cotton_neutral", "cot" },
        };

        private static void PrepareModules(GameObject root)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name + "_worlduv";
                AssignPlanarWorldUVs(mesh, mf.transform.localToWorldMatrix);
                mf.sharedMesh = mesh;
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    string key = src.name;
                    int space = key.IndexOf(' ');
                    if (space > 0) key = key.Substring(0, space);
                    if (ModuleMaterialMap.TryGetValue(key, out var target) && _mats.TryGetValue(target, out var m)) mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        // ---------- Real OBJ modules ----------
        private static bool TryPlaceRealModules(Transform parent)
        {
            string dir = Path.Combine(Application.dataPath, "Art/Environment/Modules");
            if (!Directory.Exists(dir)) return false;
            string[] files = Directory.GetFiles(dir, "*.obj");
            if (files.Length == 0) return false;
            AssetDatabase.Refresh();
            int placed = 0;
            float x = 0f;
            foreach (var file in files)
            {
                string rel = ModulesFolder + "/" + Path.GetFileName(file);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rel);
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.transform.position = new Vector3(x, 0f, 0f);
                x += 16f;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.GetComponent<Collider>() == null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
                placed++;
            }
            Debug.Log("[HOLLOWVEIL] Placed " + placed + " real OBJ modules (layout pass still required in editor).");
            return placed > 0;
        }

        private struct RouteRig
        {
            public Transform gate;
            public Transform register;
            public Transform room903;
            public Transform ganguRoom;
            public LiftController lift;
            public Transform[] patrolPoints;
            public GameObject[] night2, night3, night4, night5;
        }

        private static void BuildRouteRigOnly(Transform parent, out Transform spawn, out RouteRig rig)
        {
            // Real-module path: gameplay anchors are placed in the lobby volume; artists may
            // re-dress them onto the imported meshes without touching code.
            rig = new RouteRig();
            rig.gate = MakeAnchor(parent, "Anchor_Gate", new Vector3(0f, 1f, -6f));
            rig.register = MakeAnchor(parent, "Anchor_Register", new Vector3(0f, 1f, 0f));
            rig.room903 = MakeAnchor(parent, "Anchor_Room903", new Vector3(0f, 27f, 8f));
            rig.ganguRoom = MakeAnchor(parent, "Anchor_GanguRoom", new Vector3(8f, 24f, 0f));
            rig.patrolPoints = new[]
            {
                MakeAnchor(parent, "WP_Floor8_A", new Vector3(-8f, 24f, -6f)),
                MakeAnchor(parent, "WP_Floor8_B", new Vector3(8f, 24f, 6f)),
                MakeAnchor(parent, "WP_Ninth_A", new Vector3(-8f, 27f, 10f)),
                MakeAnchor(parent, "WP_Ninth_B", new Vector3(8f, 27f, 10f))
            };
            spawn = MakeAnchor(parent, "Spawn_AutoCorner", new Vector3(0f, 1.1f, -16f));
        }

        // ---------- Procedural chawl: one lightwell, ring galleries, stair, lift, Room 903 ----------
        private static void BuildProceduralChawl(Transform parent, out Transform spawn, out RouteRig rig)
        {
            const float floorH = 3.2f;
            const float halfX = 10f, halfZ = 8f;

            // Elliott Road gali + gate approach
            Box(parent, "Gali_WetAsphalt", new Vector3(0, -0.05f, -22f), new Vector3(8f, 0.1f, 22f), _mats["asphalt"], true);
            Box(parent, "Gate_Portal_L", new Vector3(-3.4f, 2.2f, -11f), new Vector3(0.6f, 4.4f, 0.6f), _mats["concwall"], true);
            Box(parent, "Gate_Portal_R", new Vector3(3.4f, 2.2f, -11f), new Vector3(0.6f, 4.4f, 0.6f), _mats["concwall"], true);
            Box(parent, "Gate_Lintel_SignBoard", new Vector3(0, 4.5f, -11f), new Vector3(7.4f, 0.9f, 0.5f), _mats["limewash"], false);
            var gateDoor = CreateDoor(parent, "ChawlGate", new Vector3(-1.7f, 0f, -11f), false, "");

            // Lobby: watchman booth, register desk, Room 903 key hook, lift, stair foot
            Box(parent, "Lobby_Floor", new Vector3(0, -0.05f, 0), new Vector3(22f, 0.1f, 18f), _mats["tiles"], true);
            Box(parent, "Watchman_Booth", new Vector3(-8.5f, 1.3f, -6.5f), new Vector3(2.6f, 2.6f, 2.2f), _mats["teak"], true);
            var registerDesk = Box(parent, "Register_Desk", new Vector3(-6.2f, 0.55f, -4.6f), new Vector3(1.8f, 1.1f, 0.8f), _mats["darkwood"], true);
            var register = registerDesk.AddComponent<ExaminableProp>();
            register.title = "Watchman's Register - Saraswati Chawl";
            register.body = "87 names. Family column filled in a clerk's hand.\nThe ninth-floor column is blank - but the paper is newer than the page.\n\nLast line, still wet: N. KALE - 47 Elliott Road - 3:47 AM.";
            register.clueId = "clue_register";
            register.ConfigureInteraction("Examine: Watchman's Register", "examined_register", "");

            var keyObj = Box(parent, "KeyHook_903", new Vector3(-5.2f, 1.5f, -5.3f), new Vector3(0.18f, 0.18f, 0.06f), _mats["brass"], false);
            var key = keyObj.AddComponent<KeyInteractable>();
            key.keyName = "Room 903 key (warm)";
            key.ConfigureInteraction("Take: Room 903 key", "has_903_key", "");

            var slipObj = Box(parent, "MissingSlip_Board", new Vector3(-7.4f, 1.6f, -5.35f), new Vector3(0.5f, 0.65f, 0.04f), _mats["limewash"], false);
            var slip = slipObj.AddComponent<ExaminableProp>();
            slip.title = "Missing-Person Slip - MARC / 903";
            slip.body = "Savitri Kulkarni, Room 903. Missing since 7 June 1993.\nComplaint closed the same week. Complainant's name inked out.\n\nA second hand has written underneath: SHE IS STILL ON THE STAIRS.";
            slip.clueId = "clue_missing_slip";
            slip.ConfigureInteraction("Examine: missing-person slip", "", "");

            // Ring galleries floors 1-8 + impossible 9th floor slab above
            for (int f = 0; f <= 8; f++)
            {
                float y = f * floorH;
                string fn = f == 8 ? "Floor9_IMPOSSIBLE" : "Floor" + (f + 1);
                Box(parent, fn + "_Gallery_N", new Vector3(0, y - 0.06f, halfZ), new Vector3(halfX * 2f, 0.12f, 2.2f), f == 8 ? _mats["moss"] : _mats["concrete"], true);
                Box(parent, fn + "_Gallery_S", new Vector3(0, y - 0.06f, -halfZ), new Vector3(halfX * 2f, 0.12f, 2.2f), _mats["concrete"], true);
                Box(parent, fn + "_Gallery_E", new Vector3(halfX, y - 0.06f, 0), new Vector3(2.2f, 0.12f, halfZ * 2f), _mats["concrete"], true);
                Box(parent, fn + "_Gallery_W", new Vector3(-halfX, y - 0.06f, 0), new Vector3(2.2f, 0.12f, halfZ * 2f), _mats["concrete"], true);
                Box(parent, fn + "_OuterWall_N", new Vector3(0, y + 1.6f, halfZ + 1.1f), new Vector3(halfX * 2f, 3.2f, 0.25f), _mats[f == 8 ? "moss" : "stained"], true);
                Box(parent, fn + "_OuterWall_S", new Vector3(0, y + 1.6f, -halfZ - 1.1f), new Vector3(halfX * 2f, 3.2f, 0.25f), _mats[f == 8 ? "moss" : "stained"], true);
                // Tenement doors: present, shut, sealed by script state. Only story doors open.
                for (int d = -3; d <= 3; d++)
                {
                    if (d == 0) continue;
                    var door = Box(parent, fn + "_FlatDoor_" + d, new Vector3(d * 2.6f, y + 1.05f, halfZ + 0.95f), new Vector3(0.95f, 2.1f, 0.09f), _mats["peelingwood"], true);
                    var flatDoor = door.AddComponent<InteractableDoor>();
                    flatDoor.locked = true;
                    flatDoor.audioSource = AddAudio(door, null, false, 0.8f);
                    flatDoor.creakClip = LoadClip("door_creak");
                    flatDoor.latchRattleClip = LoadClip("latch_rattle");
                }
                // Railing toward the lightwell
                Box(parent, fn + "_Railing_N", new Vector3(0, y + 0.55f, halfZ - 1.1f), new Vector3(halfX * 2f, 0.08f, 0.08f), _mats["iron"], false);
            }

            // Stairwell switchbacks (visual + walkable ramps of steps)
            for (int f = 0; f < 8; f++)
            {
                float y0 = f * floorH;
                for (int s = 0; s < 10; s++)
                    Box(parent, "Stair_F" + (f + 1) + "_" + s, new Vector3(-12.6f, y0 + 0.16f * s + 0.08f, -6f + s * 0.62f), new Vector3(2.2f, 0.16f, 0.66f), _mats["wornconcrete"], true);
                for (int s = 0; s < 10; s++)
                    Box(parent, "StairR_F" + (f + 1) + "_" + s, new Vector3(-12.6f, y0 + 1.6f + 0.16f * s + 0.08f, 0.2f - s * 0.62f), new Vector3(2.2f, 0.16f, 0.66f), _mats["wornconcrete"], true);
            }

            // Floor set dressing: drums (F4), drying saris + hiding (F5), generator + Gangu (F8)
            Box(parent, "F4_WaterDrum_A", new Vector3(6f, 4 * floorH + 0.5f, 6.8f), new Vector3(0.9f, 1f, 0.9f), _mats["rust"], true);
            Box(parent, "F4_WaterDrum_B", new Vector3(7.2f, 4 * floorH + 0.5f, 6.8f), new Vector3(0.9f, 1f, 0.9f), _mats["rust"], true);
            var sariLine = Box(parent, "F5_DryingLine_Saris_NEUTRAL", new Vector3(0, 5 * floorH + 2.0f, 6.9f), new Vector3(7f, 1.4f, 0.05f), _mats["cot"], false);
            var hide = new GameObject("Hiding_BehindSaris_F5");
            hide.transform.SetParent(parent, false);
            hide.transform.position = new Vector3(0, 5 * floorH + 0.2f, 7.6f);
            var hideSpot = hide.AddComponent<HidingSpot>();
            hideSpot.spotName = "behind the wet saris";
            var hideCol = hide.AddComponent<BoxCollider>(); hideCol.isTrigger = true; hideCol.size = new Vector3(1.4f, 2f, 1.4f);

            Box(parent, "F8_Generator", new Vector3(6.5f, 7 * floorH + 0.5f, -6.5f), new Vector3(2.2f, 1f, 1.1f), _mats["paintedmetal"], true);
            Box(parent, "F8_Gangu_Cot", new Vector3(8.6f, 7 * floorH + 0.35f, -4f), new Vector3(1f, 0.5f, 2.2f), _mats["cot"], true);
            var radioObj = Box(parent, "F8_Gangu_Radio", new Vector3(8.4f, 7 * floorH + 0.85f, -4f), new Vector3(0.55f, 0.35f, 0.25f), _mats["darkwood"], false);
            var radio = radioObj.AddComponent<RadioInteractable>();
            radio.audioSource = AddAudio(radioObj, LoadClip("radio_ghazal"), true, 0.55f);
            radio.staticClip = LoadClip("radio_static");
            radio.ghazalClip = LoadClip("radio_ghazal");
            var tapObj = Box(parent, "F4_BrassTap_Interactive", new Vector3(5.2f, 4 * floorH + 0.95f, 8.75f), new Vector3(0.2f, 0.32f, 0.14f), _mats["brass"], false);
            var tap = tapObj.AddComponent<WaterTapInteractable>();
            tap.audioSource = AddAudio(tapObj, LoadClip("tap_drip"), false, 0.7f);
            tap.dripClip = LoadClip("tap_drip");

            var notebookObj = Box(parent, "F8_Notebook_Trunk", new Vector3(7.6f, 7 * floorH + 0.45f, -5.2f), new Vector3(0.6f, 0.18f, 0.45f), _mats["darkwood"], false);
            var notebook = notebookObj.AddComponent<ExaminableProp>();
            notebook.title = "Vasant Kale - Notebook, 1993";
            notebook.body = "Bai Sushumna Parab. The shrine stones are in the foundation fill.\nSavitri Kulkarni - Room 903 - my granddaughter's house now.\n\nWhen the last of my line is taken from me, I will come back for every daughter of this ground.\n\nHer name is the only key that is not made of brass.";
            notebook.clueId = "clue_notebook";
            notebook.ConfigureInteraction("Examine: Vasant Kale's notebook", "", "");

            // Room 903 on the impossible floor
            float y9 = 8 * floorH;
            Box(parent, "Room903_Floor", new Vector3(0, y9 - 0.05f, 12.5f), new Vector3(8f, 0.1f, 6f), _mats["wornconcrete"], true);
            Box(parent, "Room903_BackWall", new Vector3(0, y9 + 1.6f, 15.4f), new Vector3(8f, 3.2f, 0.25f), _mats["limewash"], true);
            Box(parent, "Room903_SewingMachine", new Vector3(-2.4f, y9 + 0.55f, 13.8f), new Vector3(1.1f, 1.1f, 0.6f), _mats["iron"], true);
            Box(parent, "Room903_PhotoShelf", new Vector3(2.2f, y9 + 1.1f, 15.1f), new Vector3(1.6f, 0.08f, 0.4f), _mats["darkwood"], false);
            var roomDoor = CreateDoor(parent, "Room903_Door", new Vector3(0f, y9, 10.2f), true, "");
            var roomDoorScript = roomDoor.GetComponent<InteractableDoor>();
            roomDoorScript.unlockFlag = "has_903_key";

            for (int i = 0; i < 7; i++)
            {
                var diya = Box(parent, "Diya_" + (i + 1), new Vector3(-2.4f + i * 0.65f, y9 + 1.22f, 15.05f), new Vector3(0.22f, 0.12f, 0.22f), _mats["brass"], false);
                var d = diya.AddComponent<DiyaInteractable>();
                d.diyaIndex = i + 1;
            }

            // Lift shaft + cab beside the stair
            Box(parent, "LiftShaft", new Vector3(-8.6f, 12f, 3.8f), new Vector3(2.4f, 27f, 2.4f), _mats["rust"], false);
            rig.lift = CreateLift(parent, floorH);

            // Anchors, waypoints, night-only dressing
            rig.gate = MakeAnchor(parent, "Anchor_Gate", new Vector3(0f, 1f, -11f));
            rig.register = MakeAnchor(parent, "Anchor_Register", new Vector3(-6.2f, 1f, -4.6f));
            rig.room903 = MakeAnchor(parent, "Anchor_Room903", new Vector3(0f, y9 + 1f, 12.5f));
            rig.ganguRoom = MakeAnchor(parent, "Anchor_GanguRoom", new Vector3(8.4f, 7 * floorH + 1f, -4.6f));
            rig.patrolPoints = new[]
            {
                MakeAnchor(parent, "WP_Floor8_A", new Vector3(-8f, 7 * floorH + 0.2f, -6f)),
                MakeAnchor(parent, "WP_Floor8_B", new Vector3(8f, 7 * floorH + 0.2f, 6f)),
                MakeAnchor(parent, "WP_Ninth_A", new Vector3(-7f, y9 + 0.2f, 12f)),
                MakeAnchor(parent, "WP_Ninth_B", new Vector3(7f, y9 + 0.2f, 12f)),
                MakeAnchor(parent, "WP_StairMid", new Vector3(-10f, 4 * floorH + 0.2f, 0f))
            };

            var crow = Box(parent, "Night1_DeadCrow", new Vector3(-11.8f, 0.25f, 1.5f), new Vector3(0.4f, 0.12f, 0.25f), _mats["moss"], false);
            rig.night2 = new[] { sariLine }; // dressing reused; real variants toggled by flag
            rig.night3 = new GameObject[0];
            rig.night4 = new GameObject[0];
            var choiceFile = Box(parent, "Night5_Choice_FILE_Tape", new Vector3(1.6f, y9 + 0.7f, 13.6f), new Vector3(0.5f, 0.35f, 0.4f), _mats["iron"], false);
            var cf = choiceFile.AddComponent<EndingChoiceInteractable>(); cf.endingId = "FILE"; cf.choiceLabel = "Hand over the tape";
            var choiceName = Box(parent, "Night5_Choice_WITNESS_Name", new Vector3(2.6f, y9 + 0.7f, 13.6f), new Vector3(0.5f, 0.35f, 0.4f), _mats["plaster"], false);
            var cn = choiceName.AddComponent<EndingChoiceInteractable>(); cn.endingId = "WITNESS"; cn.choiceLabel = "Speak her name: Bai Sushumna Parab";
            rig.night5 = new[] { choiceFile, choiceName };

            spawn = MakeAnchor(parent, "Spawn_AutoCorner", new Vector3(0f, 1.1f, -30f));
            spawn.rotation = Quaternion.LookRotation(Vector3.forward);
            gateDoor.name = "ChawlGate_Interactive";
        }

        private static GameObject CreateDoor(Transform parent, string name, Vector3 hingePos, bool locked, string unlockFlag)
        {
            var pivot = new GameObject(name + "_Hinge");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = hingePos;
            var leaf = Box(pivot.transform, name + "_Leaf", new Vector3(0.55f, 1.05f, 0f), new Vector3(1.1f, 2.1f, 0.08f), _mats["teak"], true);
            var door = pivot.AddComponent<InteractableDoor>();
            door.hingePivot = pivot.transform;
            door.locked = locked;
            door.unlockFlag = unlockFlag ?? "";
            door.ConfigureInteraction("Open door", "", "");
            door.audioSource = AddAudio(pivot, null, false, 0.85f);
            door.creakClip = LoadClip("door_creak");
            door.latchRattleClip = LoadClip("latch_rattle");
            var col = pivot.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0.55f, 1.05f, 0f); col.size = new Vector3(1.4f, 2.2f, 0.7f);
            return pivot;
        }

        private static LiftController CreateLift(Transform parent, float floorH)
        {
            var root = new GameObject("Lift_1962_JohnsonSlater");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-8.6f, 0f, 3.8f);
            var cab = Box(root.transform, "LiftCab", new Vector3(0, 1.1f, 0), new Vector3(1.9f, 2.2f, 1.9f), _mats["plate"], false);
            var gateL = Box(root.transform, "LiftGate_L", new Vector3(-0.3f, 1.1f, 1.0f), new Vector3(0.55f, 2.1f, 0.06f), _mats["iron"], false);
            var gateR = Box(root.transform, "LiftGate_R", new Vector3(0.3f, 1.1f, 1.0f), new Vector3(0.55f, 2.1f, 0.06f), _mats["iron"], false);
            var panel = Box(root.transform, "LiftPanel_Brass_1to8_Scratched9", new Vector3(0.75f, 1.25f, 0.92f), new Vector3(0.28f, 0.7f, 0.05f), _mats["brass"], false);
            var ninthGlow = Box(root.transform, "LiftPanel_NinthScratchedGlow", new Vector3(0.75f, 1.62f, 0.96f), new Vector3(0.20f, 0.05f, 0.02f), _mats["brass"], false);
            var lift = panel.AddComponent<LiftController>();
            lift.ninthButtonGlow = ninthGlow.GetComponent<Renderer>();
            lift.cab = cab.transform;
            lift.gateLeft = gateL.transform;
            lift.gateRight = gateR.transform;
            lift.floorHeight = floorH;
            var col = panel.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(0.7f, 1.1f, 0.7f);
            var lightGo = new GameObject("LiftCabLight");
            lightGo.transform.SetParent(cab.transform, false);
            lightGo.transform.localPosition = new Vector3(0, 1f, 0);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.intensity = 1.2f; l.range = 4f; l.color = new Color(1f, 0.82f, 0.58f);
            lift.cabLight = l;
            lift.audioSource = AddAudio(panel, null, false, 0.8f);
            lift.gateClip = LoadClip("lift_gate");
            lift.travelClip = LoadClip("lift_travel");
            lift.bellClip = LoadClip("lift_bell");
            return lift;
        }

        private static AudioClip LoadClip(string clipName)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + clipName + ".wav");
            if (clip == null) clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + clipName + ".ogg");
            return clip;
        }

        private static AudioSource AddAudio(GameObject go, AudioClip clip, bool loop, float volume)
        {
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.volume = volume;
            src.playOnAwake = loop && clip != null;
            src.spatialBlend = 1f;
            return src;
        }

        private static void CreateAmbientAudio(Transform parent)
        {
            var rain = new GameObject("Audio_Rain_Lightwell");
            rain.transform.SetParent(parent, false);
            rain.transform.position = new Vector3(0, 12f, 0);
            var rs = AddAudio(rain, LoadClip("rain_loop"), true, 0.5f);
            rs.spatialBlend = 0.35f;
            var building = new GameObject("Audio_Building_Hum");
            building.transform.SetParent(parent, false);
            building.transform.position = new Vector3(0, 6f, 0);
            var bs = AddAudio(building, LoadClip("building_loop"), true, 0.32f);
            bs.spatialBlend = 0.5f;
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 pos, float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        // "Map ka kona kona": pipes, conduits, fuse boxes, puddles, small domestic props,
        // extra clotheslines and lightwell shafts - placed on every floor, not just dressed sets.
        private static void BuildKonaKonaDetail(Transform parent)
        {
            const float floorH = 3.2f;
            var detail = new GameObject("KonaKona_Detail");
            detail.transform.SetParent(parent, false);
            for (int f = 0; f <= 8; f++)
            {
                float y = f * floorH;
                string fn = "F" + (f + 1);
                Cylinder(detail.transform, fn + "_PVC_Pipe_NW", new Vector3(-9.6f, y + 1.6f, 8.4f), 0.07f, 3.2f, _mats["pipe"]);
                Cylinder(detail.transform, fn + "_IronPipe_SE", new Vector3(9.6f, y + 1.6f, -8.4f), 0.09f, 3.2f, _mats["pipe"]);
                Box(detail.transform, fn + "_CeilingConduit_N", new Vector3(0, y + 3.0f, 8.5f), new Vector3(18f, 0.07f, 0.11f), _mats["rust"], false);
                Box(detail.transform, fn + "_CeilingConduit_S", new Vector3(0, y + 3.0f, -8.5f), new Vector3(18f, 0.07f, 0.11f), _mats["rust"], false);
                Box(detail.transform, fn + "_FuseBox", new Vector3(8.6f, y + 1.7f, 8.92f), new Vector3(0.5f, 0.72f, 0.13f), _mats["paintedmetal"], false);
                Box(detail.transform, fn + "_Puddle_A", new Vector3(-4f + (f % 3) * 2.5f, y + 0.085f, 7.2f), new Vector3(2.3f, 0.018f, 1.35f), _mats["puddle"], false);
                Box(detail.transform, fn + "_Puddle_B", new Vector3(5f - (f % 4), y + 0.085f, -7.2f), new Vector3(1.7f, 0.018f, 1.1f), _mats["puddle"], false);
                // enamelware + brass lota left by a tap on alternating floors
                if (f % 2 == 0)
                {
                    Cylinder(detail.transform, fn + "_EnamelMug", new Vector3(6.9f, y + 0.16f, 8.2f), 0.09f, 0.16f, _mats["cot"]);
                    var lota = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    lota.name = fn + "_BrassLota";
                    lota.transform.SetParent(detail.transform, false);
                    lota.transform.position = new Vector3(7.25f, y + 0.14f, 8.2f);
                    lota.transform.localScale = new Vector3(0.24f, 0.22f, 0.24f);
                    var lr = lota.GetComponent<Renderer>(); if (lr != null) lr.sharedMaterial = _mats["brass"];
                    var lc = lota.GetComponent<Collider>(); if (lc != null) UnityEngine.Object.DestroyImmediate(lc);
                }
                // clotheslines across the lightwell on mid floors (all cloth neutral - no red cloth)
                if (f >= 2 && f <= 6)
                {
                    Box(detail.transform, fn + "_Clothesline_Lightwell", new Vector3(0, y + 2.35f, 0), new Vector3(15f, 0.03f, 0.03f), _mats["iron"], false);
                    for (int s = -2; s <= 2; s++)
                        Box(detail.transform, fn + "_HangingCloth_" + (s + 3), new Vector3(s * 2.6f, y + 1.75f, 0), new Vector3(1.15f, 1.25f, 0.035f), _mats["cot"], false);
                }
            }
            // Volumetric-style light shafts: additive unlit cards falling through the lightwell
            var shaftMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            shaftMat.SetColor("_BaseColor", new Color(SodiumAmber.r, SodiumAmber.g, SodiumAmber.b, 0.055f));
            shaftMat.SetFloat("_Surface", 1f);
            shaftMat.SetFloat("_Blend", 0f);
            shaftMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            shaftMat.renderQueue = 3000;
            for (int i = 0; i < 3; i++)
            {
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Plane);
                shaft.name = "LightShaftCard_Lightwell_" + (i + 1);
                shaft.transform.SetParent(detail.transform, false);
                shaft.transform.position = new Vector3(-5f + i * 5f, 14f, 0);
                shaft.transform.rotation = Quaternion.Euler(24f, 0f, 12f);
                shaft.transform.localScale = new Vector3(0.55f, 2.8f, 1f);
                var sr = shaft.GetComponent<Renderer>(); if (sr != null) { sr.sharedMaterial = shaftMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                var sc = shaft.GetComponent<Collider>(); if (sc != null) UnityEngine.Object.DestroyImmediate(sc);
            }
        }

        private static void CreateLightingAndProbes(Transform parent)
        {
            var sodium = new GameObject("SodiumStreetLight_GrillSpill");
            sodium.transform.SetParent(parent, false);
            sodium.transform.position = new Vector3(0, 5f, -18f);
            var sl = sodium.AddComponent<Light>();
            sl.type = LightType.Point; sl.color = SodiumAmber; sl.intensity = 30f; sl.range = 26f;
            sl.shadows = LightShadows.Soft;

            // One bulb per major room: the only working lights in the chawl are scarce.
            Vector3[] bulbSpots =
            {
                new Vector3(-6.2f, 2.6f, -4.6f), new Vector3(0, 2.6f, 0), new Vector3(8.4f, 7 * 3.2f + 2.6f, -4.6f),
                new Vector3(0, 8 * 3.2f + 2.6f, 12.5f), new Vector3(-10f, 4 * 3.2f + 2.6f, 0)
            };
            for (int i = 0; i < bulbSpots.Length; i++)
            {
                var b = new GameObject("Bulb_" + i + (i == 4 ? "_FlickeringTube_Stair" : "_Tungsten"));
                b.transform.SetParent(parent, false);
                b.transform.position = bulbSpots[i];
                var bl = b.AddComponent<Light>();
                bl.type = LightType.Point; bl.color = new Color(1f, 0.80f, 0.55f);
                bl.intensity = 7f; bl.range = 9f; bl.shadows = LightShadows.None;
                var swObj = Box(parent, "LightSwitch_" + i, bulbSpots[i] + new Vector3(0.8f, -1.2f, 0.4f), new Vector3(0.16f, 0.22f, 0.05f), _mats["plaster"], false);
                var sw = swObj.AddComponent<LightSwitchInteractable>();
                sw.roomLight = bl;
                sw.flickers = i == 4;
            }

            var probes = new GameObject("ReflectionProbes_LightwellAndRooms");
            probes.transform.SetParent(parent, false);
            Vector3[] probeSpots = { new Vector3(0, 4f, 0), new Vector3(0, 16f, 0), new Vector3(0, 27f, 12f) };
            foreach (var p in probeSpots)
            {
                var rp = probes.AddComponent<ReflectionProbe>();
                rp.transform.position = p;
                rp.mode = ReflectionProbeMode.Baked;
                rp.size = new Vector3(18f, 8f, 16f);
                rp.resolution = 128;
            }
            var lpg = probes.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            for (int f = 0; f <= 8; f += 2) { pts.Add(new Vector3(0, f * 3.2f + 1.5f, 0)); pts.Add(new Vector3(7, f * 3.2f + 1.5f, 5)); }
            lpg.probePositions = pts.ToArray();

            // Monsoon rain sheet in the lightwell (particles; no audio clip required)
            var rain = new GameObject("MonsoonRain_Lightwell");
            rain.transform.SetParent(parent, false);
            rain.transform.position = new Vector3(0, 30f, 0);
            var ps = rain.AddComponent<ParticleSystem>();
            var main = ps.main; main.maxParticles = 900; main.startLifetime = 1.1f; main.startSpeed = 16f; main.startSize = 0.06f;
            var emission = ps.emission; emission.rateOverTime = 650f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(17f, 1f, 13f);
            ps.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private static Volume CreatePostVolume(Transform parent)
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Settings"));
            const string profilePath = "Assets/Settings/HV_CamcorderVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
                var tone = profile.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
                var color = profile.Add<ColorAdjustments>(true);
                color.saturation.value = -18f; color.contrast.value = 8f;
                var chroma = profile.Add<ChromaticAberration>(true); chroma.intensity.value = 0.18f;
                var grain = profile.Add<FilmGrain>(true); grain.type.value = FilmGrainLookup.Medium3; grain.intensity.value = 0.32f;
                profile.Add<DepthOfField>(true);
                var vig = profile.Add<Vignette>(true); vig.intensity.value = 0.34f;
            }
            var go = new GameObject("GlobalVolume_CamcorderVHS");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static PlayerControllerMobile CreatePlayer(Transform spawn)
        {
            var go = new GameObject("Nachiket Kale_Player");
            go.transform.position = spawn.position;
            go.transform.rotation = spawn.rotation;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.72f; cc.radius = 0.34f; cc.center = new Vector3(0, 0.88f, 0);
            var camGo = new GameObject("PlayerCamera_Handycam");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.58f, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 90f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<InteractionSystem>();
            var camcorder = camGo.AddComponent<CamcorderController>();
            var player = go.AddComponent<PlayerControllerMobile>();
            player.playerCamera = cam;
            var mobile = go.AddComponent<MobileTouchControls>();
            mobile.player = player;
            return player;
        }

        private static AkaiOnnaEntityAI CreateEntity(Transform parent, Transform[] patrol)
        {
            bool includeLocked = Environment.GetEnvironmentVariable("HV_INCLUDE_LOCKED_ENTITY") == "1";
            bool licenceConfirmed = Environment.GetEnvironmentVariable("HV_GHOST_LICENSE_CONFIRMED") == "1";
            GameObject instance = null;
            GameObject prefab = null;
            if (includeLocked)
            {
                if (!licenceConfirmed)
                    throw new InvalidOperationException("Locked entity is blocked until written licence confirmation is recorded and HV_GHOST_LICENSE_CONFIRMED=1 is set.");
                string error;
                if (!VerifyEntityHash(true, out error)) throw new InvalidOperationException(error);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EntityAssetPath);
                if (prefab == null) throw new InvalidOperationException("Locked entity GLB passed its hash gate but did not import as a prefab.");
            }

            if (prefab != null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.name = "Bai Sushumna_TheVeiledWoman_LOCKED";
            }
            else
            {
                // Invisible placeholder only. The locked GLB is never loaded unless an explicit,
                // separately approved build setting enables it after licence clearance.
                instance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                instance.name = "Bai Sushumna_PLACEHOLDER_NOT_FOR_SHIPPING";
                instance.transform.SetParent(parent, false);
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
            instance.transform.position = new Vector3(8f, 0.1f, 6f);
            var ai = instance.GetComponent<AkaiOnnaEntityAI>();
            if (ai == null) ai = instance.AddComponent<AkaiOnnaEntityAI>();
            ai.patrolPoints = patrol;
            ai.sariAudio = AddAudio(instance, LoadClip("sari_drag"), true, 0.6f);
            ai.sariDragClip = LoadClip("sari_drag");
            return ai;
        }

        // Sayuri is excluded: the supplied FBX provenance points to DOAX3 and is not cleared for use.
        // Keep this guard fail-closed so an old environment variable cannot put it into a scene.
        private static GameObject CreateSayuri(Transform parent)
        {
            Debug.LogWarning("[HOLLOWVEIL] Sayuri content is blocked by the no-ripped-assets rule.");
            return null;
        }

        // The opacity bake needs readable textures at build time only; do not ship them readable.
        private static void RestoreSayuriTextureReadability()
        {
            if (!AssetDatabase.IsValidFolder(SayuriTexturesFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SayuriTexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null && ti.isReadable) { ti.isReadable = false; ti.SaveAndReimport(); }
            }
        }

        private static void NormaliseHeight(GameObject go, float targetHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y < 0.001f) return;
            float k = targetHeight / b.size.y;
            if (k < 0.5f || k > 2f)
            {
                go.transform.localScale = Vector3.one * k;
                Debug.Log("[HOLLOWVEIL] Sayuri scale normalised by " + k.ToString("0.###") +
                          " (imported height " + b.size.y.ToString("0.##") + " m).");
            }
        }

        private static void EnsureSayuriImported()
        {
            if (AssetImporter.GetAtPath(SayuriAssetPath) == null)
                AssetDatabase.ImportAsset(SayuriAssetPath, ImportAssetOptions.ForceSynchronousImport);

            var importer = AssetImporter.GetAtPath(SayuriAssetPath) as ModelImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (!importer.importAnimation) { importer.importAnimation = true; dirty = true; }
                if (importer.animationType != ModelImporterAnimationType.Generic)
                { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }

            // Normal maps must be imported as normal maps. Everything else is made readable once so
            // the opacity maps can be baked into the albedo alpha (see BakeAlphaIntoAlbedo).
            if (!AssetDatabase.IsValidFolder(SayuriTexturesFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SayuriTexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool isNormal = Path.GetFileNameWithoutExtension(path).EndsWith("_Normal", StringComparison.OrdinalIgnoreCase);
                bool dirty = false;
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (!isNormal && !ti.isReadable) { ti.isReadable = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        // Rebuilds Sayuri's materials as URP Lit from the texture naming convention of the FBX
        // (Head/Body/Hair/Bikini/Cloth/Lace/Sandals/Flower/Clock/Scrunchie/Moles/Eyelashes + _Diffuse/_Normal/_Opacity).
        private static void BuildSayuriMaterials(GameObject instance)
        {
            if (!AssetDatabase.IsValidFolder(SayuriMaterialsFolder))
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Models/Sayuri/Materials"));
                AssetDatabase.Refresh();
            }
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            var cache = new Dictionary<string, Material>();
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    string key = BaseMaterialName(src.name);
                    if (!cache.TryGetValue(key, out var m))
                    {
                        m = MakeSayuriMaterial(lit, key);
                        cache[key] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        private static string BaseMaterialName(string imported)
        {
            string n = imported ?? "";
            foreach (var known in new[] { "Eyelashes", "Scrunchie", "Sandals", "Bikini", "Flower", "Clock", "Cloth", "Lace", "Moles", "Hair", "Head", "Body" })
                if (n.IndexOf(known, StringComparison.OrdinalIgnoreCase) >= 0) return known;
            return n;
        }

        private static float SayuriSmoothness(string baseName)
        {
            switch (baseName)
            {
                case "Head": case "Body": case "Moles": return 0.6f;
                case "Hair": return 0.75f;
                case "Bikini": case "Cloth": return 0.55f;
                case "Lace": return 0.5f;
                case "Clock": return 0.9f;
                default: return 0.45f;
            }
        }

        private static Material MakeSayuriMaterial(Shader lit, string baseName)
        {
            string path = SayuriMaterialsFolder + "/" + baseName + "_HV.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var m = new Material(lit) { name = baseName + "_HV" };
            Texture2D diffuse = LoadSayuriTexture(baseName + "_Diffuse");
            Texture2D normal = LoadSayuriTexture(baseName + "_Normal");
            Texture2D opacity = LoadSayuriTexture(baseName + "_Opacity");
            Texture2D albedo = diffuse;
            if (diffuse != null && opacity != null) albedo = BakeAlphaIntoAlbedo(baseName, diffuse, opacity);

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_BumpScale", 1f);
            }
            m.SetFloat("_Metallic", baseName == "Clock" ? 1f : 0f);
            m.SetFloat("_Smoothness", SayuriSmoothness(baseName));
            if (opacity != null) SetTransparent(m);

            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // URP Lit has a single alpha source (the base map), so opacity maps are merged into the albedo.
        private static Texture2D BakeAlphaIntoAlbedo(string baseName, Texture2D diffuse, Texture2D opacity)
        {
            const string genFolder = SayuriTexturesFolder + "/Generated";
            string assetPath = genFolder + "/" + baseName + "_BaseColorAlpha.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null) return existing;

            int w = diffuse.width, h = diffuse.height;
            var src = diffuse.GetPixels();
            var opa = opacity.width == w && opacity.height == h ? opacity.GetPixels() : ResizePixels(opacity, w, h);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                Color c = src[i];
                c.a = opa[i].grayscale;
                px[i] = c;
            }
            tex.SetPixels(px);
            tex.Apply();

            if (!AssetDatabase.IsValidFolder(genFolder))
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Models/Sayuri/Textures/Generated"));
                AssetDatabase.Refresh();
            }
            string fullPath = Path.Combine(Application.dataPath, "Models/Sayuri/Textures/Generated", baseName + "_BaseColorAlpha.png");
            File.WriteAllBytes(fullPath, ImageConversion.EncodeToPNG(tex));
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Color[] ResizePixels(Texture2D src, int w, int h)
        {
            var s = src.GetPixels();
            var outPx = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int sy = Mathf.Clamp(Mathf.RoundToInt((y + 0.5f) / h * src.height - 0.5f), 0, src.height - 1);
                for (int x = 0; x < w; x++)
                {
                    int sx = Mathf.Clamp(Mathf.RoundToInt((x + 0.5f) / w * src.width - 0.5f), 0, src.width - 1);
                    outPx[y * w + x] = s[sy * src.width + sx];
                }
            }
            return outPx;
        }

        private static void SetTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static Texture2D LoadSayuriTexture(string name)
        {
            foreach (var ext in new[] { ".png", ".jpg", ".tga" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(SayuriTexturesFolder + "/" + name + ext);
                if (t != null) return t;
            }
            return null;
        }

        private static void SetupSayuriAnimator(GameObject instance)
        {
            var animator = instance.GetComponentInChildren<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();

            var clips = AssetDatabase.LoadAllAssetsAtPath(SayuriAssetPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__", StringComparison.Ordinal))
                .ToList();
            if (clips.Count == 0)
            {
                Debug.LogWarning("[HOLLOWVEIL] Sayuri FBX has no animation clips.");
                return;
            }

            const string controllerPath = "Assets/Models/Sayuri/Sayuri_Idle.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var sm = controller.layers[0].stateMachine;
                var state = sm.AddState("Idle");
                state.motion = clips[0];
                sm.defaultState = state;
                AssetDatabase.SaveAssets();
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
        }

        private static void WireGameplay(PlayerControllerMobile player, AkaiOnnaEntityAI entity, RouteRig rig, Volume volume)
        {
            entity.player = player.transform;
            entity.playerController = player;
            var cam = player.playerCamera;
            var camcorder = cam.GetComponent<CamcorderController>();
            camcorder.entity = entity;
            camcorder.globalVolume = volume;

            var loopGo = new GameObject("NightLoopManager_5Nights");
            var loop = loopGo.AddComponent<NightLoopManager>();
            loop.player = player;
            loop.entity = entity;
            loop.lift = rig.lift;
            loop.autoCornerSpawn = GameObject.Find("Spawn_AutoCorner") != null ? GameObject.Find("Spawn_AutoCorner").transform : player.transform;
            loop.gateAnchor = rig.gate;
            loop.registerAnchor = rig.register;
            loop.room903Anchor = rig.room903;
            loop.ganguRoomAnchor = rig.ganguRoom;
            loop.night2Only = rig.night2;
            loop.night3Only = rig.night3;
            loop.night4Only = rig.night4;
            loop.night5Only = rig.night5;
        }

        private static Transform MakeAnchor(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;

            // World-space UVs in metres so the 4K scans keep one texel density on every box.
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
                mesh.name = name + "_mesh";
                AssignPlanarWorldUVs(mesh, Matrix4x4.TRS(pos, Quaternion.identity, size));
                mf.sharedMesh = mesh;
            }

            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            var col = go.GetComponent<BoxCollider>();
            if (!collider && col != null) UnityEngine.Object.DestroyImmediate(col);
            else if (col != null) col.isTrigger = false;
            return go;
        }
    }
}
