# HOLLOWVEIL AI handoff — dependency dry run

## Earlier snapshot and security (historical; see latest update below)

- Branch: `arena/8230f123-hollowveil`.
- Current HEAD / base commit: `0824458d01ac3937f05d87c2a2d3247b0c021008`. **The changes listed below are uncommitted**, so this SHA does not contain them and is not a new work commit.
- Approval list: `unity/content/approved-assets.json` contains **0** entries. The actual ledger has no `approval_status` column; no column was added and no asset was auto-approved.
- Content publication: no asset upload or download was performed during this handoff turn. Hosted game content remains **0 bytes**, as previously reported; that figure was not independently checked on the host in this turn. No token was requested, read or recorded.
- Scope: no content upload, no release creation, no APK build and no Unity run in this handoff turn.

## Earlier BuildLayout / mapping status (historical; see latest update below)

**No real Unity Addressables BuildLayout has been generated for this work.** The exporter and Unity content-build workflow are not compiled or verified in Unity. All 34 offline tests used synthetic files and synthetic records. No real approved asset-to-bundle mapping exists. Real asset names, sizes, source hashes, licences/credits, bundle hashes and total built bytes are **unavailable**, not measured as zero.

Preflight result: `BLOCKED: No approved assets: content build and publication are blocked`.

### Synthetic mapping fixture — not real game content or an approval

The `test_report_has_asset_hash_licence_and_bundle_hash` test creates the following temporary synthetic bytes; its result demonstrates report shape only:

| Item | Synthetic value |
|---|---|
| Bundle | `core.bundle`; 6 bytes; SHA-256 `1e6ed65d77d6364eeaed5a745ba5c4985ae2b700dd85d7cf7f027bdf294a33fc` |
| Mapped asset | `Assets/art.bin`; fixture ID `ID1`; name `Artwork`; 5 bytes; SHA-256 `d59386e0ae435e292fbe0ebcdb954b75ed5fb3922091277cb19f798fc5d50718` |
| Fixture licence / credit | `CC0` / `No attribution required` — fabricated test metadata, not a real asset licence |
| Inclusion | explicit; fixture ledger status `APPROVED` — test-only, not owner approval |
| Synthetic bundle total | 6 bytes; **not hosted content** |

## Test names and results

Command: `python3 -m unittest discover -s tests -v`. Result: **34 tests passed**, no failures. Captured output:

