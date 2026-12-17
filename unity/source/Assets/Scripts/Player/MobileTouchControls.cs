using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace HOLLOWVEIL
{
    // Phone controls built in code so the scene needs no hand-wired prefabs:
    // left virtual joystick (move), right-side drag (look, handled by PlayerControllerMobile),
    // and on-screen buttons: SPRINT, INTERACT (E), TORCH (F), CAM, REC, IR, SHUTTER.
    // On PC these stay hidden; WASD + mouse + Shift/E/F/C/R/N/P are used instead.
    public class MobileTouchControls : MonoBehaviour
    {
        public PlayerControllerMobile player;
        private RectTransform _stickBase;
        private RectTransform _stickKnob;
        private int _stickTouchId = -1;
        private Vector2 _stickCenter;

        private void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerControllerMobile>();
            bool touchUi = Application.isMobilePlatform || Input.touchSupported;
#if UNITY_EDITOR
            touchUi = true; // visible in editor for layout checks; harmless under mouse
#endif
            BuildUi(touchUi);
        }

        private void BuildUi(bool visible)
        {
            var canvasGo = new GameObject("HV_MobileControls");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            canvasGo.SetActive(visible);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _stickBase = MakeCircle(canvasGo.transform, new Vector2(0.13f, 0.22f), 150f, new Color(1f, 1f, 1f, 0.10f));
            _stickKnob = MakeCircle(canvasGo.transform, new Vector2(0.13f, 0.22f), 62f, new Color(1f, 1f, 1f, 0.22f));

            AddButton(canvasGo.transform, font, "E", new Vector2(0.90f, 0.24f), () => { if (player != null) player.MobileInteract(); });
            AddButton(canvasGo.transform, font, "RUN", new Vector2(0.79f, 0.16f), null, true);
            AddButton(canvasGo.transform, font, "TORCH", new Vector2(0.90f, 0.42f), () => { if (player != null) player.ToggleTorch(); });
            AddButton(canvasGo.transform, font, "CAM", new Vector2(0.90f, 0.60f), () => { if (player != null) player.MobileCamcorder(); });
            AddButton(canvasGo.transform, font, "REC", new Vector2(0.79f, 0.68f), () => { if (player != null) player.MobileRec(); });
            AddButton(canvasGo.transform, font, "IR", new Vector2(0.90f, 0.76f), () => { if (player != null) player.MobileIR(); });
            AddButton(canvasGo.transform, font, "PHOTO", new Vector2(0.79f, 0.52f), () => { if (player != null) player.MobileShutter(); });
        }

        private RectTransform MakeCircle(Transform parent, Vector2 anchor, float size, Color color)
        {
            var go = new GameObject("Circle");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private void AddButton(Transform parent, Font font, string label, Vector2 anchor, System.Action onClick, bool holdForSprint = false)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.38f);
            var rt = img.rectTransform;
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(92f, 56f);
            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var t = textGo.AddComponent<Text>();
            t.font = font; t.text = label; t.fontSize = 16; t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.92f, 0.90f, 0.82f, 0.95f);
            var trt = t.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            var button = go.AddComponent<Button>();
            if (holdForSprint)
            {
                var trigger = go.AddComponent<EventTrigger>();
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => { if (player != null) player.virtualSprint = true; });
                trigger.triggers.Add(down);
                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => { if (player != null) player.virtualSprint = false; });
                trigger.triggers.Add(up);
            }
            else if (onClick != null) button.onClick.AddListener(() => onClick());
        }

        private void Update()
        {
            if (player == null || _stickBase == null) return;
            // Virtual joystick from touches beginning on the left third of the screen.
            player.virtualMove = Vector2.zero;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.position.x > Screen.width * 0.38f) continue;
                if (touch.phase == TouchPhase.Began) { _stickTouchId = touch.fingerId; _stickCenter = touch.position; }
                if (touch.fingerId != _stickTouchId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) { _stickTouchId = -1; continue; }
                Vector2 delta = (touch.position - _stickCenter) / 70f;
                player.virtualMove = Vector2.ClampMagnitude(new Vector2(delta.x, delta.y), 1f);
                _stickKnob.anchoredPosition = new Vector2(
                    (touch.position.x / Screen.width - 0.13f) * Screen.width * 0.6f,
                    (touch.position.y / Screen.height - 0.22f) * Screen.height * 0.6f);
            }
            if (_stickTouchId == -1 && _stickKnob != null) _stickKnob.anchoredPosition = Vector2.zero;
        }
    }
}
