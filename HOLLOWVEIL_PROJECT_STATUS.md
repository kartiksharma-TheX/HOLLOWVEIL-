# HOLLOWVEIL Project Status — Phase 1 snapshot

**Snapshot date:** 17 December 2026  
**Current phase:** 1 — Validate & Bootstrap  
**Phase result:** **BLOCKED / NOT COMPLETE.** No phase 2 work is authorized by this snapshot; stop here and wait for the owner's OK.

## Source of truth and dated amendments

The active story/design source is **HOLLOWVEIL_AKAI_ONNA_REDESIGN.md v2.0** plus the latest owner instructions. HOLLOWVEIL remains set in rainy Bombay, June 1998. Do not present a modern/Western outfit as Bombay 1998 clothing.

- **17 Dec 2026 — Visual-quality amendment:** hyper-real visuals everywhere; the earlier minimalism cut list applies to gameplay systems only. This phase changes no story beats or gameplay verbs.
- **17 Dec 2026 — Asset/legal amendment:** only CC0, CC-BY, MIT, or individually cleared assets; preview, source URL, licence, file size, and owner approval are required before each external download/import. Maintain `unity/legal/ASSET_LEDGER.csv` and an in-game credits screen. No ripped assets.
- **17 Dec 2026 — Locked ghost gate:** `lxh_ghost_final.glb` remains **TO CONFIRM**. Do not host publicly or ship. Its source bytes were preserved unchanged in a private workspace quarantine; a SHA-256 lock record is in `unity/legal/ENTITY_ASSET_LOCK.json`.
- **17 Dec 2026 — Sayuri exclusion:** supplied FBX provenance points to `DOAX3 - Sayuri`; it is blocked and excluded from all builds pending rights. No re-upload or use.
- **17 Dec 2026 — Phase 1 APK scope:** the debug APK build method now selects a bootstrap-only scene, not the Chapter 1 environment. Remote game content is intended to be Addressables-delivered; no chapter content or assets are being claimed as complete.

## What changed in this Phase 1 pass

- Reworked `.github/workflows/build-android-apk.yml` to build a Unity 6 Android ARM64 development APK only; use GameCI `unity-builder@v6.0.1` with CLI `v0.1.82`; serialize Personal-seat activation; read `UNITY_EMAIL` and `UNITY_PASSWORD` only from encrypted GitHub Actions secrets; skip pull-request builds; include a legal preflight; upload a three-day artifact; emit APK size/report/log data; publish only from a `v*` tag when repo variable `HV_RELEASE_APPROVED=true` is set after testing.
- Added Addressables `2.10.3` to `unity/source/Packages/manifest.json` (listed by Unity for the 6000.3 package line; still needs a real Unity compile).
- Added a bootstrap scene builder, runtime downloader/catalog UI, HTTPS fallback endpoint template, an unpublished catalog schema template, and a Credits & Licences screen that reads catalog attribution metadata. Code includes a 200,000,000-byte per-bundle limit, SHA-256 checks, retry/backoff, range-resume, free-space and cellular warnings, progress/speed/ETA, tier selection, Verify/Repair, Delete Packs, and Addressables catalog loading. **These files are uncompiled and untested.**
- Added `HV_GHOST_LICENSE_CONFIRMED` + `HV_INCLUDE_LOCKED_ENTITY` opt-ins plus the SHA-256 check; the default build path does not load the locked GLB. Disabled the old ghost and Sayuri fetch scripts and removed Sayuri construction from the scene path. PBR texture import is gated pending per-asset review.
- Moved the ghost GLB and Sayuri folder out of `unity/source` into a private workspace quarantine. The locked ghost was SHA-256 checked before and after the move; the hash remains `5de2929de320b1691f0c4293fe3919782f2fd29894cd89ea6d996a38fcf348f6` (12,966,028 bytes). The source asset was not edited or re-uploaded.
- Updated `unity/legal/ASSET_LEDGER.csv` to mark the blocked/pending assets, added `ENTITY_ASSET_LOCK.json`, and replaced inaccurate build claims in `README.md`.

## Validation results

