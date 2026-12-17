using System.Collections;
using UnityEngine;

namespace HOLLOWVEIL
{
    // 1962 Johnson & Slater manual-gate lift. Buttons 1-8. There is no 9th button.
    // On Night 3+ the scratched-out place where it would be... illuminates.
    public class LiftController : InteractableBase
    {
        [Header("Lift")]
        public Transform cab;
        public Transform gateLeft;
        public Transform gateRight;
        public float floorHeight = 3.2f;
        public int minFloor = 1;
        public int maxFloor = 8;
        public float travelSecondsPerFloor = 1.6f;
        public Light cabLight;
        public Renderer ninthButtonGlow;   // material starts dark; enabled Night 3+

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip gateClip;
        public AudioClip travelClip;
        public AudioClip bellClip;

        public int CurrentFloor { get; private set; }
        public bool IsMoving { get; private set; }
        public bool GateOpen { get; private set; }

        private int _selectedFloor;

        private void Awake()
        {
            CurrentFloor = 1;
            _selectedFloor = 1;
            prompt = "Lift panel: floor 1";
            if (cab != null) cab.position = FloorPosition(1);
            SetNinthVisible(false);
            GateOpen = true;
            SetGate(1f);
        }

        private Vector3 FloorPosition(int floor)
        {
            Vector3 p = cab != null ? cab.position : Vector3.zero;
            p.y = (floor - 1) * floorHeight + 0.05f;
            return p;
        }

        public void SetNinthVisible(bool visible)
        {
            if (ninthButtonGlow != null) ninthButtonGlow.enabled = visible;
        }

        public override string Prompt
        {
            get
            {
                if (IsMoving) return "Lift is moving";
                int max = HVGameState.Has("lift_ninth_unlocked") ? 9 : maxFloor;
                return "Lift panel (tap to choose, again to go) - floor " + _selectedFloor + " of " + max;
            }
        }

        private float _lastInteractTime = -10f;
        private int _sameTargetCount;

        protected override void OnInteract(GameObject interactor)
        {
            if (IsMoving) return;
            int max = HVGameState.Has("lift_ninth_unlocked") ? 9 : maxFloor;

            // Repeated taps cycle the brass panel; a pause confirms and the lift travels.
            if (Time.time - _lastInteractTime < 0.65f)
            {
                _selectedFloor++;
                if (_selectedFloor > max) _selectedFloor = minFloor;
                _sameTargetCount = 0;
            }
            else
            {
                _sameTargetCount++;
                if (_sameTargetCount >= 1 && _selectedFloor != CurrentFloor)
                {
                    StartCoroutine(TravelTo(_selectedFloor));
                    _sameTargetCount = 0;
                }
            }
            _lastInteractTime = Time.time;
        }

        public void CallToFloor(int floor) { if (!IsMoving) StartCoroutine(TravelTo(floor)); }

        // The lift arrives on its own. Empty. Warm. (Night 2+ story beat.)
        public void ArriveOnItsOwn() { if (!IsMoving) StartCoroutine(TravelTo(CurrentFloor == 1 ? 1 : 1)); }

        private IEnumerator TravelTo(int targetFloor)
        {
            int max = HVGameState.Has("lift_ninth_unlocked") ? 9 : maxFloor;
            targetFloor = Mathf.Clamp(targetFloor, minFloor, max);
            if (cab == null || targetFloor == CurrentFloor) { SetGate(1f); GateOpen = true; yield break; }
            IsMoving = true;
            GateOpen = false;
            yield return AnimateGate(0f);
            if (audioSource != null && travelClip != null) { audioSource.clip = travelClip; audioSource.loop = true; audioSource.Play(); }

            Vector3 from = cab.position;
            Vector3 to = FloorPosition(targetFloor);
            float seconds = Mathf.Abs(targetFloor - CurrentFloor) * travelSecondsPerFloor;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                cab.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            cab.position = to;
            CurrentFloor = targetFloor;
            if (audioSource != null && travelClip != null) audioSource.Stop();
            if (audioSource != null && bellClip != null) audioSource.PlayOneShot(bellClip);
            yield return AnimateGate(1f);
            GateOpen = true;
            IsMoving = false;
            if (targetFloor == 9) HVGameState.Set("reached_ninth_floor");
        }

        private IEnumerator AnimateGate(float open01)
        {
            if (audioSource != null && gateClip != null) audioSource.PlayOneShot(gateClip);
            float t = 0f;
            Vector3 l0 = gateLeft != null ? gateLeft.localPosition : Vector3.zero;
            Vector3 r0 = gateRight != null ? gateRight.localPosition : Vector3.zero;
            Vector3 l1 = new Vector3(open01 * -0.55f, l0.y, l0.z);
            Vector3 r1 = new Vector3(open01 * 0.55f, r0.y, r0.z);
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                if (gateLeft != null) gateLeft.localPosition = Vector3.Lerp(l0, l1, k);
                if (gateRight != null) gateRight.localPosition = Vector3.Lerp(r0, r1, k);
                yield return null;
            }
            SetGate(open01);
        }

        private void SetGate(float open01)
        {
            if (gateLeft != null) gateLeft.localPosition = new Vector3(open01 * -0.55f, gateLeft.localPosition.y, gateLeft.localPosition.z);
            if (gateRight != null) gateRight.localPosition = new Vector3(open01 * 0.55f, gateRight.localPosition.y, gateRight.localPosition.z);
        }
    }
}
