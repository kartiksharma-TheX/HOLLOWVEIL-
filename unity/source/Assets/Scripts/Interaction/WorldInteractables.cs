using System.Collections;
using UnityEngine;

namespace HOLLOWVEIL
{
    public class KeyInteractable : InteractableBase
    {
        public string keyName = "Room 903 key";
        public bool hideAfterPickup = true;
        private void Awake() { prompt = "Take: " + keyName; }
        protected override void OnInteract(GameObject interactor)
        {
            HVGameState.Set(setsFlagOnInteract);
            if (hideAfterPickup) gameObject.SetActive(false);
        }
    }

    public class LightSwitchInteractable : InteractableBase
    {
        public Light roomLight;
        public Renderer bulbRenderer;
        public Material bulbOnMaterial;
        public Material bulbOffMaterial;
        public bool flickers;
        public AudioSource audioSource;
        public AudioClip switchClip;
        public bool IsOn { get; private set; }

        private void Awake()
        {
            prompt = "Light switch";
            IsOn = roomLight != null && roomLight.enabled;
            ApplyMaterials();
        }

        protected override void OnInteract(GameObject interactor)
        {
            IsOn = !IsOn;
            if (audioSource != null && switchClip != null) audioSource.PlayOneShot(switchClip);
            StopAllCoroutines();
            if (IsOn && flickers) StartCoroutine(FlickerRoutine());
            else if (roomLight != null) roomLight.enabled = IsOn;
            ApplyMaterials();
        }

        private IEnumerator FlickerRoutine()
        {
            // Faulty tube starter: three false starts, then it holds. Learnable pattern.
            if (roomLight == null) yield break;
            for (int i = 0; i < 3; i++)
            {
                roomLight.enabled = true;
                yield return new WaitForSeconds(0.06f + i * 0.04f);
                roomLight.enabled = false;
                yield return new WaitForSeconds(0.09f);
            }
            roomLight.enabled = IsOn;
            ApplyMaterials();
        }

        private void ApplyMaterials()
        {
            if (bulbRenderer == null) return;
            var m = IsOn ? bulbOnMaterial : bulbOffMaterial;
            if (m != null) bulbRenderer.sharedMaterial = m;
        }
    }

    public class WaterTapInteractable : InteractableBase
    {
        public ParticleSystem drips;
        public AudioSource audioSource;
        public AudioClip dripClip;
        public bool IsRunning { get; private set; }
        private void Awake() { prompt = "Brass tap"; if (drips != null) drips.Stop(); }
        protected override void OnInteract(GameObject interactor)
        {
            IsRunning = !IsRunning;
            if (drips != null) { if (IsRunning) drips.Play(); else drips.Stop(); }
            if (audioSource != null && dripClip != null)
            {
                audioSource.loop = IsRunning;
                if (IsRunning) { audioSource.clip = dripClip; audioSource.Play(); } else audioSource.Stop();
            }
        }
    }

    // Gangu's transistor radio. E is optional: leave it and nothing bad happens.
    // On: ghazal/static is the one safe noise in the building. (No spoken dialogue.)
    public class RadioInteractable : InteractableBase
    {
        public AudioSource audioSource;
        public AudioClip staticClip;
        public AudioClip ghazalClip;
        public bool startsOn = true;
        public bool IsOn { get; private set; }
        private void Awake()
        {
            prompt = "Radio (optional)";
            IsOn = startsOn;
            Apply();
        }
        protected override void OnInteract(GameObject interactor)
        {
            IsOn = !IsOn;
            HVGameState.Set(IsOn ? "radio_on" : "radio_off");
            if (!IsOn) HVGameState.Clear("radio_on");
            Apply();
        }
        private void Apply()
        {
            if (audioSource == null) return;
            audioSource.loop = true;
            audioSource.clip = IsOn ? (ghazalClip != null ? ghazalClip : staticClip) : null;
            if (IsOn && audioSource.clip != null) audioSource.Play(); else audioSource.Stop();
            if (IsOn) HVGameState.Set("safe_noise");
            else HVGameState.Clear("safe_noise");
        }
        public bool IsSafeNoisePlaying { get { return IsOn; } }
    }

