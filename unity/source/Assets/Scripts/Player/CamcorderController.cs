using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HOLLOWVEIL
{
    // 1998 Handycam: raise/lower, REC, zoom rocker, IR. No battery/tape economy (Locked v2.0 cut).
    // One rule survives: filming Bai Sushumna draws her attention.
    [RequireComponent(typeof(Camera))]
    public class CamcorderController : MonoBehaviour
    {
        public Volume globalVolume;
        public AkaiOnnaEntityAI entity;
        public float normalFov = 72f;
        public float camcorderFov = 46f;
        public float zoomMin = 24f;
        public float zoomMax = 58f;

        public bool IsRaised { get; private set; }
        public bool IsRecording { get; private set; }
        public bool IsIR { get; private set; }
        public bool IsFilmingEntity { get; private set; }
        public float StaticAmount { get; private set; }

        public event Action OnShutterAtEntity;

        private Camera _cam;
        private float _zoom;
        private float _recSeconds;
        private DateTime _nightStart = new DateTime(1998, 6, 12, 3, 47, 0);

        private Tonemapping _tonemapping;
        private ColorAdjustments _color;
        private ChromaticAberration _chroma;
        private FilmGrain _grain;
        private DepthOfField _dof;
        private Vignette _vignette;

        private Text _recText;
        private Text _timeText;
        private GameObject _recDot;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.fieldOfView = normalFov;
            _zoom = camcorderFov;
            ResolveVolume();
            BuildViewfinderUi();
            ApplyLook();
        }

        private void ResolveVolume()
        {
            if (globalVolume == null) globalVolume = FindFirstObjectByType<Volume>();
            if (globalVolume == null || globalVolume.profile == null) return;
            var p = globalVolume.profile;
            p.TryGet(out _tonemapping);
            p.TryGet(out _color);
            p.TryGet(out _chroma);
            p.TryGet(out _grain);
            p.TryGet(out _dof);
            p.TryGet(out _vignette);
        }

        private void BuildViewfinderUi()
        {
            var canvasGo = new GameObject("HV_ViewfinderCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _recDot = new GameObject("RecDot");
            _recDot.transform.SetParent(canvasGo.transform, false);
            var img = _recDot.AddComponent<Image>();
            img.color = new Color(0.85f, 0.08f, 0.08f); // viewfinder LED only; THE RED in-world still belongs to Her
            var drt = img.rectTransform;
            drt.anchorMin = new Vector2(0.055f, 0.90f); drt.anchorMax = new Vector2(0.055f, 0.90f);
            drt.sizeDelta = new Vector2(18f, 18f);

            _recText = MakeText(canvasGo.transform, font, "REC", new Vector2(0.075f, 0.90f), 22, TextAnchor.MiddleLeft);
            _timeText = MakeText(canvasGo.transform, font, "", new Vector2(0.06f, 0.06f), 20, TextAnchor.MiddleLeft);
            _recDot.SetActive(false);
            _recText.gameObject.SetActive(false);
        }

        private Text MakeText(Transform parent, Font font, string value, Vector2 anchor, int size, TextAnchor align)
        {
            var go = new GameObject("VFText");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font; t.text = value; t.fontSize = size; t.alignment = align;
            t.color = new Color(0.88f, 0.92f, 0.86f, 0.92f);
            var rt = t.rectTransform;
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(560f, 36f);
            rt.anchoredPosition = Vector2.zero;
            return t;
        }

        private void Update()
        {
            float targetFov = IsRaised ? _zoom : normalFov;
#if ENABLE_INPUT_SYSTEM
            if (IsRaised && UnityEngine.InputSystem.Mouse.current != null)
                _zoom = Mathf.Clamp(_zoom - UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y * 0.02f, zoomMin, zoomMax);
#else
            if (IsRaised) _zoom = Mathf.Clamp(_zoom - Input.GetAxis("Mouse ScrollWheel") * 8f, zoomMin, zoomMax);
#endif
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 7f);

            UpdateFilmingState();
            UpdateFocusHunt();
            UpdateViewfinderText();
        }

        private void UpdateFilmingState()
        {
            IsFilmingEntity = false;
            StaticAmount = 0f;
            if (entity == null) { var found = FindFirstObjectByType<AkaiOnnaEntityAI>(); if (found != null) entity = found; }
            if (entity == null) return;

            float dist = Vector3.Distance(transform.position, entity.transform.position);
            Vector3 to = entity.transform.position + Vector3.up * 1.1f - transform.position;
            float angle = Vector3.Angle(transform.forward, to);
            bool inFrame = dist < 30f && angle < _cam.fieldOfView * 0.55f;
            IsFilmingEntity = IsRaised && IsRecording && inFrame && entity.IsVisibleToPlayer;
            if (inFrame && dist < 15f) StaticAmount = Mathf.Clamp01(1f - dist / 15f) * (IsRecording ? 1f : 0.45f);
            entity.SetFilmed(IsFilmingEntity, dist);
            ApplyStaticToVolume();
        }

        private void ApplyStaticToVolume()
        {
            if (_chroma != null) _chroma.intensity.value = 0.18f + StaticAmount * 0.75f;
            if (_grain != null) _grain.intensity.value = 0.32f + StaticAmount * 0.6f;
        }

        private void UpdateFocusHunt()
        {
            if (_dof == null) return;
            if (entity != null)
            {
                float dist = Vector3.Distance(transform.position, entity.transform.position);
                if (dist < 15f)
                {
                    _dof.mode.value = DepthOfFieldMode.Bokeh;
                    _dof.focusDistance.value = dist;
                    _dof.aperture.value = 2.2f + Mathf.Sin(Time.time * 7f) * 0.35f * StaticAmount; // focus hunting
                    return;
                }
            }
            _dof.mode.value = DepthOfFieldMode.Off;
        }

        private void UpdateViewfinderText()
        {
            bool show = IsRaised;
            if (_recDot != null) _recDot.SetActive(show && IsRecording && (Mathf.FloorToInt(Time.time * 1.4f) % 2 == 0));
            if (_recText != null) _recText.gameObject.SetActive(show);
            if (_recText != null) _recText.text = IsRecording ? "REC" : "CAM";
            if (_timeText != null)
            {
                _timeText.gameObject.SetActive(show);
                if (IsRecording) _recSeconds += Time.deltaTime;
                DateTime now = _nightStart.AddSeconds(_recSeconds);
                _timeText.text = (IsIR ? "IR  " : "") + now.ToString("HH:mm:ss") + "  12 JUN 1998";
            }
        }

        public void ToggleRaised()
        {
            IsRaised = !IsRaised;
            if (!IsRaised) IsRecording = false;
            ApplyLook();
        }

        public void ToggleRec()
        {
            if (!IsRaised) IsRaised = true;
            IsRecording = !IsRecording;
            ApplyLook();
        }

        public void ToggleIR()
        {
            if (!IsRaised) IsRaised = true;
            IsIR = !IsIR;
            ApplyLook();
        }

        public void ZoomBy(float delta) { _zoom = Mathf.Clamp(_zoom + delta, zoomMin, zoomMax); }

        // Still-photo shutter. Photographing Her is evidence - and a provocation.
        public void Shutter()
        {
            if (!IsRaised) IsRaised = true;
            if (IsFilmingEntity || (entity != null && Vector3.Distance(transform.position, entity.transform.position) < 18f))
            {
                if (entity != null) entity.OnPhotographed();
                if (OnShutterAtEntity != null) OnShutterAtEntity.Invoke();
            }
            StaticAmount = 1f;
            ApplyStaticToVolume();
        }

        private void ApplyLook()
        {
            if (_color == null) ResolveVolume();
            if (_color == null) return;
            if (IsIR)
            {
                _color.colorFilter.value = new Color(0.45f, 1f, 0.52f); // IR phosphor green, screen-space only
                _color.saturation.value = -85f;
                _color.postExposure.value = 0.65f;
            }
            else
            {
                _color.colorFilter.value = Color.white;
                _color.saturation.value = -18f; // desaturated monsoon palette
                _color.postExposure.value = 0f;
            }
        }
    }
}
