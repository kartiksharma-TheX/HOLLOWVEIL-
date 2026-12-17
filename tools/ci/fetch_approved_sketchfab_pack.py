#!/usr/bin/env python3
"""Batch-fetch the owner-approved Sketchfab A1+A2+A3 models through Sketchfab's official API.

Requires SKETCHFAB_API_TOKEN in the environment. The token is read only from the environment,
never printed or written to the archive. The signed download URLs are short-lived and never cached.

Usage: python3 tools/ci/fetch_approved_sketchfab_pack.py --out dist/HOLLOWVEIL_Characters_A1-A3.zip
"""
import argparse
import json
import os
import pathlib
import sys
import urllib.error
import urllib.request
import zipfile

API = "https://api.sketchfab.com/v3"
UA = "HOLLOWVEIL approved character pack fetch/1.0"
MODELS = [
    {
        "code": "A1",
        "uid": "dc448c3be0e74f96a55fb475a13433cf",
        "name": "Sophia Animated 003 - Animated 3D Woman",
        "author": "Renderpeople",
        "license_label": "CC Attribution",
        "license_url": "https://creativecommons.org/licenses/by/4.0/",
        "credit": "Renderpeople, Sophia Animated 003 - Animated 3D Woman (Sketchfab), CC BY 4.0",
    },
    {
        "code": "A2",
        "uid": "acf520f450d14dd799f98a6fede3edf5",
        "name": "Carla Rigged 001 - Rigged 3D Business Women",
        "author": "Renderpeople",
        "license_label": "CC Attribution",
        "license_url": "https://creativecommons.org/licenses/by/4.0/",
        "credit": "Renderpeople, Carla Rigged 001 - Rigged 3D Business Women (Sketchfab), CC BY 4.0",
    },
    {
        "code": "A3",
        "uid": "c659bd0accab47c6bbe390cf822a2b92",
        "name": "Claudia Rigged 002 - 3D Rigged Business Women",
        "author": "Renderpeople",
        "license_label": "CC Attribution",
        "license_url": "https://creativecommons.org/licenses/by/4.0/",
        "credit": "Renderpeople, Claudia Rigged 002 - 3D Rigged Business Women (Sketchfab), CC BY 4.0",
    },
]


def request_json(url, token=None):
    headers = {"User-Agent": UA, "Accept": "application/json"}
    if token:
        headers["Authorization"] = "Token " + token
    req = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(req, timeout=120) as resp:
        return json.load(resp)


def download(url, dst):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=600) as resp, open(dst, "wb") as out:
        while True:
            chunk = resp.read(1024 * 1024)
            if not chunk:
                break
            out.write(chunk)


def safe_extract(zip_path, dest):
    root = pathlib.Path(dest).resolve()
    with zipfile.ZipFile(zip_path) as zf:
        for info in zf.infolist():
            target = (root / info.filename).resolve()
            if target != root and root not in target.parents:
                raise RuntimeError("Unsafe path in Sketchfab archive; refusing extraction")
        zf.extractall(root)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default="dist/HOLLOWVEIL_Characters_A1-A3.zip")
    args = ap.parse_args()
    if os.environ.get("ASSET_DETAILS_APPROVED", "").lower() != "true":
        sys.exit("No asset downloaded: review each model name, source URL, licence, file size and preview before setting ASSET_DETAILS_APPROVED=true.")
    token = os.environ.get("SKETCHFAB_API_TOKEN", "").strip()
    if not token:
        sys.exit("SKETCHFAB_API_TOKEN secret is missing. Set it in GitHub Actions; do not paste it into the project or logs.")

    out_path = pathlib.Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    staging = out_path.parent / "sketchfab_staging"
    staging.mkdir(parents=True, exist_ok=True)
    manifest = []

    for model in MODELS:
        # Verify current public metadata before requesting the authenticated download.
        meta = request_json(f"{API}/models/{model['uid']}")
        license_label = (meta.get("license") or {}).get("label", "")
        if not meta.get("isDownloadable"):
            raise RuntimeError(f"{model['code']} is no longer marked downloadable; stopped before download")
        if license_label != model["license_label"]:
            raise RuntimeError(f"{model['code']} license changed to {license_label!r}; stopped for review")

        # Official Sketchfab Download API: auth header returns a short-lived signed glTF archive URL.
        download_info = request_json(f"{API}/models/{model['uid']}/download", token=token)
        entry = download_info.get("gltf") or download_info.get("glb")
        if not entry or not entry.get("url"):
            raise RuntimeError(f"{model['code']} has no downloadable glTF/GLB archive in the API response")

        folder = staging / f"{model['code']}_{model['name'].split(' - ')[0].replace(' ', '_')}"
        folder.mkdir(parents=True, exist_ok=True)
        archive = folder / "model_download.zip"
        print(f"Downloading {model['code']} ({model['name']})", flush=True)
        download(entry["url"], archive)
        safe_extract(archive, folder / "model")
        archive.unlink()

        public_license = meta.get("license") or {}
        manifest.append({
            "code": model["code"],
            "uid": model["uid"],
            "name": model["name"],
            "author": model["author"],
            "sketchfab_url": f"https://sketchfab.com/3d-models/{model['uid']}",
            "license": license_label,
            "license_url": model["license_url"],
            "credit": model["credit"],
            "triangles": meta.get("faceCount"),
            "animations": meta.get("animationCount"),
            "download_size_bytes": entry.get("size"),
            "noai_notice": True,
            "note": "Use as an in-game asset and retain attribution. Do not use in AI datasets. Clothing does not match 1998 Bombay; background NPC use only unless an outfit pass is approved.",
        })
        print(f"Fetched {model['code']}: {entry.get('size', 0)} bytes", flush=True)

    with open(staging / "ATTRIBUTION.txt", "w", encoding="utf-8") as f:
        f.write("HOLLOWVEIL approved character pack A1-A3\n\n")
        f.write("Each model is licensed by its creator under the listed Creative Commons Attribution license.\n")
        f.write("Keep this file with the assets and reproduce the credit in the game credits.\n\n")
        for m in manifest:
            f.write(f"{m['credit']}\n{m['license_url']}\n{m['sketchfab_url']}\n\n")
        f.write("Sketchfab NoAI notice: these model files must not be used as training data or inputs to generative AI systems.\n")
    with open(staging / "manifest.json", "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)

    if out_path.exists():
        out_path.unlink()
    with zipfile.ZipFile(out_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for p in sorted(staging.rglob("*")):
            if p.is_file():
                zf.write(p, p.relative_to(staging))
    print(f"Created one combined pack: {out_path} ({out_path.stat().st_size} bytes)", flush=True)


if __name__ == "__main__":
    main()
