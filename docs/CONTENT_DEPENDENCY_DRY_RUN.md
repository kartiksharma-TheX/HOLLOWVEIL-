# Addressables dependency mapping — dry run

**Result: BLOCKED. Nothing built or uploaded.**

- Real approved asset records: **0** (`unity/content/approved-assets.json` is empty).
- The current `unity/legal/ASSET_LEDGER.csv` also lacks the required `approval_status` column; no approval status has been invented.
- Actual Unity BuildLayout: **not generated**. The Unity exporter and workflow have not been compiled or run in Unity with real approved content.
- Real bundle-to-asset mapping, asset sizes/hashes/licences/credits, bundle sizes/hashes and total built size: **unavailable**, not zero or verified.
- Hosted game content: **0 bytes**, per project status. No hosting or download test was run.
- Exact preflight result: `BLOCKED: No approved assets: content build and publication are blocked`.

## Offline tests

`python3 -m unittest discover -s tests -v`: **34 tests passed**, using synthetic bytes and synthetic records only. Tests cover explicit and implicit asset matching, missing approval and missing ledger ID/status, PENDING/BLOCKED, locked ghost and Sayuri, changed asset hashes, unknown paths, missing/duplicate/unlisted bundles, layout size mismatch, the strict 200,000,000-byte boundary, hash reporting, host order, and missing credits.

## Implementation and limits

The Unity editor code asks Addressables to generate a fresh BuildLayout, reads both explicit and implicit entries, and emits an intermediate mapping. The offline gate requires an independently approved source file and matching ledger row for every exported asset and checks the physical bundles and strict byte cap. It produces names, sizes, SHA-256, licences/credits, bundle membership and totals only when validation succeeds. Unknown Unity/package assets and script-bearing bundle files fail closed rather than being assumed safe. The workflow has no upload step.

This is an offline-tested implementation, **not a verified Unity build or a guarantee of a playable release**. Before relying on it, exercise the exporter and its bundle-root assumptions against a real, individually approved Addressables content set. The derived records/fixtures are not approvals for any asset.

## Updated size policy

The planning target is ~6 GB of approved remote library content, not APK or repository size; per-device tier goal is roughly 1.5–3 GB. Raw build, compressed, per-tier, hosted and installed sizes remain **unmeasured**. The report now distinguishes measured local source and bundle-file bytes from unknown compression/tier/hosting/installation values. A new synthetic test raises the current offline suite to **35 passing tests**; the original 34-test result above is retained as a historical run. The upload gate remains closed.
