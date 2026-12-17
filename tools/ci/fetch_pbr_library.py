#!/usr/bin/env python3
"""Fetch the HOLLOWVEIL 4K PBR library from Poly Haven (CC0) in the project's texture convention.

Per family this writes into --out (default unity/source/Assets/Art/Textures4K):
  <family>_BaseColor.jpg   sRGB albedo (Poly Haven 4K JPG, byte-for-byte)
  <family>_Normal.jpg      OpenGL (Y+) tangent normal
  <family>_Height.jpg      displacement (kept for parallax / future terrain)
  <family>_MaskMap.png     URP packing: R = metallic, G = AO, B = detail (neutral), A = smoothness

Existing complete families are skipped, so the step is safe to cache and to re-run.
Requirements: numpy, Pillow.

Usage: python3 tools/ci/fetch_pbr_library.py [--out DIR] [--only family,family] [--list]
"""
import argparse
import io
import json
import os
import sys
import time
import urllib.request
from concurrent.futures import ThreadPoolExecutor

import numpy as np
from PIL import Image, ImageOps

UA = {"User-Agent": "Mozilla/5.0 HOLLOWVEIL CC0 asset fetch"}
API = "https://api.polyhaven.com/files/"

# family -> (Poly Haven asset id, metallic 0..1, colour map key, tile size in metres)
FAMILIES = {
    # walls
    "lime_plaster":        ("beige_wall_001", 0.0, "Diffuse", 2.0),
    "lime_wash":           ("white_plaster_02", 0.0, "Diffuse", 2.0),
    "stained_plaster":     ("painted_plaster_wall", 0.0, "Diffuse", 2.5),
    "rough_plaster":       ("white_rough_plaster", 0.0, "Diffuse", 2.0),
    "grey_plaster":        ("grey_plaster_02", 0.0, "Diffuse", 2.5),
    "cracked_wall":        ("cracked_concrete_wall", 0.0, "Diffuse", 3.0),
    "concrete_wall":       ("concrete_wall_008", 0.0, "Diffuse", 3.0),
    # floors / ground
    "damp_concrete":       ("concrete_floor_worn_001", 0.0, "Diffuse", 2.5),
    "worn_concrete":       ("concrete_floor_02", 0.0, "Diffuse", 2.5),
    "moss_concrete":       ("concrete_moss", 0.0, "Diffuse", 2.5),
    "gali_dirt":           ("brown_mud_dry", 0.0, "Diffuse", 2.5),
    "wet_asphalt":         ("worn_asphalt", 0.0, "Diffuse", 3.0),
    "floor_tiles":         ("floor_tiles_06", 0.0, "Diffuse", 1.5),
    "grey_tiles":          ("large_grey_tiles", 0.0, "Diffuse", 1.5),
    # metal
    "rusted_iron":         ("rusty_metal_02", 0.85, "Diffuse", 1.5),
    "rust_coarse":         ("rust_coarse_01", 0.6, "Diffuse", 1.5),
    "corrugated_iron":     ("corrugated_iron", 0.8, "Diffuse", 1.5),
    "metal_plate":         ("metal_plate", 0.9, "Diffuse", 1.5),
    "painted_metal":       ("green_metal_rust", 0.5, "Diffuse", 1.5),
    # wood
    "teakwood":            ("teak_veneer", 0.0, "Diffuse", 1.2),
    "peeling_paint_wood":  ("wood_peeling_paint_weathered", 0.0, "Diffuse", 1.5),
    "old_planks":          ("weathered_brown_planks", 0.0, "Diffuse", 1.5),
    "dark_wood":           ("dark_wood", 0.0, "Diffuse", 1.2),
    # cloth / leather
    # col_1 of this fabric is a red check. The game reserves red for Bai Sushumna, the diyas and
    # sindoor/blood marks, so the albedo is desaturated to plain white cotton at fetch time.
    "cotton":              ("fabric_pattern_07", 0.0, "col_1", 0.6, True),
    "leather":             ("brown_leather", 0.0, "Diffuse", 0.8),
}


def fetch_json(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=90) as r:
        return json.load(r)


def fetch_bytes(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=600) as r:
        return r.read()


def url_for(files, mapname, res="4k", fmt="jpg"):
    try:
        return files[mapname][res][fmt]["url"]
    except (KeyError, TypeError):
        return None


def outputs(out, family):
    return {
        "base": os.path.join(out, f"{family}_BaseColor.jpg"),
        "normal": os.path.join(out, f"{family}_Normal.jpg"),
        "height": os.path.join(out, f"{family}_Height.jpg"),
        "mask": os.path.join(out, f"{family}_MaskMap.png"),
    }


def complete(out, family):
    o = outputs(out, family)
    return all(os.path.exists(p) and os.path.getsize(p) > 0 for p in o.values())


