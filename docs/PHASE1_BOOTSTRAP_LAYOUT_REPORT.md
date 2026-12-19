# Phase 1 — bootstrap-only Addressables BuildLayout attempt

## Run and source

- Tested commit: `251acfcc05af869d9fdca2fc4ecc29fa915e487a` on `arena/8230f123-hollowveil`.
- [GitHub Actions run 50349863904](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50349863904): **failed closed**.
- The runner sparse-checked out the bootstrap code, Unity configuration, ledger and empty approvals file only. No game model, texture, or audio files were checked out. Unity tooling/packages were used to run the build. No `HF_TOKEN` was requested or used.
- Asset ledger: 68 original records verified with all previous field values preserved; **60 `PENDING_APPROVAL`, 8 `BLOCKED`, 0 `APPROVED`**. The locked ghost and Sayuri records are `BLOCKED`. The approved-assets file remains empty.

## Actual non-secret Unity log results

```text
[HV_LAYOUT] mode=bootstrap-only; no game asset checkout; publication=disabled
[HV_LAYOUT] prebuild_entries=0
[HV_LAYOUT] addressables_build=success
[HV_LAYOUT] layout_location=unity/source/Library/com.unity.addressables/buildlayout.json
BuildFailedException: [HV_LAYOUT] Addressables build returned success but no fresh BuildLayout was generated.
[ERROR] Error: Unity aborted before completing: executeMethod method HOLLOWVEIL.EditorTools.HVBootstrapLayoutAudit.Run threw exception.
```

The Addressables build method reported success on the empty bootstrap-only settings, **but no fresh BuildLayout existed at the expected path**. The audit deliberately failed rather than accepting a stale or absent layout. The log shows zero pre-build entries; it does **not** establish why Unity did not write the layout.

- Actual BuildLayout location: **none produced**. Expected runner path: `unity/source/Library/com.unity.addressables/buildlayout.json`; it is not an artifact or a downloadable file.
- Real bundle count and dependency mapping: **unknown**, because there is no BuildLayout. Zero pre-build entries is not a measured bundle count.
- Raw/uncompressed and compressed bundle sizes, per-tier size and installed size: **not measured**. No compression ratio is assumed.
- Hosted size: **not rechecked in this run**. Do not infer hosted bytes from the empty local bootstrap build.
- Artifacts: GitHub Actions API returned `total_count: 0`. No content upload, release publication, or APK build was performed in this run.

## Tests and blockers

`python3 -m unittest discover -s tests -q`: **35 offline tests passed** with synthetic fixtures. They are not a real content-layout validation. Preflight still reports:

```text
BLOCKED: No approved assets: content build and publication are blocked
```

Before publication: identify why a bootstrap-only empty Addressables build produces no layout, obtain explicit owner approval for real assets with licence/source/size/preview, verify real BuildLayout explicit and implicit dependencies against the ledger and hashes, test the mapping/exporter in Unity, and confirm strict bundle size <200,000,000 bytes and credits. Upload is disabled; no empty catalog is a playable release. No Phase 2 work was started.

## One rerun — BuildLayout generation explicitly verified

- Tested commit: `d8b264cee9af0cc88afe6696f0cb4eaf1c52ace5`.
- [GitHub Actions run 50353722150](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50353722150): **failed closed**. Only this one rerun was performed for the request.
- Addressables 2.10.3 public `ProjectConfigData.GenerateBuildLayout` was already set to `true` before the earlier run. This rerun verified its value, set JSON format, removed any stale legacy layout, recorded prior timestamped report hashes, and searched both legacy and timestamped paths for a fresh file.

Actual non-secret log lines:

```text
[HV_LAYOUT] mode=bootstrap-only; no game asset checkout; publication=disabled
[HV_LAYOUT] prebuild_entries=0
[HV_LAYOUT] debug_build_layout_enabled=True; report_format=JSON
[HV_LAYOUT] stale_legacy_layout_removed=True
[HV_LAYOUT] existing_timestamped_reports=0
[HV_LAYOUT] addressables_build=success
[HV_LAYOUT] fresh_layout_candidates=0
BuildFailedException: [HV_LAYOUT] Addressables build returned success but no fresh BuildLayout was generated.
```

**Result:** no fresh layout file existed, so it could not be parsed and neither zero bundles nor zero assets can be asserted from a BuildLayout. Bundle count, actual raw/compressed bytes, per-tier/installed size and hosted size remain unmeasured. The run's API reports **0 artifacts**; no content was uploaded. APK build was skipped. Sparse checkout excluded game assets; no synthetic asset was created.

