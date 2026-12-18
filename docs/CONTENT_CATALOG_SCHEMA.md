# HOLLOWVEIL remote catalog schema — v1 template

This is the contract parsed by `HVBootstrapController`. It is not a published catalog and does not describe existing game content. The configured Hugging Face dataset URL is supplied by the owner. The GitHub mirror points to the existing repository and a planned `hollowveil-content` release; neither a real content catalog nor packs have been verified or published.

## Catalog shape

```json
{
  "schemaVersion": 1,
  "catalogVersion": "2026-12-17.1",
  "contentBaseUrls": [
    "https://huggingface.co/datasets/YourXcalling/HOLLOWVEIL/resolve/main",
    "https://github.com/kartiksharma-TheX/HOLLOWVEIL-/releases/download/hollowveil-content"
  ],
  "addressablesCatalog": {
    "fileName": "addressables_catalog.json",
    "sizeBytes": 12345,
    "sha256": "64 lowercase or uppercase hexadecimal characters"
  },
  "credits": [
    {
      "name": "Approved asset name",
      "author": "Creator",
      "licence": "CC BY 4.0",
      "sourceUrl": "https://example.invalid/",
      "notice": "Required attribution notice"
    }
  ],
  "packs": [
    {
      "id": "Core",
      "qualityTier": "Common",
      "night": 0,
      "files": [
        {
          "fileName": "core_common_01.bundle",
          "sizeBytes": 1000000,
          "sha256": "64 lowercase or uppercase hexadecimal characters",
          "addressablesInternalId": "https://host/path/core_common_01.bundle"
        }
      ]
    },
    {
      "id": "Night1_Low",
      "qualityTier": "Low",
      "night": 1,
      "files": []
    }
  ]
}
```

The numbers and hash strings above are schema examples, **not measured content**. Do not upload this example as a production catalog.

## Validation and runtime behavior

- The APK's small `HVBootstrapEndpoints.json` tries two catalog URLs in order: Hugging Face first, then GitHub Releases. The remote catalog's ordered `contentBaseUrls` are used for bundle and catalog downloads, allowing the owner to change content hosts by publishing an updated catalog without rebuilding the APK.
- All URLs must use HTTPS. The content base URL plus each `fileName` must resolve to the same exact filename on both hosts. Use flat filenames for GitHub Release assets.
- `fileName` must be a single safe basename; no directories, `..`, or path separators.
- Every bundle file must be `1..199,999,999` bytes (decimal MB; existing gate is strictly below 200,000,000), with an exact byte count and SHA-256. The Addressables catalog must be `1..10,000,000` bytes and also has a SHA-256.
- `addressablesInternalId` is matched exactly against the Addressables catalog's bundle internal ID and transformed to the verified local file URI.
- The bootstrap selects `Core` (or any `night: 0` pack), plus `night: 1` packs marked `Common`/`All` or the chosen `Low`, `Medium`, `High`, or `Ultra` tier.
- The manifest's `sizeBytes` values drive the upfront total-size display and free-space check. Keep each content chunk under the per-file limit; the runtime verifies each hash before loading the catalog.
- Catalog JSON is cached locally after a successful HTTPS fetch. Partial bundle files are retained for range-resume. A host that ignores HTTP Range is restarted from byte zero rather than appended incorrectly.

Each catalog must include `credits` for every external asset in its packs (`name`, `author`, `licence`, `sourceUrl`, and `notice`). Credit source URLs must be HTTPS; in-house assets may use a `project:` source. The bootstrap's **Credits & Licences** screen displays these notices. An empty catalog means bootstrap-only; it is not a playable content release.

Before creating a real catalog, build/measure the Addressables groups, approve every external asset under the asset contract, and record source/licence/hash/credits in `unity/legal/ASSET_LEDGER.csv`. No pack sizes are currently known or published.
