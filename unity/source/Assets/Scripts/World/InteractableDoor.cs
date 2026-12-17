using System.Collections;
using UnityEngine;

namespace HOLLOWVEIL
{
    public class InteractableDoor : InteractableBase
    {
        [Header("Hinge")]
        public Transform hingePivot;
        public float openAngle = 102f;
        public float openSeconds = 1.25f;
        public bool startsOpen;
        public bool locked;
        public string unlockFlag = "";       // script state unlocks this door only when this flag is set
        public bool peekEnabled = true;

        [Header("Audio (assign from the 7-track soundset)")]
        public AudioSource audioSource;
        public AudioClip creakClip;
        public AudioClip latchRattleClip;

        private Quaternion _closedRot;
        private Quaternion _openRot;
        private Coroutine _anim;
        public bool IsOpen { get; private set; }
        private bool _peeking;

        private void Awake()
        {
            if (hingePivot == null) hingePivot = transform;
            _closedRot = hingePivot.localRotation;
            _openRot = _closedRot * Quaternion.Euler(0f, openAngle, 0f);
            IsOpen = startsOpen;
            hingePivot.localRotation = IsOpen ? _openRot : _closedRot;
            prompt = IsOpen ? "Close door" : "Open door";
        }

        public bool EffectivelyLocked
        {
            get
            {
                if (!locked) return false;
                return string.IsNullOrEmpty(unlockFlag) || !HVGameState.Has(unlockFlag);
            }
        }

        public override string Prompt
        {
            get { return EffectivelyLocked ? "Locked" : (IsOpen ? "Close door" : "Open door"); }
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (EffectivelyLocked)
            {
                OnLockedInteract(interactor);
                return;
            }
            Toggle();
        }

        protected override void OnLockedInteract(GameObject interactor)
        {
            // Locked latch jiggle + rattle. A sealed door stays sealed until the story opens it.
            if (audioSource != null && latchRattleClip != null) audioSource.PlayOneShot(latchRattleClip);
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(Jiggle());
        }

        private IEnumerator Jiggle()
        {
            float t = 0f;
            while (t < 0.32f)
            {
                t += Time.deltaTime;
                float a = Mathf.Sin(t * 55f) * 1.6f * (1f - t / 0.32f);
                hingePivot.localRotation = _closedRot * Quaternion.Euler(0f, a, 0f);
                yield return null;
            }
            hingePivot.localRotation = _closedRot;
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            prompt = IsOpen ? "Close door" : "Open door";
            if (audioSource != null && creakClip != null) audioSource.PlayOneShot(creakClip);
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(AnimateDoor(IsOpen ? _openRot : _closedRot));
        }

        // Hold-to-peek is driven by NightLoop/hiding beats; the door opens a crack and no further.
        public void SetPeek(bool peek)
        {
            if (!peekEnabled) return;
            _peeking = peek;
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(AnimateDoor(peek ? _closedRot * Quaternion.Euler(0f, 9f, 0f) : (IsOpen ? _openRot : _closedRot)));
        }

        private IEnumerator AnimateDoor(Quaternion target)
        {
            Quaternion from = hingePivot.localRotation;
            float t = 0f;
            while (t < openSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / openSeconds));
                hingePivot.localRotation = Quaternion.Slerp(from, target, k);
                yield return null;
            }
            hingePivot.localRotation = target;
        }

        public void ForceOpenSilent()
        {
            IsOpen = true;
            hingePivot.localRotation = _openRot;
        }
    }
}
