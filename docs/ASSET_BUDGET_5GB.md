# HOLLOWVEIL content-library budget (updated target)

This file retains its historical filename; the **current target is approximately 6 GB of approved remote content library**, not a 6 GB APK or Git repository. The rough per-device tier target is **1.5–3 GB**, depending on the actual selected tier and packs. These are planning targets, not measurements or a reason to add filler. APK and Git repository sizes are separate.

## Measure independently; do not estimate compression

After approved content is built, record the actual byte counts and measurement source separately for:

1. Raw source / uncompressed build data, with the exact definition and deduplication method.
2. Actual compressed bundle files and compression format; do not infer compression from a bundle filename.
3. Each tier's downloadable content, including shared dependencies once per device and separately identifying any catalog overhead.
4. Actual hosted files on each host (HF primary and GitHub Release mirror), with hashes, sizes and verification time. Do not count the mirror twice as unique library content.
5. Actual installed/on-device footprint after download, verification and extraction/cache, measured on a named test device; APK itself remains separate.

Do not report any of these as measured until their respective build, host or device measurements exist. A local bundle file size is not automatically proof of compression or installed footprint.

Each bundle/chunk must satisfy the existing stricter safety gate **less than 200,000,000 bytes**; this also satisfies the requested maximum. Every included asset requires matching explicit `APPROVED` ledger status, owner approval, provenance, preview and allowed licence. Locked ghost, Sayuri, pending/missing status and unknown dependencies remain blocked. **No content is uploaded** until the real Unity BuildLayout mapping, credits/licences, hashes and approvals are verified. The HF dataset and GitHub Release mirror are not currently populated with a verified content release.

Current real content build size, per-tier, compressed and installed sizes: **not measured**. Hosted content **0 bytes** is the supplied project status, not a fresh host measurement. The current 34 earlier offline tests used synthetic data; they do not establish a real BuildLayout or playable release.
