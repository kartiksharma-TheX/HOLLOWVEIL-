using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HOLLOWVEIL.Bootstrap
{
    [Serializable]
    public sealed class HVBootstrapEndpoints
    {
        public string[] catalogUrls;
    }

    [Serializable]
    public sealed class HVRemoteCatalog
    {
        public int schemaVersion;
        public string catalogVersion;
        public string[] contentBaseUrls;
        public HVRemoteFile addressablesCatalog;
        public List<HVContentPack> packs;
        public List<HVAssetCredit> credits;
    }

    [Serializable]
    public sealed class HVContentPack
    {
        public string id;
        public string qualityTier;
        public int night;
        public List<HVRemoteFile> files;
    }

    [Serializable]
    public sealed class HVRemoteFile
    {
        public string fileName;
        public long sizeBytes;
        public string sha256;
        public string addressablesInternalId;
    }

    [Serializable]
    public sealed class HVAssetCredit
    {
        public string name;
        public string author;
        public string licence;
        public string sourceUrl;
        public string notice;
    }

    public sealed class HVBootstrapController : MonoBehaviour
    {
        private const string EndpointResource = "HVBootstrapEndpoints";
        private const string ProductFolder = "HOLLOWVEIL";
        private const long MaxBundleBytes = 200000000L;
        private const long MaxCatalogBytes = 10000000L;
        private const long StorageReserveBytes = 268435456L;
        private const int MaxAttempts = 5;

        private static readonly string[] QualityTiers = { "Low", "Medium", "High", "Ultra" };
        private readonly Dictionary<string, string> _internalIdToLocalUri = new Dictionary<string, string>();

        private Canvas _canvas;
        private Text _statusText;
        private Text _summaryText;
        private Text _progressText;
        private Slider _progressSlider;
        private Button _downloadButton;
        private Button _pauseButton;
        private Button _resumeButton;
        private Button _repairButton;
        private Button _deleteButton;
        private Button _launchButton;
        private Button _creditsButton;
        private Text _qualityText;
        private HVRemoteCatalog _catalog;
        private UnityWebRequest _activeRequest;
        private Coroutine _downloadCoroutine;
        private string _selectedQuality;
        private string _lastError = "";
        private long _completedBytes;
        private long _totalBytes;
        private float _downloadStartTime;
        private bool _catalogLoading;
        private bool _downloadPaused;
        private bool _lastFileSucceeded;
        private bool _addressablesCatalogReady;
        private GameObject _confirmPanel;
        private GameObject _creditsPanel;

        private string ContentRoot
        {
            get { return Path.Combine(Application.persistentDataPath, ProductFolder, "Content"); }
        }

        private string CachedCatalogPath
        {
            get { return Path.Combine(Application.persistentDataPath, ProductFolder, "catalog.json"); }
        }

        private void Start()
        {
            _selectedQuality = PlayerPrefs.GetString("HV_QualityTier", RecommendQuality());
            if (!IsQualityTier(_selectedQuality)) _selectedQuality = RecommendQuality();
            BuildUi();
            ApplyQualityTier(_selectedQuality);
            UpdateNetworkWarning();
            StartCoroutine(LoadCatalog());
        }

        private void OnDestroy()
        {
            if (_activeRequest != null && !_activeRequest.isDone) _activeRequest.Abort();
        }

        private void OnApplicationQuit()
        {
            _downloadPaused = true;
            if (_activeRequest != null && !_activeRequest.isDone) _activeRequest.Abort();
        }

        private void BuildUi()
        {
            var eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                var eventObject = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.EventSystems.StandaloneInputModule));
            }

            var canvasObject = new GameObject("HV_BootstrapCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var background = CreateUiObject("Background", canvasObject.transform, typeof(Image));
            Stretch(background.GetComponent<RectTransform>());
            background.GetComponent<Image>().color = new Color(0.025f, 0.035f, 0.05f, 1f);

            var panel = CreateUiObject("Panel", canvasObject.transform, typeof(Image));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.06f, 0.06f);
            panelRect.anchorMax = new Vector2(0.94f, 0.94f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.055f, 0.075f, 0.09f, 0.96f);

            var title = CreateText(panel.transform, "HOLLOWVEIL", 36, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.94f), new Vector2(0.92f, 0.99f));
            title.color = new Color(0.91f, 0.86f, 0.72f);
            _statusText = CreateText(panel.transform, "Checking remote content…", 27, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.94f));
            _statusText.color = new Color(0.91f, 0.86f, 0.72f);
            _statusText.resizeTextForBestFit = true;
            _statusText.resizeTextMinSize = 14;
            _statusText.resizeTextMaxSize = 27;
            _statusText.verticalOverflow = VerticalWrapMode.Overflow;
            _summaryText = CreateText(panel.transform, "Bootstrap is checking the remote content catalog…", 23, TextAnchor.MiddleLeft,
                new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.82f));
            _summaryText.resizeTextForBestFit = true;
            _summaryText.resizeTextMinSize = 14;
            _summaryText.resizeTextMaxSize = 23;
            _progressSlider = CreateProgress(panel.transform, new Vector2(0.08f, 0.66f), new Vector2(0.92f, 0.70f));
            _progressText = CreateText(panel.transform, "Waiting for catalog", 20, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.61f), new Vector2(0.92f, 0.66f));

            _qualityText = CreateText(panel.transform, "Quality tier", 22, TextAnchor.MiddleLeft,
                new Vector2(0.08f, 0.54f), new Vector2(0.92f, 0.60f));
            CreateQualityButton(panel.transform, "Low", new Vector2(0.08f, 0.49f), new Vector2(0.28f, 0.54f));
            CreateQualityButton(panel.transform, "Medium", new Vector2(0.31f, 0.49f), new Vector2(0.51f, 0.54f));
            CreateQualityButton(panel.transform, "High", new Vector2(0.54f, 0.49f), new Vector2(0.74f, 0.54f));
            CreateQualityButton(panel.transform, "Ultra", new Vector2(0.77f, 0.49f), new Vector2(0.92f, 0.54f));

            _downloadButton = CreateButton(panel.transform, "Download Core + Night 1", new Vector2(0.08f, 0.40f), new Vector2(0.92f, 0.47f),
                DownloadCoreAndNight1);
            _pauseButton = CreateButton(panel.transform, "Pause download", new Vector2(0.08f, 0.32f), new Vector2(0.48f, 0.39f), PauseDownload);
            _resumeButton = CreateButton(panel.transform, "Resume download", new Vector2(0.52f, 0.32f), new Vector2(0.92f, 0.39f), ResumeDownload);
            _repairButton = CreateButton(panel.transform, "Verify / Repair", new Vector2(0.08f, 0.24f), new Vector2(0.48f, 0.31f), VerifyAndRepair);
            _deleteButton = CreateButton(panel.transform, "Delete packs", new Vector2(0.52f, 0.24f), new Vector2(0.92f, 0.31f), ConfirmDeletePacks);
            _launchButton = CreateButton(panel.transform, "Enter Night 1", new Vector2(0.08f, 0.15f), new Vector2(0.92f, 0.22f), LaunchNight1);
            _launchButton.interactable = false;

            _creditsButton = CreateButton(panel.transform, "Credits & Licences", new Vector2(0.08f, 0.06f),
                new Vector2(0.92f, 0.13f), ShowCredits);
            RefreshControls();
        }

        private static GameObject CreateUiObject(string name, Transform parent, params Type[] components)
        {
            var go = new GameObject(name, components);
            go.transform.SetParent(parent, false);
            return go;
        }

        private Text CreateText(Transform parent, string text, int size, TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = CreateUiObject("Text", parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(10f, 3f);
            rect.offsetMax = new Vector2(-10f, -3f);
            var label = go.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = new Color(0.84f, 0.88f, 0.88f);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private Slider CreateProgress(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var root = CreateUiObject("Progress", parent, typeof(RectTransform), typeof(Slider), typeof(Image));
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);
            root.GetComponent<Image>().color = new Color(0.10f, 0.14f, 0.15f);

            var fill = CreateUiObject("Fill", root.transform, typeof(RectTransform), typeof(Image));
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            fill.GetComponent<Image>().color = new Color(0.72f, 0.48f, 0.23f);

            var slider = root.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0f;
            slider.interactable = false;
            slider.fillRect = fillRect;
            slider.targetGraphic = root.GetComponent<Image>();
            return slider;
        }

        private Button CreateButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction action)
        {
            var go = CreateUiObject(label, parent, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(6f, 3f);
            rect.offsetMax = new Vector2(-6f, -3f);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.20f, 0.27f, 0.28f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 1f);
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.35f, 0.38f, 0.38f, 1f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(action);
            var text = CreateText(go.transform, label, 20, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            text.raycastTarget = false;
            return button;
        }

        private void CreateQualityButton(Transform parent, string tier, Vector2 anchorMin, Vector2 anchorMax)
        {
            CreateButton(parent, tier, anchorMin, anchorMax, delegate { SetQualityTier(tier); });
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private IEnumerator LoadCatalog()
        {
            if (_catalogLoading) yield break;
            _catalogLoading = true;
            _lastError = "";
            HVBootstrapEndpoints endpoints = LoadEndpoints();
            bool loaded = false;

            if (endpoints != null && endpoints.catalogUrls != null)
            {
                for (int i = 0; i < endpoints.catalogUrls.Length; i++)
                {
                    string url = endpoints.catalogUrls[i];
                    if (!IsConfiguredHttpsUrl(url)) continue;
                    SetStatus("Checking catalog host " + (i + 1) + " of " + endpoints.catalogUrls.Length + "…");
                    using (var request = UnityWebRequest.Get(url))
                    {
                        request.timeout = 45;
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success && request.downloadedBytes <= (ulong)MaxCatalogBytes)
                        {
                            HVRemoteCatalog parsed;
                            string error;
                            if (TryParseCatalog(request.downloadHandler.text, out parsed, out error))
                            {
                                _catalog = parsed;
                                SaveCachedCatalog(request.downloadHandler.text);
                                loaded = true;
                                break;
                            }
                            _lastError = error;
                        }
                        else
                        {
                            _lastError = request.error ?? ("HTTP " + request.responseCode);
                        }
                    }
                }
            }

            if (!loaded && File.Exists(CachedCatalogPath))
            {
                HVRemoteCatalog cached;
                string error;
                if (TryParseCatalog(File.ReadAllText(CachedCatalogPath), out cached, out error))
                {
                    _catalog = cached;
                    loaded = true;
                    SetStatus("Using the last verified catalog saved on this device.");
                }
            }

            _catalogLoading = false;
            if (!loaded)
            {
                _catalog = null;
                SetStatus("No content catalog could be loaded. Game packs are not available yet.");
                _summaryText.text = "The Hugging Face and GitHub catalog hosts are configured, but their content may not be published or reachable. Check the connection and try again later.";
                RefreshControls();
                yield break;
            }

            UpdateCatalogSummary();
            RefreshControls();
        }

        private HVBootstrapEndpoints LoadEndpoints()
        {
            TextAsset json = Resources.Load<TextAsset>(EndpointResource);
            if (json == null || string.IsNullOrWhiteSpace(json.text)) return null;
            try { return JsonUtility.FromJson<HVBootstrapEndpoints>(json.text); }
            catch (Exception ex)
            {
                Debug.LogWarning("[HOLLOWVEIL] Bootstrap endpoint config could not be parsed: " + ex.Message);
                return null;
            }
        }

        private bool TryParseCatalog(string json, out HVRemoteCatalog catalog, out string error)
        {
            catalog = null;
            error = "Catalog JSON is invalid.";
            try { catalog = JsonUtility.FromJson<HVRemoteCatalog>(json); }
            catch (Exception ex) { error = "Catalog parse error: " + ex.Message; return false; }
            if (catalog == null) return false;
            if (catalog.schemaVersion != 1) { error = "Unsupported catalog schema version."; return false; }
            if (catalog.packs == null) catalog.packs = new List<HVContentPack>();
            if (catalog.credits == null) catalog.credits = new List<HVAssetCredit>();
            if (catalog.packs.Count > 0 && catalog.credits.Count == 0)
            { error = "Catalog has content packs but no attribution/licence credits."; return false; }
            for (int i = 0; i < catalog.credits.Count; i++)
            {
                HVAssetCredit credit = catalog.credits[i];
                if (credit == null || string.IsNullOrWhiteSpace(credit.name) ||
                    string.IsNullOrWhiteSpace(credit.author) || string.IsNullOrWhiteSpace(credit.licence) ||
                    string.IsNullOrWhiteSpace(credit.sourceUrl))
                { error = "Catalog contains incomplete asset credit metadata."; return false; }
                Uri creditUri;
                bool projectSource = credit.sourceUrl.StartsWith("project:", StringComparison.OrdinalIgnoreCase);
                if (!projectSource && (!Uri.TryCreate(credit.sourceUrl, UriKind.Absolute, out creditUri) ||
                                       creditUri.Scheme != Uri.UriSchemeHttps))
                { error = "Catalog credit source URLs must use HTTPS (or project: for in-house assets)."; return false; }
            }
            if (catalog.contentBaseUrls == null || catalog.contentBaseUrls.Length == 0)
            { error = "Catalog contains no content hosts."; return false; }

            bool hasUsableBase = false;
            for (int i = 0; i < catalog.contentBaseUrls.Length; i++)
                if (IsConfiguredHttpsUrl(catalog.contentBaseUrls[i])) hasUsableBase = true;
            if (!hasUsableBase) { error = "Catalog contains no configured HTTPS content hosts."; return false; }

            for (int p = 0; p < catalog.packs.Count; p++)
            {
                HVContentPack pack = catalog.packs[p];
                if (pack == null || string.IsNullOrWhiteSpace(pack.id))
                { error = "Catalog contains a pack without an ID."; return false; }
                if (pack.files == null) pack.files = new List<HVRemoteFile>();
                for (int f = 0; f < pack.files.Count; f++)
                {
                    if (!ValidateFile(pack.files[f], MaxBundleBytes, out error)) return false;
                }
            }

            if (catalog.addressablesCatalog != null &&
                !ValidateFile(catalog.addressablesCatalog, MaxCatalogBytes, out error)) return false;
            return true;
        }

        private bool ValidateFile(HVRemoteFile file, long maxSize, out string error)
        {
            error = "";
            if (file == null || string.IsNullOrWhiteSpace(file.fileName) ||
                file.fileName != Path.GetFileName(file.fileName) || file.fileName.Contains(".."))
            { error = "Catalog contains an unsafe file name."; return false; }
            if (file.sizeBytes <= 0 || file.sizeBytes > maxSize)
            { error = "Catalog file size is invalid or exceeds its allowed size limit: " + file.fileName; return false; }
            if (!IsSha256(file.sha256))
            { error = "Catalog file is missing a valid SHA-256: " + file.fileName; return false; }
            return true;
        }

        private static bool IsSha256(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64) return false;
            for (int i = 0; i < value.Length; i++)
                if (!Uri.IsHexDigit(value[i])) return false;
            return true;
        }

        private static bool IsConfiguredHttpsUrl(string value)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(value) &&
                   value.IndexOf("OWNER", StringComparison.OrdinalIgnoreCase) < 0 &&
                   value.IndexOf("REPO", StringComparison.OrdinalIgnoreCase) < 0 &&
                   Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                   uri.Scheme == Uri.UriSchemeHttps;
        }

        private void UpdateCatalogSummary()
        {
            if (_catalog.packs == null || _catalog.packs.Count == 0)
                SetStatus("No content packs available yet.");
            else
                SetStatus("Content catalog loaded.");
            long bytes = GetSelectedContentBytes();
            long free = GetAvailableStorageBytes();
            string freeText = free >= 0 ? FormatBytes(free) : "unknown";
            _summaryText.text = "Catalog " + (_catalog.catalogVersion ?? "(unnamed)") +
                                "\nCore + Night 1, " + _selectedQuality + ": " + FormatBytes(bytes) +
                                "\nFree device storage: " + freeText +
                                "\nRecommended tier: " + RecommendQuality() + " (you can override below).";
            UpdateNetworkWarning();
        }

        private long GetSelectedContentBytes()
        {
            if (_catalog == null) return 0;
            long total = 0;
            List<HVContentPack> packs = GetSelectedPacks();
            for (int p = 0; p < packs.Count; p++)
                for (int f = 0; f < packs[p].files.Count; f++)
                    total += packs[p].files[f].sizeBytes;
            if (_catalog.addressablesCatalog != null) total += _catalog.addressablesCatalog.sizeBytes;
            return total;
        }

        private List<HVContentPack> GetSelectedPacks()
        {
            var selected = new List<HVContentPack>();
            if (_catalog == null || _catalog.packs == null) return selected;
            for (int i = 0; i < _catalog.packs.Count; i++)
            {
                HVContentPack pack = _catalog.packs[i];
                if (pack == null) continue;
                bool isCore = string.Equals(pack.id, "Core", StringComparison.OrdinalIgnoreCase) || pack.night == 0;
                bool isNightOne = pack.night == 1;
                bool commonTier = string.Equals(pack.qualityTier, "Common", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(pack.qualityTier, "All", StringComparison.OrdinalIgnoreCase);
                bool selectedTier = string.Equals(pack.qualityTier, _selectedQuality, StringComparison.OrdinalIgnoreCase);
                if ((isCore || isNightOne) && (commonTier || selectedTier)) selected.Add(pack);
            }
            return selected;
        }

        private void DownloadCoreAndNight1()
        {
            StartDownload();
        }

        private void VerifyAndRepair()
        {
            StartDownload();
        }

        private void StartDownload()
        {
            if (_downloadCoroutine != null) return;
            _downloadPaused = false;
            _downloadCoroutine = StartCoroutine(DownloadSelectedContent());
            RefreshControls();
        }

        private IEnumerator DownloadSelectedContent()
        {
            if (_catalog == null)
            {
                yield return StartCoroutine(LoadCatalog());
                if (_catalog == null) { _downloadCoroutine = null; RefreshControls(); yield break; }
            }

            List<HVContentPack> packs = GetSelectedPacks();
            if (packs.Count == 0 || _catalog.addressablesCatalog == null)
            {
                SetStatus("No Core + Night 1 packs or Addressables catalog have been published yet.");
                _downloadCoroutine = null;
                RefreshControls();
                yield break;
            }

            var files = new List<HVRemoteFile>();
            for (int p = 0; p < packs.Count; p++)
                for (int f = 0; f < packs[p].files.Count; f++) files.Add(packs[p].files[f]);
            files.Add(_catalog.addressablesCatalog);

            _totalBytes = 0;
            _completedBytes = 0;
            long bytesNeeded = 0;
            for (int i = 0; i < files.Count; i++)
            {
                _totalBytes += files[i].sizeBytes;
                string localPath = GetLocalPath(files[i].fileName);
                if (localPath == null || !IsFileVerified(localPath, files[i])) bytesNeeded += Math.Max(0L, files[i].sizeBytes - ExistingBytes(localPath));
                else _completedBytes += files[i].sizeBytes;
            }

            long free = GetAvailableStorageBytes();
            if (free >= 0 && free < bytesNeeded + StorageReserveBytes)
            {
                SetStatus("Not enough free storage. Need about " + FormatBytes(bytesNeeded + StorageReserveBytes) +
                          " including safety space; available: " + FormatBytes(free) + ". Delete packs or free phone storage.");
                _downloadCoroutine = null;
                RefreshControls();
                yield break;
            }

            if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork)
                SetStatus("Warning: mobile data detected. Download may use a large amount of data; Wi-Fi is recommended.");
            else SetStatus("Downloading and verifying Core + Night 1 content…");
            _downloadStartTime = Time.realtimeSinceStartup;
            bool allSucceeded = true;

            for (int i = 0; i < files.Count; i++)
            {
                if (_downloadPaused) { allSucceeded = false; break; }
                HVRemoteFile file = files[i];
                string path = GetLocalPath(file.fileName);
                if (IsFileVerified(path, file))
                {
                    UpdateProgressText(path, file, 1f);
                    continue;
                }
                yield return StartCoroutine(DownloadFile(file));
                if (_downloadPaused) { allSucceeded = false; break; }
                if (!_lastFileSucceeded) { allSucceeded = false; break; }
                _completedBytes += file.sizeBytes;
            }

            if (_downloadPaused)
                SetStatus("Paused. Partial files are kept; resume will continue from the last saved byte.");
            else if (!allSucceeded)
                SetStatus("Download failed: " + (_lastError.Length > 0 ? _lastError : "check network and retry."));
            else
            {
                yield return StartCoroutine(LoadAddressablesCatalog(packs));
                if (_addressablesCatalogReady) SetStatus("Content verified and ready. Night 1 can be launched.");
                else SetStatus("Bundles verified, but the Addressables catalog did not load: " + _lastError);
            }

            _downloadCoroutine = null;
            RefreshControls();
        }

        private IEnumerator DownloadFile(HVRemoteFile file)
        {
            _lastFileSucceeded = false;
            string path = GetLocalPath(file.fileName);
            if (path == null) { _lastError = "Unsafe local file name: " + file.fileName; yield break; }
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            if (IsFileVerified(path, file)) { _lastFileSucceeded = true; yield break; }
            long existing = ExistingBytes(path);
            if (existing >= file.sizeBytes)
            {
                try { File.Delete(path); } catch { }
                existing = 0;
            }

            string[] bases = _catalog.contentBaseUrls;
            int attempt = 0;
            while (attempt < MaxAttempts && !_downloadPaused)
            {
                string baseUrl = bases[attempt % bases.Length];
                if (!IsConfiguredHttpsUrl(baseUrl)) { attempt++; continue; }
                string url = baseUrl.TrimEnd('/') + "/" + Uri.EscapeDataString(file.fileName);
                existing = ExistingBytes(path);
                if (existing >= file.sizeBytes)
                {
                    if (IsFileVerified(path, file)) { _lastFileSucceeded = true; yield break; }
                    try { File.Delete(path); } catch { }
                    existing = 0;
                }
                bool requestedRange = existing > 0;

                using (var request = UnityWebRequest.Get(url))
                {
                    request.timeout = 0;
                    if (requestedRange) request.SetRequestHeader("Range", "bytes=" + existing.ToString(CultureInfo.InvariantCulture) + "-");
                    var handler = new DownloadHandlerFile(path, requestedRange);
                    handler.removeFileOnAbort = false;
                    request.downloadHandler = handler;
                    _activeRequest = request;
                    var operation = request.SendWebRequest();
                    while (!operation.isDone && !_downloadPaused)
                    {
                        float requestProgress = request.downloadProgress;
                        if (requestProgress < 0f) requestProgress = 0f;
                        UpdateProgressText(path, file, Mathf.Clamp01(requestProgress));
                        yield return null;
                    }
                    if (_downloadPaused)
                    {
                        request.Abort();
                        _activeRequest = null;
                        yield break;
                    }

                    long response = request.responseCode;
                    _activeRequest = null;
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        if (requestedRange && response == 200)
                        {
                            // The host ignored Range. Discard its appended response and retry from byte zero.
                            try { File.Delete(path); } catch { }
                            continue;
                        }
                        if (requestedRange && response != 206)
                        {
                            _lastError = "Resume was rejected by the host (HTTP " + response + ").";
                        }
                        else if (File.Exists(path) && new FileInfo(path).Length == file.sizeBytes)
                        {
                            string actualHash = ComputeSha256(path);
                            if (string.Equals(actualHash, file.sha256, StringComparison.OrdinalIgnoreCase))
                            {
                                _lastFileSucceeded = true;
                                UpdateProgressText(path, file, 1f);
                                yield break;
                            }
                            _lastError = "SHA-256 mismatch for " + file.fileName + "; retrying a clean download.";
                            try { File.Delete(path); } catch { }
                        }
                        else
                        {
                            _lastError = "Downloaded size does not match the catalog for " + file.fileName + ".";
                        }
                    }
                    else
                    {
                        _lastError = request.error ?? ("HTTP " + response);
                    }
                }

                attempt++;
                if (attempt < MaxAttempts)
                    yield return new WaitForSecondsRealtime(Mathf.Min(16f, Mathf.Pow(2f, attempt - 1)));
            }

            if (!_downloadPaused && string.IsNullOrEmpty(_lastError)) _lastError = "All download retries were exhausted.";
        }

        private IEnumerator LoadAddressablesCatalog(List<HVContentPack> packs)
        {
            _addressablesCatalogReady = false;
            _internalIdToLocalUri.Clear();
            for (int p = 0; p < packs.Count; p++)
            {
                for (int f = 0; f < packs[p].files.Count; f++)
                {
                    HVRemoteFile file = packs[p].files[f];
                    if (string.IsNullOrWhiteSpace(file.addressablesInternalId)) continue;
                    string localPath = GetLocalPath(file.fileName);
                    if (localPath != null) _internalIdToLocalUri[file.addressablesInternalId] = new Uri(localPath).AbsoluteUri;
                }
            }

            AsyncOperationHandle<IResourceLocator> initialize = default(AsyncOperationHandle<IResourceLocator>);
            bool initializeFailed = false;
            try { initialize = Addressables.InitializeAsync(); }
            catch (Exception ex) { _lastError = ex.Message; initializeFailed = true; }
            if (initializeFailed) yield break;
            yield return initialize;
            if (initialize.Status != AsyncOperationStatus.Succeeded)
            {
                _lastError = "Addressables initialization failed.";
                yield break;
            }

            Addressables.ResourceManager.InternalIdTransformFunc = location =>
            {
                string localUri;
                return _internalIdToLocalUri.TryGetValue(location.InternalId, out localUri) ? localUri : location.InternalId;
            };

            string catalogPath = GetLocalPath(_catalog.addressablesCatalog.fileName);
            AsyncOperationHandle<IResourceLocator> handle = default(AsyncOperationHandle<IResourceLocator>);
            bool catalogLoadFailed = false;
            try { handle = Addressables.LoadContentCatalogAsync(new Uri(catalogPath).AbsoluteUri, false); }
            catch (Exception ex) { _lastError = ex.Message; catalogLoadFailed = true; }
            if (catalogLoadFailed) yield break;
            yield return handle;
            if (handle.Status == AsyncOperationStatus.Succeeded)
                _addressablesCatalogReady = true;
            else
                _lastError = "Addressables rejected the downloaded catalog.";
            Addressables.Release(handle);
        }

        private void PauseDownload()
        {
            if (_downloadCoroutine == null) return;
            _downloadPaused = true;
            if (_activeRequest != null && !_activeRequest.isDone) _activeRequest.Abort();
            SetStatus("Pausing… partial data will be kept for resume.");
            RefreshControls();
        }

        private void ResumeDownload()
        {
            if (_downloadCoroutine != null) return;
            _downloadPaused = false;
            StartDownload();
        }

        private void ConfirmDeletePacks()
        {
            if (_confirmPanel != null) return;
            _confirmPanel = CreateUiObject("DeleteConfirmation", _canvas.transform, typeof(RectTransform), typeof(Image));
            var rect = _confirmPanel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.12f, 0.38f);
            rect.anchorMax = new Vector2(0.88f, 0.62f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _confirmPanel.GetComponent<Image>().color = new Color(0.10f, 0.13f, 0.14f, 1f);
            CreateText(_confirmPanel.transform, "Delete downloaded packs from this device?", 24, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.45f), new Vector2(0.95f, 0.95f));
            CreateButton(_confirmPanel.transform, "Keep packs", new Vector2(0.06f, 0.08f), new Vector2(0.48f, 0.40f), CancelDelete);
            CreateButton(_confirmPanel.transform, "Delete", new Vector2(0.52f, 0.08f), new Vector2(0.94f, 0.40f), DeletePacks);
        }

        private void CancelDelete()
        {
            if (_confirmPanel != null) Destroy(_confirmPanel);
            _confirmPanel = null;
        }

        private void DeletePacks()
        {
            if (_downloadCoroutine != null) return;
            try
            {
                string root = Path.Combine(Application.persistentDataPath, ProductFolder);
                if (Directory.Exists(root)) Directory.Delete(root, true);
                _catalog = null;
                _addressablesCatalogReady = false;
                _internalIdToLocalUri.Clear();
                SetProgress(0f, "Downloaded packs deleted.");
                SetStatus("Packs deleted. A new catalog check is required before downloading again.");
            }
            catch (Exception ex)
            {
                SetStatus("Could not delete packs: " + ex.Message);
            }
            CancelDelete();
            RefreshControls();
        }

        private void LaunchNight1()
        {
            if (!_addressablesCatalogReady) return;
            StartCoroutine(LoadNightOne());
        }

        private IEnumerator LoadNightOne()
        {
            SetStatus("Loading Night 1…");
            var handle = Addressables.LoadSceneAsync("HV_Night1", LoadSceneMode.Single);
            yield return handle;
            if (handle.Status != AsyncOperationStatus.Succeeded)
                SetStatus("Night 1 scene key was not found in the hosted Addressables catalog.");
        }

        private void ShowCredits()
        {
            if (_creditsPanel != null) return;
            _creditsPanel = CreateUiObject("CreditsPanel", _canvas.transform, typeof(RectTransform), typeof(Image));
            var panelRect = _creditsPanel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.05f, 0.08f);
            panelRect.anchorMax = new Vector2(0.95f, 0.92f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            _creditsPanel.GetComponent<Image>().color = new Color(0.035f, 0.05f, 0.065f, 0.99f);
            CreateText(_creditsPanel.transform, "Credits & Licences", 32, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.98f));

            var contentText = new StringBuilder();
            if (_catalog != null && _catalog.credits != null && _catalog.credits.Count > 0)
            {
                contentText.AppendLine("Assets listed in the current hosted catalog:");
                contentText.AppendLine();
                for (int i = 0; i < _catalog.credits.Count; i++)
                {
                    HVAssetCredit credit = _catalog.credits[i];
                    if (credit == null) continue;
                    contentText.AppendLine(credit.name ?? "Unnamed asset");
                    contentText.AppendLine("Author: " + (credit.author ?? "not specified"));
                    contentText.AppendLine("Licence: " + (credit.licence ?? "not specified"));
                    if (!string.IsNullOrWhiteSpace(credit.sourceUrl)) contentText.AppendLine("Source: " + credit.sourceUrl);
                    if (!string.IsNullOrWhiteSpace(credit.notice)) contentText.AppendLine(credit.notice);
                    contentText.AppendLine();
                }
            }
            else
            {
                contentText.AppendLine("No third-party game assets are included in this bootstrap APK.");
                contentText.AppendLine();
                contentText.AppendLine("Credits and licence notices for remote packs will appear here after the owner approves the assets and publishes their attribution metadata.");
            }

            var viewport = CreateUiObject("CreditsViewport", _creditsPanel.transform,
                typeof(RectTransform), typeof(Image), typeof(Mask));
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0.06f, 0.22f);
            viewportRect.anchorMax = new Vector2(0.94f, 0.86f);
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.075f, 1f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var bodyObject = CreateUiObject("CreditsText", viewport.transform,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(ContentSizeFitter));
            var bodyRect = bodyObject.GetComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.offsetMin = new Vector2(14f, 0f);
            bodyRect.offsetMax = new Vector2(-14f, 0f);
            var body = bodyObject.GetComponent<Text>();
            body.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            body.fontSize = 18;
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.color = new Color(0.84f, 0.88f, 0.88f);
            body.text = contentText.ToString();
            var fitter = bodyObject.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.AddComponent<ScrollRect>();
            scroll.viewport = viewportRect;
            scroll.content = bodyRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.inertia = true;
            scroll.verticalNormalizedPosition = 1f;
            CreateButton(_creditsPanel.transform, "Close", new Vector2(0.25f, 0.07f),
                new Vector2(0.75f, 0.17f), CloseCredits);
        }

        private void CloseCredits()
        {
            if (_creditsPanel != null) Destroy(_creditsPanel);
            _creditsPanel = null;
        }

        private void SetQualityTier(string tier)
        {
            if (!IsQualityTier(tier)) return;
            _selectedQuality = tier;
            _addressablesCatalogReady = false;
            PlayerPrefs.SetString("HV_QualityTier", tier);
            PlayerPrefs.Save();
            ApplyQualityTier(tier);
            if (_catalog != null) UpdateCatalogSummary();
            RefreshControls();
        }

        private void ApplyQualityTier(string tier)
        {
            if (_qualityText != null) _qualityText.text = "Quality tier: " + tier + " — auto recommends " + RecommendQuality();
            string[] existing = QualitySettings.names;
            for (int i = 0; i < existing.Length; i++)
            {
                if (string.Equals(existing[i], tier, StringComparison.OrdinalIgnoreCase))
                {
                    QualitySettings.SetQualityLevel(i, true);
                    break;
                }
            }
        }

        private static bool IsQualityTier(string tier)
        {
            for (int i = 0; i < QualityTiers.Length; i++)
                if (string.Equals(QualityTiers[i], tier, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string RecommendQuality()
        {
            int ram = SystemInfo.systemMemorySize;
            int gpu = SystemInfo.graphicsMemorySize;
            if (ram < 4096 || gpu < 1024) return "Low";
            if (ram < 6144 || gpu < 2048) return "Medium";
            if (ram < 8192 || gpu < 4096) return "High";
            return "Ultra";
        }

        private void UpdateNetworkWarning()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
                SetProgress(_progressSlider != null ? _progressSlider.value : 0f, "Network unavailable.");
            else if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork)
                SetProgress(_progressSlider != null ? _progressSlider.value : 0f, "Mobile data detected — Wi-Fi is recommended for multi-GB downloads.");
        }

        private void RefreshControls()
        {
            bool hasCatalog = _catalog != null;
            bool running = _downloadCoroutine != null;
            bool hasContent = hasCatalog && GetSelectedPacks().Count > 0 && _catalog.addressablesCatalog != null;
            SetButtonEnabled(_downloadButton, hasContent && !running);
            SetButtonEnabled(_pauseButton, running && !_downloadPaused);
            SetButtonEnabled(_resumeButton, !running && _downloadPaused);
            SetButtonEnabled(_repairButton, hasContent && !running);
            SetButtonEnabled(_deleteButton, Directory.Exists(Path.Combine(Application.persistentDataPath, ProductFolder)));
            SetButtonEnabled(_launchButton, _addressablesCatalogReady);
        }

        private static void SetButtonEnabled(Button button, bool enabled)
        {
            if (button == null) return;
            button.interactable = enabled;
            var label = button.GetComponentInChildren<Text>();
            if (label != null)
                label.color = enabled ? new Color(0.92f, 0.94f, 0.92f, 1f) : new Color(0.58f, 0.62f, 0.62f, 1f);
        }

        private void UpdateProgressText(string path, HVRemoteFile file, float requestProgress)
        {
            long onDisk = ExistingBytes(path);
            long current = Math.Min(file.sizeBytes, onDisk);
            long done = Math.Min(_totalBytes, _completedBytes + current);
            float normalized = _totalBytes > 0 ? (float)done / _totalBytes : requestProgress;
            if (_progressSlider != null) _progressSlider.value = Mathf.Clamp01(normalized);
            float elapsed = Mathf.Max(0.1f, Time.realtimeSinceStartup - _downloadStartTime);
            double speed = done / elapsed;
            double eta = speed > 0 ? (_totalBytes - done) / speed : 0;
            string progress = FormatBytes(done) + " / " + FormatBytes(_totalBytes) +
                              " · " + FormatBytes((long)speed) + "/s · ETA " + FormatDuration(eta);
            if (_progressText != null) _progressText.text = progress;
        }

        private void SetProgress(float value, string text)
        {
            if (_progressSlider != null) _progressSlider.value = Mathf.Clamp01(value);
            if (_progressText != null) _progressText.text = text;
        }

        private void SetStatus(string value)
        {
            if (_statusText != null) _statusText.text = value;
            Debug.Log("[HOLLOWVEIL Bootstrap] " + value);
        }

        private void SaveCachedCatalog(string json)
        {
            try
            {
                string folder = Path.GetDirectoryName(CachedCatalogPath);
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(CachedCatalogPath, json);
            }
            catch (Exception ex) { Debug.LogWarning("[HOLLOWVEIL] Could not cache catalog: " + ex.Message); }
        }

        private string GetLocalPath(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || fileName != Path.GetFileName(fileName) ||
                fileName.Contains("..") || fileName.Contains("/") || fileName.Contains("\\")) return null;
            string root = Path.GetFullPath(ContentRoot);
            return Path.Combine(root, fileName);
        }

        private bool IsFileVerified(string path, HVRemoteFile file)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            try
            {
                var info = new FileInfo(path);
                if (info.Length != file.sizeBytes) return false;
                return string.Equals(ComputeSha256(path), file.sha256, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static long ExistingBytes(string path)
        {
            try { return !string.IsNullOrEmpty(path) && File.Exists(path) ? new FileInfo(path).Length : 0L; }
            catch { return 0L; }
        }

        private static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static long GetAvailableStorageBytes()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var statFs = new AndroidJavaObject("android.os.StatFs", Application.persistentDataPath))
                    return statFs.Call<long>("getAvailableBytes");
            }
            catch { return -1L; }
#else
            try
            {
                string root = Path.GetPathRoot(Application.persistentDataPath);
                return string.IsNullOrEmpty(root) ? -1L : new DriveInfo(root).AvailableFreeSpace;
            }
            catch { return -1L; }
#endif
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "unknown";
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024d && unit < units.Length - 1) { value /= 1024d; unit++; }
            return value.ToString("0.0", CultureInfo.InvariantCulture) + " " + units[unit];
        }

        private static string FormatDuration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return "--";
            TimeSpan span = TimeSpan.FromSeconds(Math.Min(seconds, 359999d));
            if (span.TotalHours >= 1) return ((int)span.TotalHours).ToString(CultureInfo.InvariantCulture) + "h " + span.Minutes + "m";
            if (span.TotalMinutes >= 1) return ((int)span.TotalMinutes).ToString(CultureInfo.InvariantCulture) + "m " + span.Seconds + "s";
            return span.Seconds + "s";
        }
    }
}