    public class LanternInteractable : InteractableBase
    {
        public Light lanternLight;
        public ParticleSystem flame;
        public bool IsLit { get; private set; }
        private void Awake() { prompt = "Kerosene lantern"; Apply(); }
        protected override void OnInteract(GameObject interactor) { IsLit = !IsLit; Apply(); }
        private void Apply()
        {
            if (lanternLight != null) lanternLight.enabled = IsLit;
            if (flame != null) { if (IsLit) flame.Play(); else flame.Stop(); }
        }
    }

    // Seven brass diyas. Only her things and the diyas may burn red-orange in this building.
    public class DiyaInteractable : InteractableBase
    {
        public Light flameLight;
        public Renderer flameRenderer;
        public Material litMaterial;
        public Material unlitMaterial;
        public int diyaIndex = 1;
        public bool IsLit { get; private set; }
        private void Awake() { prompt = "Brass diya " + diyaIndex + " of 7"; Apply(); }
        protected override void OnInteract(GameObject interactor)
        {
            IsLit = !IsLit;
            if (IsLit) HVGameState.Set("diya_" + diyaIndex + "_lit");
            else HVGameState.Clear("diya_" + diyaIndex + "_lit");
            Apply();
        }
        public void SetLit(bool lit) { IsLit = lit; if (lit) HVGameState.Set("diya_" + diyaIndex + "_lit"); Apply(); }
        private void Apply()
        {
            if (flameLight != null) flameLight.enabled = IsLit;
            if (flameRenderer != null)
            {
                var m = IsLit ? litMaterial : unlitMaterial;
                if (m != null) flameRenderer.sharedMaterial = m;
            }
        }
    }

    public class HidingSpot : InteractableBase
    {
        public Transform hideCameraAnchor;  // peek slit viewpoint inside almirah / under cot / behind saris
        public string spotName = "almirah";
        private Transform _player;
        private Vector3 _returnPos;
        private Quaternion _returnRot;
        public bool Occupied { get; private set; }

        private void Awake() { prompt = "Hide: " + spotName; }

        protected override void OnInteract(GameObject interactor)
        {
            var player = interactor.GetComponentInParent<PlayerControllerMobile>();
            if (player == null) player = FindFirstObjectByType<PlayerControllerMobile>();
            if (player == null) return;
            if (!Occupied)
            {
                _player = player.transform;
                _returnPos = _player.position;
                _returnRot = _player.rotation;
                if (hideCameraAnchor != null)
                {
                    _player.position = hideCameraAnchor.position;
                    _player.rotation = hideCameraAnchor.rotation;
                }
                Occupied = true;
                HVGameState.PlayerHidden = true;
                HVGameState.Set("hiding");
                prompt = "Leave hiding: " + spotName;
            }
            else
            {
                _player.position = _returnPos;
                _player.rotation = _returnRot;
                Occupied = false;
                HVGameState.PlayerHidden = false;
                HVGameState.Clear("hiding");
                prompt = "Hide: " + spotName;
            }
        }
    }

    // Night 5 choice, without a quiz and without dialogue menus in the world:
    // hand the tape over (FILE) or speak the name learned from the notebook (WITNESS).
    public class EndingChoiceInteractable : InteractableBase
    {
        public string endingId = "FILE";
        public string choiceLabel = "Hand over the tape";
        private void Awake() { prompt = choiceLabel; }
        protected override void OnInteract(GameObject interactor)
        {
            if (endingId == "WITNESS" && !HVGameState.HasAllThreeClues()) return;
            HVGameState.ReachEnding(endingId);
        }
        public override string Prompt
        {
            get
            {
                if (endingId == "WITNESS" && !HVGameState.HasAllThreeClues())
                    return "Speak her name (the notebook has not been read)";
                return choiceLabel;
            }
        }
    }
}
