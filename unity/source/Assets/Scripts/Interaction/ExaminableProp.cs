using UnityEngine;

namespace HOLLOWVEIL
{
    // A readable object in the world: register, MARC file, missing-person slip, notebook, slate.
    // First-person inspection = a close paper overlay (diegetic), rotate/zoom flavour via
    // the camcorder. Written records are environmental storytelling, not spoken dialogue.
    public class ExaminableProp : InteractableBase
    {
        [Header("Document")]
        public string title = "Document";
        [TextArea(4, 14)] public string body = "";
        public string clueId = "";          // one of the three story clues when set
        public bool onlyFirstTimeClue = true;

        [Header("Inspection transform (optional 3D prop to lift/rotate)")]
        public Transform inspectionProp;
        public float inspectSpinDegreesPerSecond = 25f;
        private bool _inspecting;
        private Quaternion _originalRot;

        private void Awake()
        {
            prompt = "Examine: " + title;
            if (inspectionProp != null) _originalRot = inspectionProp.localRotation;
        }

        protected override void OnInteract(GameObject interactor)
        {
            var cam = Camera.main;
            var system = cam != null ? cam.GetComponent<InteractionSystem>() : null;
            if (system == null) system = FindFirstObjectByType<InteractionSystem>();
            if (system != null) system.ShowExamine(title, body);
            if (!string.IsNullOrEmpty(clueId))
            {
                if (!onlyFirstTimeClue || !HVGameState.Has("clue:" + clueId))
                    HVGameState.AddClue(clueId);
            }
            _inspecting = true;
        }

        private void Update()
        {
            if (!_inspecting || inspectionProp == null) return;
#if ENABLE_INPUT_SYSTEM
            bool held = UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
#else
            bool held = Input.GetMouseButton(0);
#endif
            if (held) inspectionProp.Rotate(Vector3.up * inspectSpinDegreesPerSecond * Time.deltaTime, Space.Self);
            var system = FindFirstObjectByType<InteractionSystem>();
            if (system != null && !system.IsExamining)
            {
                _inspecting = false;
                inspectionProp.localRotation = _originalRot;
            }
        }
    }
}