def build_mask(base_bytes, ao_bytes, rough_bytes, metallic, mask_path):
    base = Image.open(io.BytesIO(base_bytes)).convert("RGB")
    w, h = base.size
    if ao_bytes is not None:
        ao = np.asarray(Image.open(io.BytesIO(ao_bytes)).convert("L").resize((w, h)), dtype=np.uint8)
    else:
        ao = np.full((h, w), 235, dtype=np.uint8)
    if rough_bytes is not None:
        rough = np.asarray(Image.open(io.BytesIO(rough_bytes)).convert("L").resize((w, h)), dtype=np.uint8)
    else:
        rough = np.full((h, w), 200, dtype=np.uint8)
    mask = np.zeros((h, w, 4), dtype=np.uint8)
    mask[..., 0] = int(round(metallic * 255))
    mask[..., 1] = ao
    mask[..., 2] = 128
    mask[..., 3] = 255 - rough
    Image.fromarray(mask, "RGBA").save(mask_path, optimize=False, compress_level=6)
    return w, h


def process(out, family, asset, metallic, col_key, sources, desaturate=False):
    o = outputs(out, family)
    files = fetch_json(API + asset)
    urls = {
        "base": url_for(files, col_key),
        "normal": url_for(files, "nor_gl"),
        "height": url_for(files, "Displacement"),
        "ao": url_for(files, "AO"),
        "rough": url_for(files, "Rough"),
    }
    if not urls["base"] or not urls["normal"]:
        raise RuntimeError(f"{asset}: missing colour or normal map")
    data = {}
    with ThreadPoolExecutor(max_workers=4) as ex:
        futs = {k: ex.submit(fetch_bytes, u) for k, u in urls.items() if u}
        for k, f in futs.items():
            data[k] = f.result()
    if desaturate:
        img = Image.open(io.BytesIO(data["base"])).convert("L")
        img = ImageOps.autocontrast(img, cutoff=1)
        img = img.point(lambda v: min(255, int(v * 0.55 + 150)))  # plain off-white cotton
        img.save(o["base"], quality=92)
    else:
        with open(o["base"], "wb") as f:
            f.write(data["base"])
    with open(o["normal"], "wb") as f:
        f.write(data["normal"])
    if "height" in data:
        with open(o["height"], "wb") as f:
            f.write(data["height"])
    else:  # keep the family "complete" even when the asset has no displacement map
        Image.new("L", (64, 64), 128).save(o["height"], quality=90)
    w, h = build_mask(data["base"], data.get("ao"), data.get("rough"), metallic, o["mask"])
    sources.append(f"| `{family}` | {asset} | https://polyhaven.com/a/{asset} | CC0 | {w}x{h} |")
    return sum(os.path.getsize(p) for p in o.values())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default="unity/source/Assets/Art/Textures4K")
    ap.add_argument("--only", default="")
    ap.add_argument("--list", action="store_true")
    args = ap.parse_args()
    if not args.list and os.environ.get("ASSET_DETAILS_APPROVED", "").lower() != "true":
        sys.exit("No textures downloaded: review each asset's name, source URL, licence, file size and preview first, then set ASSET_DETAILS_APPROVED=true.")

    if args.list:
        for fam, spec in FAMILIES.items():
            asset, metal, col, tile = spec[:4]
            print(f"{fam:22} {asset:32} metallic={metal} tile={tile}m" + ("  desaturated" if len(spec) > 4 else ""))
        return

    os.makedirs(args.out, exist_ok=True)
    wanted = [f.strip() for f in args.only.split(",") if f.strip()] or list(FAMILIES)
    sources_path = os.path.join(args.out, "SOURCES.md")
    sources = []
    if os.path.exists(sources_path):
        sources = [ln for ln in open(sources_path, encoding="utf-8").read().splitlines() if ln.startswith("| `")]
    known = {ln.split("`")[1] for ln in sources}
    total = 0
    failed = []
    for fam in wanted:
        if fam not in FAMILIES:
            print(f"unknown family {fam}", flush=True)
            continue
        asset, metal, col, _tile = FAMILIES[fam][:4]
        desat = len(FAMILIES[fam]) > 4 and bool(FAMILIES[fam][4])
        if complete(args.out, fam):
            print(f"skip {fam} (already complete)", flush=True)
            continue
        t0 = time.time()
        for attempt in range(3):
            try:
                size = process(args.out, fam, asset, metal, col, sources, desat)
                total += size
                print(f"ok   {fam:22} <- {asset:30} {size / 2**20:6.1f} MiB  {time.time() - t0:5.1f}s", flush=True)
                break
            except Exception as e:  # noqa: BLE001
                print(f"retry {fam}: {e}", flush=True)
                time.sleep(3 * (attempt + 1))
        else:
            failed.append(fam)

    header = ["# 4K PBR sources", "",
              "All sets are from Poly Haven (https://polyhaven.com), licence CC0 1.0.", "",
              "| Family | Poly Haven asset | Page | Licence | Size |", "|---|---|---|---|---|"]
    rows = [ln for ln in sources if ln.split("`")[1] in set(FAMILIES)]
    with open(sources_path, "w", encoding="utf-8") as f:
        f.write("\n".join(header + sorted(set(rows))) + "\n")
    print(f"fetched {total / 2**20:.0f} MiB; failed: {failed or 'none'}", flush=True)
    if failed:
        sys.exit(1)
    print("DONE", flush=True)


if __name__ == "__main__":
    main()
