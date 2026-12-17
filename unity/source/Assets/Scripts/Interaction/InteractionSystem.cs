using UnityEngine;
using UnityEngine.UI;

namespace HOLLOWVEIL
{
    [RequireComponent(typeof(Camera))]
    public class InteractionSystem : MonoBehaviour
    {
        [Header("Raycast")]
        public float interactDistance = 3.2f;
        public LayerMask interactMask = ~0;

        [Header("Examination Overlay (diegetic paper, no dialogue HUD)")]
        public Canvas examineCanvas;
        public Text examineTitle;
        public Text examineBody;
        public GameObject examinePanel;

        private Camera _cam;
        private IInteractable _current;
        private Text _promptText;
        private bool _examining;

        public IInteractable Current { get { return _current; } }
        public bool IsExamining { get { return _examining; } }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            BuildUiIfNeeded();
            SetExamineVisible(false);
        }

        private void BuildUiIfNeeded()
        {
            if (_promptText != null) return;
            var canvasGo = new GameObject("HV_InteractionCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var promptGo = new GameObject("Prompt");
            promptGo.transform.SetParent(canvasGo.transform, false);
            _promptText = promptGo.AddComponent<Text>();
            _promptText.font = font;
            _promptText.fontSize = 18;
            _promptText.alignment = TextAnchor.MiddleCenter;
            _promptText.color = new Color(0.92f, 0.89f, 0.80f, 0.95f);
            var prt = _promptText.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.40f);
            prt.anchorMax = new Vector2(0.5f, 0.40f);
            prt.sizeDelta = new Vector2(720f, 44f);
            prt.anchoredPosition = Vector2.zero;

            if (examineCanvas == null)
            {
                examineCanvas = canvas;
                var panel = new GameObject("ExaminePanel");
                panel.transform.SetParent(canvasGo.transform, false);
                var img = panel.AddComponent<Image>();
                img.color = new Color(0.93f, 0.89f, 0.78f, 0.98f);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.16f, 0.14f);
                rt.anchorMax = new Vector2(0.84f, 0.86f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                examinePanel = panel;

                var titleGo = new GameObject("Title");
                titleGo.transform.SetParent(panel.transform, false);
                examineTitle = titleGo.AddComponent<Text>();
                examineTitle.font = font; examineTitle.fontSize = 26; examineTitle.color = Color.black;
                examineTitle.alignment = TextAnchor.UpperLeft;
                var trt = examineTitle.rectTransform;
                trt.anchorMin = new Vector2(0.06f, 0.84f); trt.anchorMax = new Vector2(0.94f, 0.97f);
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(panel.transform, false);
                examineBody = bodyGo.AddComponent<Text>();
                examineBody.font = font; examineBody.fontSize = 20; examineBody.color = new Color(0.08f, 0.08f, 0.08f);
                examineBody.alignment = TextAnchor.UpperLeft;
                var brt = examineBody.rectTransform;
                brt.anchorMin = new Vector2(0.06f, 0.05f); brt.anchorMax = new Vector2(0.94f, 0.82f);
                brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            }
        }

        private void Update()
        {
            if (_examining)
            {
                _promptText.text = "";
                return;
            }
            _current = null;
            Ray ray = new Ray(_cam.transform.position, _cam.transform.forward);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, interactDistance, interactMask, QueryTriggerInteraction.Collide))
            {
                _current = hit.collider.GetComponentInParent<IInteractable>();
                // Interactable bases live beside small trigger colliders; climb parents first, then children.
                if (_current == null) _current = hit.collider.GetComponent<IInteractable>();
            }
            _promptText.text = _current != null ? _current.Prompt : "";
        }

        // Called by keyboard (E) and by the mobile INTERACT button.
        public void TryInteract()
        {
            if (_examining) { CloseExamine(); return; }
            if (_current == null) return;
            _current.Interact(gameObject);
        }

        public void ShowExamine(string title, string body)
        {
            if (examineTitle != null) examineTitle.text = title;
            if (examineBody != null) examineBody.text = body;
            SetExamineVisible(true);
            _examining = true;
        }

        public void CloseExamine()
        {
            SetExamineVisible(false);
            _examining = false;
        }

        private void SetExamineVisible(bool visible)
        {
            if (examinePanel != null) examinePanel.SetActive(visible);
        }
    }
}