```text
test_asset_changed_after_approval_rejected (test_build_layout.BuildLayoutTest.test_asset_changed_after_approval_rejected) ... ok
test_duplicate_bundle_rejected (test_build_layout.BuildLayoutTest.test_duplicate_bundle_rejected) ... ok
test_empty_approval_rejected (test_build_layout.BuildLayoutTest.test_empty_approval_rejected) ... ok
test_empty_layout_rejected (test_build_layout.BuildLayoutTest.test_empty_layout_rejected) ... ok
test_exact_bundle_limit_rejected_without_allocating_data (test_build_layout.BuildLayoutTest.test_exact_bundle_limit_rejected_without_allocating_data) ... ok
test_implicit_asset_also_must_be_approved (test_build_layout.BuildLayoutTest.test_implicit_asset_also_must_be_approved) ... ok
test_incomplete_layout_rejected (test_build_layout.BuildLayoutTest.test_incomplete_layout_rejected) ... ok
test_layout_file_size_mismatch_rejected (test_build_layout.BuildLayoutTest.test_layout_file_size_mismatch_rejected) ... ok
test_ledger_id_missing_rejected (test_build_layout.BuildLayoutTest.test_ledger_id_missing_rejected) ... ok
test_locked_ghost_and_sayuri_rejected (test_build_layout.BuildLayoutTest.test_locked_ghost_and_sayuri_rejected) ... ok
test_missing_ledger_status_rejected (test_build_layout.BuildLayoutTest.test_missing_ledger_status_rejected) ... ok
test_pending_and_blocked_rejected (test_build_layout.BuildLayoutTest.test_pending_and_blocked_rejected) ... ok
test_report_has_asset_hash_licence_and_bundle_hash (test_build_layout.BuildLayoutTest.test_report_has_asset_hash_licence_and_bundle_hash) ... ok
test_unapproved_even_if_ledger_is_approved (test_build_layout.BuildLayoutTest.test_unapproved_even_if_ledger_is_approved) ... ok
test_unknown_inclusion_kind_rejected (test_build_layout.BuildLayoutTest.test_unknown_inclusion_kind_rejected) ... ok
test_unknown_unity_builtin_asset_rejected (test_build_layout.BuildLayoutTest.test_unknown_unity_builtin_asset_rejected) ... ok
test_unlisted_bundle_rejected (test_build_layout.BuildLayoutTest.test_unlisted_bundle_rejected) ... ok
test_bad_sha_blocked (test_content_catalog.CatalogTest.test_bad_sha_blocked) ... ok
test_bundle_exact_limit_rejected (test_content_catalog.CatalogTest.test_bundle_exact_limit_rejected) ... ok
test_empty_catalog_blocked (test_content_catalog.CatalogTest.test_empty_catalog_blocked) ... ok
test_filename_traversal (test_content_catalog.CatalogTest.test_filename_traversal) ... ok
test_host_order (test_content_catalog.CatalogTest.test_host_order) ... ok
test_missing_credits_blocked (test_content_catalog.CatalogTest.test_missing_credits_blocked) ... ok
test_valid (test_content_catalog.CatalogTest.test_valid) ... ok
test_blocks_changed_asset (test_content_preflight.PreflightTest.test_blocks_changed_asset) ... ok
test_blocks_ghost_hash_even_under_other_name (test_content_preflight.PreflightTest.test_blocks_ghost_hash_even_under_other_name) ... ok
test_blocks_missing_preview (test_content_preflight.PreflightTest.test_blocks_missing_preview) ... ok
test_blocks_path_traversal (test_content_preflight.PreflightTest.test_blocks_path_traversal) ... ok
test_blocks_sayuri_name (test_content_preflight.PreflightTest.test_blocks_sayuri_name) ... ok
test_blocks_unapproved_licence (test_content_preflight.PreflightTest.test_blocks_unapproved_licence) ... ok
test_empty_is_blocked (test_content_preflight.PreflightTest.test_empty_is_blocked) ... ok
test_ledger_must_match (test_content_preflight.PreflightTest.test_ledger_must_match) ... ok
test_requires_owner_approval (test_content_preflight.PreflightTest.test_requires_owner_approval) ... ok
test_valid_record (test_content_preflight.PreflightTest.test_valid_record) ... ok

----------------------------------------------------------------------
Ran 34 tests in 0.029s

OK
```

## Changed files in this working tree

The following include existing earlier uncommitted changes on this branch and this handoff. No commit was created for this request:

- `.github/workflows/content-preflight.yml`
- `.gitignore`
- `HOLLOWVEIL_AI_HANDOFF.md`
- `docs/CONTENT_CATALOG_SCHEMA.md`
- `docs/CONTENT_DEPENDENCY_DRY_RUN.md`
- `docs/CONTENT_PUBLISHING_STATUS.md`
- `tests/test_build_layout.py`
- `tests/test_content_catalog.py`
- `tests/test_content_preflight.py`
- `tools/ci/validate_build_layout.py`
- `tools/ci/validate_content_catalog.py`
- `tools/ci/validate_content_plan.py`
- `unity/content/approved-assets.json`
- `unity/content/catalog.template.json`
- `unity/source/Assets/Editor/HVContentDependencyAudit.cs`
- `unity/source/Assets/Resources/HVBootstrapEndpoints.json`
- `unity/source/Assets/Scripts/Bootstrap/HVBootstrapController.cs`

## Remaining blockers

1. Every real asset needs source, licence, size, preview and explicit owner approval, recorded in both the ledger and approval list. Ghost `lxh_ghost_final.glb` remains locked; Sayuri remains blocked.
2. Ledger needs an `approval_status` column before validation can proceed. If added, set **every existing row** to `PENDING_APPROVAL` initially; never auto-approve an asset. `BLOCKED` records must remain blocked in substance and cannot be shipped.
3. Test the Unity exporter against an approved project and verify explicit/implicit bundle coverage, generated layout and physical bundle-root assumptions; unknown package/built-in/script data fails closed. The Unity code and GitHub workflow have not been tested for this content pipeline.
4. No validated real content catalog, real 200 MB bundle measurements, HF dataset write test or GitHub Release mirror exists. Upload/publisher automation is not implemented; empty catalog is not playable.
5. Phone performance, content download, and gameplay have not been tested. The earlier bootstrap-only APK is not a content release.

