using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HOLLOWVEIL
{
    // 5-Night Loop (Locked v2.0). Same route every night, 3:47 AM:
    // Auto Corner -> Elliott Road Gali -> Chawl Gate -> Lobby / Register -> Stairwell &
    // 1962 lift -> Floors 1-8 galleries -> Impossible 9th -> Room 903 -> back to the Gate.
    // Only details change. That is the horror.
    public class NightLoopManager : MonoBehaviour
    {
        [Header("Route anchors (assigned by BuildHyperRealChawl)")]
        public Transform autoCornerSpawn;
        public Transform gateAnchor;
        public Transform registerAnchor;
        public Transform room903Anchor;
        public Transform ganguRoomAnchor;

        [Header("Cast")]
        public PlayerControllerMobile player;
        public AkaiOnnaEntityAI entity;
        public LiftController lift;

        [Header("Night escalation objects (toggled per night)")]
        public GameObject[] night2Only;
        public GameObject[] night3Only;
        public GameObject[] night4Only;
        public GameObject[] night5Only;
        public GameObject deadCrow;          // Night 1, on the landing, on the way down
        public GameObject redSariOnLine;     // she may first be only a sari among saris

        [Header("Ending presentation")]
        public Canvas fadeCanvas;
        public Text fadeText;
        public float fadeSeconds = 1.6f;

        private int _stage; // 0 arrive, 1 register/key, 2 go to 903, 3 return to gate
        private bool _transitioning;
        private float _sightingTimer = -1f;

        private void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerControllerMobile>();
            if (entity == null) entity = FindFirstObjectByType<AkaiOnnaEntityAI>();
            BuildFadeUiIfNeeded();
            StartNight(1, false);
        }

        private void BuildFadeUiIfNeeded()
        {
            if (fadeCanvas != null) return;
            var go = new GameObject("HV_FadeCanvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            fadeCanvas = canvas;
            var bg = new GameObject("Fade");
            bg.transform.SetParent(go.transform, false);
            var img = bg.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tGo = new GameObject("NightText");
            tGo.transform.SetParent(go.transform, false);
            fadeText = tGo.AddComponent<Text>();
            fadeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fadeText.fontSize = 30;
            fadeText.alignment = TextAnchor.MiddleCenter;
            fadeText.color = new Color(0.85f, 0.82f, 0.72f);
            var trt = fadeText.rectTransform;
            trt.anchorMin = new Vector2(0.1f, 0.35f); trt.anchorMax = new Vector2(0.9f, 0.65f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            go.SetActive(false);
        }

        public void StartNight(int night, bool fade)
        {
            HVGameState.SetNight(night);
            _stage = 0;
            ApplyNightEscalations(night);
            if (player != null && autoCornerSpawn != null)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = autoCornerSpawn.position;
                player.transform.rotation = autoCornerSpawn.rotation;
                if (cc != null) cc.enabled = true;
            }
            if (entity != null) entity.Vanish();
            if (lift != null) lift.SetNinthVisible(night >= 3);
            if (night >= 3) HVGameState.Set("lift_ninth_unlocked");
            ScheduleSighting(night == 1 ? 20f : 14f);
            if (fade) StartCoroutine(FadeRoutine(NightTitle(night)));
        }

        private string NightTitle(int night)
        {
            switch (night)
            {
                case 1: return "NIGHT 1\n3:47 AM";
                case 2: return "NIGHT 2\n3:47 AM";
                case 3: return "NIGHT 3\n3:47 AM";
                case 4: return "NIGHT 4\n7 JUNE 1993 - 3:47 AM";
                default: return "NIGHT 5\n3:47 AM";
            }
        }

        private void ApplyNightEscalations(int night)
        {
            SetGroup(night2Only, night >= 2);
            SetGroup(night3Only, night >= 3);
            SetGroup(night4Only, night == 4);   // the lived-in 1993 chawl exists for one night only
            SetGroup(night5Only, night >= 5);
            if (deadCrow != null) deadCrow.SetActive(night == 1);
            if (redSariOnLine != null) redSariOnLine.SetActive(night <= 2);
        }

        private void SetGroup(GameObject[] group, bool active)
        {
            if (group == null) return;
            foreach (var g in group) if (g != null) g.SetActive(active);
        }

        private void ScheduleSighting(float seconds) { _sightingTimer = seconds; }

        private void Update()
        {
            if (_transitioning || HVGameState.EndingReached && HVGameState.Night >= 5)
            {
                if (HVGameState.EndingReached) ShowEndingIfNeeded();
                return;
            }

            if (_sightingTimer > 0f)
            {
                _sightingTimer -= Time.deltaTime;
                if (_sightingTimer <= 0f && entity != null) entity.PlaceFirstSighting();
            }

            if (player == null) return;
            AdvanceRoute();
        }

        private bool Near(Transform anchor, float radius)
        {
            return anchor != null && Vector3.Distance(player.transform.position, anchor.position) < radius;
        }

        private void AdvanceRoute()
        {
            switch (_stage)
            {
                case 0: // Arrive at the gate and enter
                    if (Near(gateAnchor, 2.6f)) { HVGameState.Set("entered_chawl"); _stage = 1; }
                    break;
                case 1: // Register, and the warm key to Room 903
                    if (HVGameState.Has("has_903_key") || Near(registerAnchor, 2.2f) && HVGameState.Has("examined_register"))
                        _stage = 2;
                    break;
                case 2: // Up the stair / lift to Room 903
                    if (Near(room903Anchor, 2.8f))
                    {
                        HVGameState.Set("entered_903");
                        _stage = 3;
                        if (entity != null && HVGameState.Night >= 2) ScheduleSighting(9f);
                    }
                    break;
                case 3: // Back down. Return to the gate. The night ends the way it began.
                    if (Near(gateAnchor, 2.6f) && HVGameState.Has("entered_903"))
                    {
                        if (HVGameState.Night >= 5) { /* finale stays in 903; endings are chosen there */ }
                        else StartCoroutine(NextNightRoutine());
                    }
                    break;
            }
        }

        private IEnumerator NextNightRoutine()
        {
            _transitioning = true;
            int next = HVGameState.Night + 1;
            yield return FadeRoutine(NightTitle(next));
            StartNight(next, false);
            _transitioning = false;
        }

        private IEnumerator FadeRoutine(string text)
        {
            if (fadeCanvas == null) yield break;
            fadeCanvas.gameObject.SetActive(true);
            if (fadeText != null) fadeText.text = text;
            yield return new WaitForSeconds(fadeSeconds);
            fadeCanvas.gameObject.SetActive(false);
        }

        // Fail-forward, never a game-over screen: the tape keeps running, the night restarts.
        public void OnSheReachedYou()
        {
            if (_transitioning) return;
            StartCoroutine(FailForwardRoutine());
        }

        private IEnumerator FailForwardRoutine()
        {
            _transitioning = true;
            yield return FadeRoutine("THE TAPE KEEPS RUNNING");
            StartNight(HVGameState.Night, false);
            _transitioning = false;
        }

        private bool _endingShown;
        private void ShowEndingIfNeeded()
        {
            if (_endingShown) return;
            _endingShown = true;
            if (entity != null && HVGameState.EndingId == "WITNESS") entity.SpeakHerName();
            StartCoroutine(FadeRoutine(HVGameState.EndingId == "WITNESS"
                ? "WITNESS\nThe file is written truly. It is refused. It is filed anyway."
                : "FILE\nThe tape is handed over. A new file is already in your tray."));
        }
    }
}