| Check | Result |
|---|---|
| Unity Editor compile | **Not run** — Unity Editor is not installed in this workspace |
| .NET/C# compiler | **Not run** — `dotnet` is not installed; Unity compilation remains required |
| GitHub Actions | **Not run** — no authenticated GitHub session/repository in this workspace |
| Workflow YAML / embedded shell | Parsed; both workflows are valid YAML and all embedded `run` blocks pass `bash -n`; workflows were not executed |
| Python utilities | All 7 scripts passed in-memory syntax compilation; none were run against external hosts |
| Asset ledger / JSON | CSV has 68 asset rows with consistent 12 columns; four project JSON files parse |
| C# structural check | Delimiters are balanced in four inspected files; this is not a C# or Unity compile |
| Code-only ZIP | 76 source entries; restricted binaries and private quarantine excluded; archive size/hash are reported with the Drive deliverable |
| APK output | **None produced** |
| APK size target (<100 MB (100,000,000 bytes)) | **Unverified** |
| Android signing | No owner keystore secret is configured; the target is a debug-signed sideload APK only |
| Addressables content build | **Not run** — no Addressables groups/content bundles have been built |
| Remote catalog / host upload | **Not configured** — `OWNER` placeholders remain; no HF or Releases content exists |
| Phone performance | **Not measured** — requires a physical Android device |
| External asset downloads in this pass | **None** |
| Locked ghost hash | **Verified** before and after quarantine move; bytes preserved |

## Content size and performance

| Deliverable | Size/status |
|---|---|
| Debug APK | Not produced; <100 MB (100,000,000 bytes) target not verified |
| Core + Night 1 Addressables bundles | Not built; no file sizes available |
| Low / Medium / High / Ultra content packs | Not built; no size table available |
| Total hosted content | 0 bytes hosted by this phase; the 1.5–3 GB/device target is not measured or met yet |
| Device FPS / memory / load time | Not measured |

## Blockers to finish Phase 1

1. **GitHub account/repository access:** `gh auth status` is unauthenticated and GitHub connector access is unavailable in this session. No repo was created, no source was pushed, and no Action can be run here. The owner must decide public vs private; public gives free standard runners but makes code public, while private Free has a monthly compute allowance and the same 500 MB shared artifact/Packages storage limit.
2. **Unity Personal CI secrets:** the owner must add `UNITY_EMAIL` and `UNITY_PASSWORD` in GitHub Actions Secrets. Never send these in chat. GameCI's account-based Personal-seat activation is a candidate no-PC route, but is unverified here and may be blocked by Unity 2FA/device verification.
3. **Host identity:** the Hugging Face dataset and GitHub content-release URLs need the owner's account/repository names. The catalog endpoints in source are placeholders. Cloudflare R2 has not been selected or used.
4. **Build/QA:** first Unity 6000.3.30f1 Android CI run must compile; then the APK must be measured against 100 MB (100,000,000 bytes) and tested on an Android phone. The current C# downloader has not passed this gate.
5. **Content:** no Addressables groups, Night 1 scene pack, or content catalogue has been built or hosted; the Credits & Licences UI is code-only and unverified, and no licensed period-appropriate cast pack is available.
6. **Signing:** no stable Android keystore secret is configured; the Phase 1 target is debug-signed for testing, not a production signing identity.

## Hosting and cost references checked

- GitHub Actions billing and included usage: https://docs.github.com/en/actions/concepts/billing-and-usage
- GitHub plan billing: https://docs.github.com/en/billing/concepts/product-billing/github-actions
- Actions limits: https://docs.github.com/en/actions/reference/limits
- GameCI Unity activation guidance: https://game.ci/docs/github/activation/
- GameCI Unity Builder releases: https://github.com/game-ci/unity-builder/releases
- GameCI CLI Personal activation work: https://github.com/game-ci/cli/pull/246
- Unity 6000.3 Addressables package list: https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-addressables

## Stop condition

Phase 1 is not signed off. Do not move to Phase 2 until the bootstrap compiles in Actions, produces a measured APK under 100 MB (100,000,000 bytes), the content catalog/hosting decision is supplied, and the owner gives an explicit OK to continue.