See `docs/CONTENT_DEPENDENCY_DRY_RUN.md` and `docs/CONTENT_PUBLISHING_STATUS.md` for details.

## Updated content budget and measurement policy

- The **~6 GB target is the approved remote content library**, not the APK or Git repository. The per-device tier target is roughly **1.5–3 GB**. Both are goals, not measured sizes or requirements to pad files.
- The existing fail-closed bundle rule is **strictly less than 200,000,000 bytes**, which is stricter than the requested maximum. Actual per-bundle sizes are not yet measured.
- After a real approved build and deployment, separately report measured raw/uncompressed data, actual compressed files and format, per-tier downloads with shared dependencies counted once, hosted bytes verified on each host, and installed bytes measured on-device. Do not invent estimates, equate local bundle size to compressed/installed size, or count the mirror as additional unique library content.
- The dry-run validator now reports locally measured unique approved source bytes and bundle file bytes separately, and returns unknown/null for unmeasured raw build, compressed build, per-tier, hosted and installed bytes. Synthetic fixture results are not real data.
- New offline check `test_reports_only_measured_sizes` passed. The current suite is **35 synthetic tests passed**; the 34-test output above records the previous run. No real Unity BuildLayout exists for this content, and the upload gate remains closed.
- Only individually approved ledger entries may pass. The locked ghost, Sayuri and pending/missing status remain blocked. No HF/GitHub content upload until real dependency mapping, licences/credits, hashes and owner approval are verified.

## Phase 1 bootstrap-only Unity attempt (later update)

The earlier statement that no Unity attempt had occurred is historical. Actual GitHub Actions run [50349863904](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50349863904), tested commit `251acfcc05af869d9fdca2fc4ecc29fa915e487a`, sparse-checked out bootstrap code only and ran Unity. Its empty Addressables build reported success, but no fresh BuildLayout existed at `unity/source/Library/com.unity.addressables/buildlayout.json`, so the audit failed closed. Zero prebuild entries; bundle count, real dependency mapping, raw/compressed/installed sizes and hosted size were not measured. No content artifact/upload or APK was produced. Ledger now has `approval_status`: 60 PENDING_APPROVAL, 8 BLOCKED, 0 APPROVED; original field values were verified unchanged. The 35 tests remain synthetic. Full report: `docs/PHASE1_BOOTSTRAP_LAYOUT_REPORT.md`.

## Bootstrap layout generation rerun

Run [50353722150](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50353722150), tested commit `d8b264cee9af0cc88afe6696f0cb4eaf1c52ace5`, confirmed `GenerateBuildLayout=True`, JSON format, no stale legacy layout, no previous timestamped reports and zero prebuild entries. Addressables returned success, but **zero fresh BuildLayout candidates** were found, and the audit failed closed. No layout could be parsed, so real asset/bundle counts and sizes remain unknown; no artifacts or content uploads. See `docs/PHASE1_BOOTSTRAP_LAYOUT_REPORT.md` for log and qualified source-level explanation. The upload gate remains closed.

## NO_ADDRESSABLE_CONTENT handling

At tested commit `8adcb492a6ab8bc8e3f0ecd2d638087a4eaa5e1f`, isolated bootstrap run [50356290753](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50356290753) succeeded: `prebuild_entries=0`, `fresh_layout_candidates=0`, `local_bundle_files=0`, `status=NO_ADDRESSABLE_CONTENT`, `content_available=false`, and `publication=disabled`. Four Unity-executed classification self-tests passed. No layout was generated, so the result is not a real content dependency map. The regular APK job was deliberately skipped in this diagnostic mode to avoid uploads; it is not blocked by the no-content status in normal mode. No APK or content artifact was produced; normal APK mode was not rerun. Content upload remains closed. See the latest section of `docs/PHASE1_BOOTSTRAP_LAYOUT_REPORT.md`.

## Phase 1 clarification

