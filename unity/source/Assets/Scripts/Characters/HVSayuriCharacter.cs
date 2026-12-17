using UnityEngine;

namespace HOLLOWVEIL
{
    // Sayuri - the second locked character. Her story role is not fixed yet, so this is deliberately
    // simple: she stands at her anchor, plays the animation that came with the FBX, and is shown on
    // the nights chosen below. Change the anchor in BuildHyperRealChawl.CreateSayuri().
    public class HVSayuriCharacter : MonoBehaviour
    {
        public string characterName = "Sayuri";
        public int visibleFromNight = 1;
        public int visibleUntilNight = 5;
        public bool lookAtPlayer = true;
        public float lookDistance = 9f;

        [Tooltip("Optional. Auto-found by the Character Creator bone name when left empty.")]
        public Transform head;

        private Transform _player;

        private void Start()
        {
            var pc = FindFirstObjectByType<PlayerControllerMobile>();
            if (pc != null) _player = pc.transform;
            if (head == null)
            {
                var t = transform.Find("CC_Base_Head");
                if (t != null) head = t;
            }
        }

        private void Update()
        {
            bool on = HVGameState.Night >= visibleFromNight && HVGameState.Night <= visibleUntilNight;
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        // After the Animator has posed the skeleton, turn the head towards the player when they are close.
        private void LateUpdate()
        {
            if (!lookAtPlayer || head == null || _player == null || !gameObject.activeInHierarchy) return;
            Vector3 to = _player.position + Vector3.up * 1.5f - head.position;
            if (to.sqrMagnitude > lookDistance * lookDistance || to.sqrMagnitude < 0.0001f) return;
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            head.rotation = Quaternion.Slerp(head.rotation, look, Time.deltaTime * 3f);
        }
    }
}
