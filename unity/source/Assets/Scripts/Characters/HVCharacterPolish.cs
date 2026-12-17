using System.Collections.Generic;
using UnityEngine;

namespace HOLLOWVEIL
{
    // Optional runtime material pass for approved, non-locked character instances.
    // Never attach this to lxh_ghost_final.glb: its original presentation and source bytes are locked.
    // At Awake, renderer materials are copied in memory; nothing here writes to the source asset or disk.
    [DisallowMultipleComponent]
    public class HVCharacterPolish : MonoBehaviour
    {
        public enum Surface { Default, Skin, Hair, Eye, Cloth, Metal, Lace }

        [Header("Gloss (URP Lit _Smoothness: 0 = matte, 1 = mirror)")]
        [Range(0f, 1f)] public float skinSmoothness = 0.62f;
        [Range(0f, 1f)] public float hairSmoothness = 0.78f;
        [Range(0f, 1f)] public float eyeSmoothness = 0.95f;
        [Range(0f, 1f)] public float clothSmoothness = 0.58f;
        [Range(0f, 1f)] public float laceSmoothness = 0.5f;
        [Range(0f, 1f)] public float metalSmoothness = 0.9f;
        [Range(0f, 1f)] public float defaultSmoothness = 0.55f;

        [Header("Detail")]
        [Tooltip("Extra gloss for materials that carry a packed metallic/smoothness map (the ghost ORM).")]
        [Range(1f, 3f)] public float mappedGlossBoost = 1.6f;
        [Range(0f, 2f)] public float normalStrength = 1.15f;
        [Range(0f, 1f)] public float occlusionStrength = 1f;
        [Tooltip("Force metallic to 0 on everything that is not metal, so skin and cloth never read as chrome.")]
        public bool forceDielectric = true;

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int OcclusionStrengthId = Shader.PropertyToID("_OcclusionStrength");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");
        private static readonly int MetallicGlossMapId = Shader.PropertyToID("_MetallicGlossMap");

        private readonly List<Material> _runtime = new List<Material>();
        private bool _applied;

        private void Awake() { Apply(); }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtime.Count; i++)
                if (_runtime[i] != null) Destroy(_runtime[i]);
            _runtime.Clear();
        }

        public void Apply()
        {
            if (_applied) return;
            _applied = true;

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var mats = renderers[r].sharedMaterials; // returns a copy; assign it back after editing
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    var m = new Material(src) { name = src.name + "_HVGloss" };
                    _runtime.Add(m);
                    Tune(m, Classify(m.name));
                    mats[i] = m;
                }
                renderers[r].sharedMaterials = mats;
            }
        }

        public static Surface Classify(string materialName)
        {
            string n = (materialName ?? "").ToLowerInvariant();
            if (n.Contains("eyelash") || n.Contains("lash") || n.Contains("lace") || n.Contains("mole") || n.Contains("brow"))
                return Surface.Lace;
            if (n.Contains("eye")) return Surface.Eye;
            if (n.Contains("hair") || n.Contains("fur")) return Surface.Hair;
            if (n.Contains("skin") || n.Contains("head") || n.Contains("body") || n.Contains("face") || n.Contains("flesh") || n.Contains("wound"))
                return Surface.Skin;
            if (n.Contains("metal") || n.Contains("brass") || n.Contains("gold") || n.Contains("steel") || n.Contains("clock") || n.Contains("buckle"))
                return Surface.Metal;
            if (n.Contains("cloth") || n.Contains("bikini") || n.Contains("dress") || n.Contains("sari") || n.Contains("saree") ||
                n.Contains("shirt") || n.Contains("pant") || n.Contains("jean") || n.Contains("jacket") || n.Contains("skirt") ||
                n.Contains("sandal") || n.Contains("shoe") || n.Contains("ghost"))
                return Surface.Cloth;
            return Surface.Default;
        }

        private void Tune(Material m, Surface s)
        {
            float smooth = s == Surface.Skin ? skinSmoothness
                         : s == Surface.Hair ? hairSmoothness
                         : s == Surface.Eye ? eyeSmoothness
                         : s == Surface.Cloth ? clothSmoothness
                         : s == Surface.Lace ? laceSmoothness
                         : s == Surface.Metal ? metalSmoothness
                         : defaultSmoothness;

            // A packed map already carries its own smoothness; scale it up instead of flattening it.
            bool mapped = m.HasProperty(MetallicGlossMapId) && m.GetTexture(MetallicGlossMapId) != null;
            float value = mapped ? smooth * mappedGlossBoost : smooth;

            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, value);
            if (m.HasProperty(GlossinessId)) m.SetFloat(GlossinessId, value); // Standard shader fallback
            if (forceDielectric && s != Surface.Metal && m.HasProperty(MetallicId)) m.SetFloat(MetallicId, 0f);
            if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, normalStrength);
            if (m.HasProperty(OcclusionStrengthId)) m.SetFloat(OcclusionStrengthId, occlusionStrength);
            if (m.HasProperty(SpecularHighlightsId)) m.SetFloat(SpecularHighlightsId, 1f);
        }
    }
}