`50356290753` is solely a **NO_ADDRESSABLE_CONTENT diagnostic**: it produced neither a real BuildLayout verification nor an APK artifact. Four Unity classification checks passed, but the 35 synthetic offline tests are not real Unity content/dependency tests. A new APK, if requested, needs a separate normal Debug APK run and its own measured size and SHA-256. The content upload gate remains CLOSED; real asset build, download and upload require both an explicit approval list and an actual BuildLayout/dependency audit. Obtaining the first real layout without a real asset build is an unresolved sequencing blocker. No host recheck was performed for this clarification.

## Latest normal Debug APK bootstrap build

[Normal run 50519861754](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50519861754) succeeded on GitHub branch HEAD `bcad694d4617e250376b453130f2823116a6419d`; at invocation the local sandbox HEAD still showed older base `0824458`, so it was fast-forwarded afterward without overwriting work. Its artifact's real `HOLLOWVEIL_debug.apk` was independently inspected in [read-only run 50520733336](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50520733336): **86,237,503 bytes**, SHA-256 `ad63c5c5a065c819406702de4d38eaa0bb02d09a7374bf5afe0787a271d0ac90`; valid ZIP containing AndroidManifest.xml, size target PASS. Artifact also contains `build-report.txt`, `build-size-report.txt` and `Editor.log`; report says `Result: Succeeded`, `Errors: 0`, `Warnings: 1` (warning details not independently examined). Direct sandbox artifact download failed EOF, but a GitHub runner fetched the APK artifact solely for inspection. Physical phone installation, status text and disabled-button behavior are **NOT TESTED**. No game content was downloaded/uploaded and no tag was created; hosted size not rechecked; no real BuildLayout or playable content verified. Gate remains closed, Phase 2 awaits owner approval. Details: `docs/PHASE1_BOOTSTRAP_LAYOUT_REPORT.md`.

## Metadata-only catalog request — blocked before publication

[Attempt 50521608796](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521608796) stopped at `HF_TOKEN is not configured for this workflow; no publication attempted.` The owner authorized **only** empty metadata, not game assets. `unity/content/bootstrap-empty-catalog.json` is the prepared local payload; it is not published. One-time publication workflow was removed; public HF state and hosted size were not rechecked. Owner may configure an existing HF publishing secret through GitHub Actions settings, never chat; re-create a narrowly scoped one-time publisher and verify remote state before attempting the explicitly authorized metadata-only upload. Asset upload gate remains closed.

Source endpoint configuration already matches the requested HF/GitHub URLs. Fixed empty-catalog status to `No content packs available yet.`; source guards download/launch but phone behavior remains untested. [Normal APK run 50521654786](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521654786) succeeded on `6361fd0d4c2f13b737e47c445b15020bd9fbc2dc`, 0 errors/1 warning. [Read-only artifact inspection 50522582086](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50522582086) found `HOLLOWVEIL_debug.apk` 86,230,403 bytes, SHA-256 `b71fd07651c56fbcf402de5f69874d54286fc44901313ca802036560c0a5df24`, plus build report, size report and Editor.log. The inspector was removed. Runtime catalog fetch, actual status/buttons and phone test remain unverified. 35 offline synthetic tests passed, not Unity runtime tests. No real content build, asset upload/download or release tag; no Phase 2.

## Metadata-only HF publication succeeded; APK runtime unverified

[50526687753](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50526687753) uploaded only the authorized empty `catalog.json` to the public HF dataset; anonymous fetch HTTP 200, 333 metadata bytes, exact expected JSON (`packs: []`, null Addressables catalog, empty credits, both configured HTTPS base URLs). GitHub Releases fallback was not published/tested. This is not a game-content or real BuildLayout publication. No bundle/asset uploaded; content upload gate stays closed. HF hosting sizes beyond this metadata were not rechecked.

Actual APK from [50521654786](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50521654786) (86,230,403 bytes, SHA-256 `b71fd07651c56fbcf402de5f69874d54286fc44901313ca802036560c0a5df24`) installed in Android 11 x86_64/ARM64-support emulator; [runtime run 50528579553](https://github.com/kartiksharma-TheX/HOLLOWVEIL-/actions/runs/50528579553) then observed `UnityMain` SIGILL on x86_64 and return to launcher. **APK catalog fetch, no-content status and disabled-button behavior remain unverified**, as does physical phone behavior. The public HTTP fetch was not an APK test. Earlier emulator/test harness attempts are listed in the Phase 1 report. One-time publisher and emulator scripts were removed; no tag/Phase 2.
