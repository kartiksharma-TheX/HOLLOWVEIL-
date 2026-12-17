#!/usr/bin/env python3
"""
Fetch CC0 PBR textures from Poly Haven and convert them to HOLLOWVEIL's
4K texture convention in unity/source/Assets/Art/Textures4K/.

Poly Haven assets are CC0 (public domain, no attribution required) - see
https://polyhaven.com/license . We still credit them in
Assets/Art/Textures4K/SOURCES.md because it costs nothing.

Mapping (our family -> Poly Haven asset):
  peeling_lime_plaster -> beige_wall_001
  damp_concrete        -> concrete_floor_worn_001
  moss_concrete        -> concrete_moss
  rusted_iron_grill    -> rusty_metal_grid
  wet_asphalt          -> worn_asphalt
  teakwood             -> teak_veneer
(brass_lift_panel is generated procedurally by generate_pbr_4k.py - no brass on Poly Haven.)

Per family this writes:
  <family>_BaseColor.jpg  (Diffuse 4k jpg, kept as jpg - Unity imports it fine)
  <family>_Normal.png     (nor_gl, OpenGL Y+)
  <family>_MaskMap.png    (URP: R=Metallic, G=AO, B=Detail neutral, A=Smoothness)
  <family>_Height.png     (Displacement)
"""
import io
import json
import os
import sys
import urllib.request

import numpy as np
from PIL import Image

FAMILIES = {
    "peeling_lime_plaster": ("beige_wall_001", 0.0),
    "damp_concrete": ("concrete_floor_worn_001", 0.0),
    "moss_concrete": ("concrete_moss", 0.0),
    "rusted_iron_grill": ("rusty_metal_grid", 0.55),
    "wet_asphalt": ("worn_asphalt", 0.0),
    "teakwood": ("teak_veneer", 0.0),
}
OUT = "unity/source/Assets/Art/Textures4K"
UA = {"User-Agent": "Mozilla/5.0 HOLLOWVEIL CC0 asset fetch"}


def fetch_json(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.load(r)


def fetch_image(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=300) as r:
        return Image.open(io.BytesIO(r.read()))


def url_for(files, mapname, res="4k", fmt="jpg"):
    try:
        return files[mapname][res][fmt]["url"]
    except KeyError:
        return None


def main():
    if os.environ.get("ASSET_DETAILS_APPROVED", "").lower() != "true":
        sys.exit("No textures downloaded: review each Poly Haven asset name, URL, licence, file size and preview first, then set ASSET_DETAILS_APPROVED=true.")
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[1].split(",") if len(sys.argv) > 1 else list(FAMILIES)
    for family in only:
        asset, metallic = FAMILIES[family]
        print(f"== {family} <- Poly Haven '{asset}' (CC0), metallic={metallic}")
        files = fetch_json(f"https://api.polyhaven.com/files/{asset}")
        diff = url_for(files, "Diffuse")
        nor = url_for(files, "nor_gl")
        rough = url_for(files, "Rough")
        ao = url_for(files, "AO")
        disp = url_for(files, "Displacement")
        if not diff or not nor:
            print("  MISSING core maps, skipping")
            continue
        fetch_image(diff).convert("RGB").save(os.path.join(OUT, f"{family}_BaseColor.jpg"), quality=92)
        fetch_image(nor).convert("RGB").save(os.path.join(OUT, f"{family}_Normal.png"))
        # MaskMap from AO + Rough (+ constant metallic for the family)
        size_img = fetch_image(diff)
        w, h = size_img.size
        ao_arr = np.asarray(fetch_image(ao).convert("L").resize((w, h))).astype(np.float32) if ao else np.full((h, w), 230, np.float32)
        rg_arr = np.asarray(fetch_image(rough).convert("L").resize((w, h))).astype(np.float32) if rough else np.full((h, w), 220, np.float32)
        mask = np.zeros((h, w, 4), np.uint8)
        mask[..., 0] = int(metallic * 255)
        mask[..., 1] = np.clip(ao_arr, 0, 255).astype(np.uint8)
        mask[..., 2] = 128
        mask[..., 3] = np.clip(255 - rg_arr, 0, 255).astype(np.uint8)
        Image.fromarray(mask, "RGBA").save(os.path.join(OUT, f"{family}_MaskMap.png"))
        if disp:
            fetch_image(disp).convert("L").save(os.path.join(OUT, f"{family}_Height.png"))
        print(f"  saved 4 maps at {w}x{h}")
    print("Done.")


if __name__ == "__main__":
    main()