**Source-level explanation, not an observed internal runtime trace:** [Addressables 2.10.3 `BuildScriptPackedMode`](https://github.com/needle-mirror/com.unity.addressables/blob/2.10.3/Editor/Build/DataBuilders/BuildScriptPackedMode.cs) invokes the content pipeline only when `m_AllBundleInputDefs.Count > 0`, and schedules BuildLayout generation only if `extractData.BuildContext != null`. The empty bootstrap's zero entries are consistent with this path skipping layout generation. This is not proof of the internal value during this run; no real non-empty layout was tested.

The approval/content upload gate remains closed. `python3 -m unittest discover -s tests -q` passed **35 synthetic offline tests** before the rerun; they do not prove Unity dependency mapping. No Phase 2 work was performed.

## Bootstrap no-content handling

- Tested commit: `8adcb492a6ab8bc8e3f0ecd2d638087a4eaa5e1f`.
- [GitHub Actions run 50356290753](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50356290753): **success**, isolated bootstrap audit mode.

Actual log:

```text
[HV_LAYOUT] classification_self_test=passed; cases=4
[HV_LAYOUT] prebuild_entries=0
[HV_LAYOUT] debug_build_layout_enabled=True; report_format=JSON
[HV_LAYOUT] addressables_build=success
[HV_LAYOUT] fresh_layout_candidates=0
[HV_LAYOUT] local_bundle_files=0
[HV_LAYOUT] status=NO_ADDRESSABLE_CONTENT; layout=NOT_GENERATED; content_available=false; publication=disabled
```

The absence of a BuildLayout is now accepted **only** when the bootstrap has zero entries and a local scan finds no bundle files. The four Unity-executed classification cases also check that a nonzero entry or local bundle requires a layout, and a present layout is parsed. The content dependency validator remains separate and fail-closed; its 35 offline tests use synthetic inputs. Real content BuildLayout mapping is still unverified.

The regular debug APK workflow is not gated on the optional layout diagnostic; the `bootstrap_layout_audit=true` run deliberately skipped the regular APK job to avoid building/uploading artifacts in this no-upload diagnostic. **No APK was built during this run.** Normal APK execution remains available in regular workflow mode; that mode was not run or retested here. Content-audit and publication jobs were not run; the upload gate remains closed. The Actions API reports zero artifacts; no HF or GitHub content upload or hosted-size recheck occurred.

## Phase 1 handoff classification — diagnostic only

Run `50356290753` is recorded as **NO_ADDRESSABLE_CONTENT**, not as a real BuildLayout verification and not as an APK artifact. Unity ran the empty-bootstrap diagnostic and its four classification checks; no BuildLayout was generated. The 35 offline synthetic tests are not Unity or real-content dependency tests. Real asset-to-bundle mapping remains unverified.

No new APK is requested or built by this report update. If a new APK is needed, run the normal **HOLLOWVEIL Debug APK** workflow separately and report that run's measured APK size and SHA-256; do not reuse the diagnostic run as its artifact. No APK size or SHA-256 was measured in this diagnostic.

**Content upload gate: CLOSED.** Before any real asset build, download or content upload, the requested prerequisites are an explicitly approved asset list and an actual BuildLayout/dependency audit. How to obtain the first real layout without a real asset build remains an unresolved sequencing blocker; do not bypass it. Never equate the empty-bootstrap diagnostic with approval to fetch or publish content. No host recheck was done during this report update.

## Normal Debug APK bootstrap verification

- [Normal Debug APK run 50519861754](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50519861754) built GitHub branch HEAD `bcad694d4617e250376b453130f2823116a6419d`: **success**. At invocation the sandbox's local Git HEAD was the older base `0824458`; the GitHub branch HEAD was verified and used. The local branch was then fast-forwarded without overwriting the working changes.
- Legal preflight and Unity Android build passed. Report says `Result: Succeeded`, `Errors: 0`, `Warnings: 1`; warning details have not been independently examined. Diagnostic-only and tag-publication jobs were skipped.
- `HOLLOWVEIL-Debug-APK` artifact contains `HOLLOWVEIL_debug_artifacts.zip`, which contains **`HOLLOWVEIL_debug.apk`**, `build-report.txt`, `build-size-report.txt`, and `Editor.log`. [Read-only inspection run 50520733336](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50520733336) downloaded the APK artifact to its GitHub runner, verified the APK is a valid ZIP containing `AndroidManifest.xml`, and independently streamed its byte count and SHA-256; it did not upload an artifact.
- APK size: **86,237,503 bytes** (<100,000,000 bytes: PASS). SHA-256: `ad63c5c5a065c819406702de4d38eaa0bb02d09a7374bf5afe0787a271d0ac90`.
- Direct artifact download from this sandbox failed with EOF at GitHub's artifact storage; the runner inspection succeeded instead. The ZIP artifact is retained for three days by the build workflow.
- Physical phone test: **NOT PERFORMED**. No access to the user's phone. Status text, disabled buttons, installation and runtime behavior are **unverified**; build success does not establish them.
- This is bootstrap-only, not a playable map, a 6 GB content proof, or a real content BuildLayout. Hosted content was not rechecked; the user's 0-byte statement is not an independent measurement. No game content download, content upload, or release tag was created; content publication gate remains closed. No Phase 2 work was started.

## Metadata-only catalog publication attempt

- Owner authorized only a metadata-only HF `catalog.json`, with `packs: []`, `addressablesCatalog: null`, `credits: []` and the configured HF/GitHub HTTPS base URLs; this is not approval to publish assets or bundles.
- Local payload: `unity/content/bootstrap-empty-catalog.json`. It is a repository metadata file, **not a published HF catalog**. The APK source endpoint configuration already names the requested HF URL and GitHub Releases fallback; actual phone network behavior has not been verified.
- [Publication attempt 50521608796](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521608796) failed before making a publication attempt: `HF_TOKEN is not configured for this workflow; no publication attempted.` No secret value was requested, printed or recorded. The one-time publishing job was removed afterward. Public HF state was not rechecked; do not infer hosted size or existence from this failure.
- Code inspection found an empty parsed catalog would not explicitly display the requested no-content status. `HVBootstrapController.UpdateCatalogSummary` now sets `No content packs available yet.` for zero packs. Its existing controls require selected packs and an Addressables catalog for download and require a ready Addressables catalog for launch. These are code observations, **not runtime or phone-test results**.
- Updated [normal APK build 50521654786](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521654786) on `6361fd0d4c2f13b737e47c445b15020bd9fbc2dc` succeeded (0 errors, 1 warning). Independent [artifact inspection 50522582086](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50522582086) confirmed `HOLLOWVEIL_debug.apk` is an APK ZIP containing `AndroidManifest.xml`: **86,230,403 bytes**, SHA-256 `b71fd07651c56fbcf402de5f69874d54286fc44901313ca802036560c0a5df24`; build report, size report and Editor.log were also included. Inspector downloaded the APK artifact to a GitHub runner; it did not upload another artifact. The temporary inspector was removed.
- 35 offline synthetic tests passed; they are not a Unity runtime fetch test. HF publication, public fetch, actual APK runtime state and physical phone status/buttons remain **UNTESTED**. No game asset/bundle download or upload, real content build, release tag, or real BuildLayout occurred. Content upload gate remains closed and Phase 2 was not started.

## Metadata-only HF catalog publication and APK test

- [Publication run 50526687753](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50526687753) **succeeded**. It published only `catalog.json` to the authorized public HF dataset; it did not upload game assets or bundles. Anonymous public fetch in that job returned **HTTP 200, 333 bytes**, matching `unity/content/bootstrap-empty-catalog.json`, with `packs: []`, `addressablesCatalog: null`, and `credits: []`. HF and configured GitHub Releases HTTPS base URLs are included. This is metadata size, not hosted game-content size. The GitHub fallback catalog was not published or tested.
- APK endpoint config specifies the same primary HF catalog URL. Tested exact APK from [build 50521654786](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521654786), **86,230,403 bytes**, SHA-256 `b71fd07651c56fbcf402de5f69874d54286fc44901313ca802036560c0a5df24`. APK was retrieved to the runner for testing; no new APK was built or uploaded.
- APK runtime fetch test **did not pass and remains unverified**. In [emulator run 50528579553](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50528579553), the APK installed on a fresh Android 11 x86_64 emulator with ARM64 support, but the Unity process crashed before the expected screen. Exact non-secret log: `pid: 5780, tid: 5919, name: UnityMain >>> com.hollowveil.ninthfloor <<<`, `ABI: 'x86_64'`, `signal 4 (SIGILL), code -6 (SI_TKILL ...)`; foreground returned to launcher. The no-content status, catalog version and button states were not observed. This emulator failure does not establish behavior on a physical ARM64 phone.
- Earlier emulator attempts [50526778305](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50526778305) and [50527074402](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50527074402) failed due to test-script execution; [50527335484](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50527335484) confirmed install only. [50527631868](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50527631868) and [50528128598](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50528128598) did not observe the target UI; [50527011306](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50527011306) failed while attempting a log summary. No emulator screenshot/artifact was uploaded.
- Physical phone test has not occurred. The only confirmed fetch was the public HTTP check, **not an APK fetch**. No real BuildLayout or content build was performed; game asset upload gate remains closed. One-time publisher and emulator workflow/script removed after the attempts; no GitHub release tag was created. Stop at Phase 1.
