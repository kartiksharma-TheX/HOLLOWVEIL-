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
