using System.Collections;
using UnityEngine;

namespace HOLLOWVEIL
{
    public enum EntityState { Dormant, Drift, Suspicious, Attention, FrozenByLight, Vanished }

    // Bai Sushumna. SHE NEVER RUNS.
    // Speed is hard-capped at driftSpeed. She does not sprint, does not teleport in view,
    // and her first appearance in a sequence is ~12 m away, off-centre.
    // Light stops her. Filming her draws her attention. Naming her ends her (Night 5).
    public class AkaiOnnaEntityAI : MonoBehaviour
    {
        [Header("Locked movement")]
        public float driftSpeed = 1.15f;          // m/s. Never raise this to chase the player.
        public float turnSpeed = 55f;
        public float glideBobAmplitude = 0.012f;  // hem glides; there is almost no step

        [Header("Refs")]
        public Transform player;
        public PlayerControllerMobile playerController;
        public Transform[] patrolPoints;
        public AudioSource sariAudio;
        public AudioClip sariDragClip;

        [Header("Rules")]
        public float hearingRadiusSprint = 14f;
        public float hearingRadiusWalk = 6f;
        public float torchFreezeDistance = 10f;
        public float vanishDistance = 1.65f;      // too close in the dark: the night fails forward

        public EntityState State { get; private set; }
        public bool IsVisibleToPlayer { get; private set; }
        public float Attention { get; private set; }  // 0-1, raised by REC filming and loud noise

        private int _patrolIndex;
        private Vector3 _target;
        private bool _hasTarget;
        private float _attentionDecay = 0.045f;
        private Renderer[] _renderers;
        private float _baseY;
        private Coroutine _vanishRoutine;

        private void Awake()
        {
            State = EntityState.Dormant;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _baseY = transform.position.y;
            SetVisible(false);
        }

        private void Start()
        {
            if (playerController == null && player != null) playerController = player.GetComponent<PlayerControllerMobile>();
            if (player == null)
            {
                var pc = FindFirstObjectByType<PlayerControllerMobile>();
                if (pc != null) { player = pc.transform; playerController = pc; }
            }
        }

        public void SetVisible(bool visible)
        {
            IsVisibleToPlayer = visible;
            if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers) if (r != null) r.enabled = visible;
            if (sariAudio != null)
            {
                if (visible && sariDragClip != null) { sariAudio.clip = sariDragClip; sariAudio.loop = true; if (!sariAudio.isPlaying) sariAudio.Play(); }
                else if (!visible) sariAudio.Stop();
            }
        }

        // Placed ahead of the player, ~12 m, off the centre line. She is already there.
        public void PlaceFirstSighting()
        {
            if (player == null) return;
            Vector3 fwd = player.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 spot = player.position + fwd * 12f + right * 3.4f; // rule-of-thirds, never centre-frame
            spot.y = _baseY;
            transform.position = spot;
            transform.LookAt(new Vector3(player.position.x, transform.position.y, player.position.z));
            _hasTarget = false;
            Attention = 0f;
            State = EntityState.Drift;
            SetVisible(true);
        }

        public void BeginDrift()
        {
            State = EntityState.Drift;
            SetVisible(true);
            PickNextPatrolPoint();
        }

        public void Vanish()
        {
            State = EntityState.Vanished;
            SetVisible(false);
            Attention = 0f;
        }

        public void SetFilmed(bool filmed, float distance)
        {
            if (!IsVisibleToPlayer) return;
            if (filmed)
            {
                Attention = Mathf.Clamp01(Attention + Time.deltaTime * 0.28f);
                State = EntityState.Attention;
            }
        }

        public void OnPhotographed()
        {
            // A still flash of attention: she stops, and the head turns. Then she is not there.
            Attention = Mathf.Clamp01(Attention + 0.45f);
            if (_vanishRoutine != null) StopCoroutine(_vanishRoutine);
            _vanishRoutine = StartCoroutine(PhotographedRoutine());
        }

        private IEnumerator PhotographedRoutine()
        {
            yield return new WaitForSeconds(0.8f);
            Vanish();
            HVGameState.Set("photographed_her");
        }

        private void Update()
        {
            if (!IsVisibleToPlayer || player == null) return;
            if (HVGameState.EndingReached) return;

            float dist = Vector3.Distance(transform.position, player.position);
            Attention = Mathf.Clamp01(Attention - _attentionDecay * Time.deltaTime);

            // Light is her weakness. Torch or camcorder IR cone on her body: she stops.
            bool frozen = false;
            if (playerController != null && playerController.IsAimingTorchAt(transform.position + Vector3.up, torchFreezeDistance))
                frozen = true;

            if (frozen)
            {
                State = EntityState.FrozenByLight;
                return; // rooted by light while the player keeps it on her
            }
            if (State == EntityState.FrozenByLight) State = EntityState.Drift;

            // Hearing: sprinting carries across a floor; walking barely carries at all.
            if (playerController != null && !HVGameState.PlayerHidden)
            {
                float hear = playerController.IsSprinting ? hearingRadiusSprint : hearingRadiusWalk;
                if (playerController.IsMoving && dist < hear)
                {
                    Attention = Mathf.Clamp01(Attention + Time.deltaTime * (playerController.IsSprinting ? 0.35f : 0.10f));
                    if (Attention > 0.25f) State = EntityState.Suspicious;
                }
            }

            Vector3 destination;
            if (State == EntityState.Suspicious || State == EntityState.Attention)
            {
                // She investigates the route, never the exact hiding place, and never fast.
                destination = new Vector3(player.position.x, transform.position.y, player.position.z);
                if (HVGameState.PlayerHidden) destination = _target;
                MoveToward(destination, driftSpeed);
                if (dist < vanishDistance && !HVGameState.PlayerHidden)
                {
                    Vanish();
                    HVGameState.Set("she_reached_you");
                    var loop = FindFirstObjectByType<NightLoopManager>();
                    if (loop != null) loop.OnSheReachedYou();
                }
            }
            else
            {
                if (!_hasTarget || Vector3.Distance(transform.position, _target) < 0.7f) PickNextPatrolPoint();
                MoveToward(_target, driftSpeed);
            }

            // Glide: feet hidden, hem dry. Only a breath of vertical drift.
            Vector3 p = transform.position;
            p.y = _baseY + Mathf.Sin(Time.time * 0.9f) * glideBobAmplitude;
            transform.position = p;
        }

        private void MoveToward(Vector3 destination, float speed)
        {
            Vector3 to = destination - transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.04f) return;
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
            transform.position += transform.forward * Mathf.Min(speed, driftSpeed) * Time.deltaTime;
        }

        private void PickNextPatrolPoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) { _hasTarget = false; return; }
            _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
            var pt = patrolPoints[_patrolIndex];
            if (pt == null) return;
            _target = new Vector3(pt.position.x, transform.position.y, pt.position.z);
            _hasTarget = true;
        }

        // Night 5 only: the name from Vasant Kale's notebook. She bows. The floor un-exists.
        public void SpeakHerName()
        {
            HVGameState.Set("name_spoken");
            Vanish();
        }
    }
}
