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
