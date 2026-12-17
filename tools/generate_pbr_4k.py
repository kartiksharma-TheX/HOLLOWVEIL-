#!/usr/bin/env python3
"""
HOLLOWVEIL 4K PBR texture generator (procedural, original, no ripped assets).

Generates, per family, at 4096x4096 by default:
  <family>_BaseColor.png   sRGB albedo
  <family>_Normal.png      OpenGL (Y+) tangent normal from generated height
  <family>_MaskMap.png     URP MaskMap packing: R=Metallic, G=Ambient Occlusion,
                           B=Detail mask (neutral), A=Smoothness (1 - Roughness)
  <family>_Height.png      grayscale height for parallax/displacement authoring

Families: peeling_lime_plaster, damp_concrete, moss_concrete, rusted_iron_grill,
          wet_asphalt, teakwood, brass_lift_panel

Usage:
  python3 -m venv .venv && .venv/bin/pip install -r tools/requirements-pbr.txt
  .venv/bin/python tools/generate_pbr_4k.py --size 4096 --out unity/source/Assets/Art/Textures4K

Note: 4096 uncompressed RGBA is ~67 MB per map in memory. The generated PNG set is the
real 4K texture budget; do not pad the repo with dummy bytes to fake a 5-6 GB size.
"""
import argparse
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

DESAT = dict(
    plaster=(220, 211, 192),   # #DCD3C0 stained lime plaster
    concrete=(74, 78, 72),     # #4A4E48 wet concrete
    moss=(34, 50, 42),         # #22322A monsoon green
    iron=(46, 43, 40),
    asphalt=(38, 40, 38),
    teak=(96, 66, 40),
    brass=(150, 116, 58),
    amber=(201, 138, 58),      # #C98A3A sodium amber (light colour ref, not a material tint)
)


def noise_layer(size, scale, rng):
    small = np.random.default_rng(rng).random((scale, scale)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    return np.asarray(img).astype(np.float32) / 255.0


def blend_height(size, rng):
    h = noise_layer(size, 32, rng) * 0.55 + noise_layer(size, 128, rng + 1) * 0.30 + noise_layer(size, 512, rng + 2) * 0.15
    return np.clip(h, 0, 1)


def streaks(size, rng, count, vertical=True, alpha=70):
    img = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(img)
    rnd = random.Random(rng)
    for _ in range(count):
        x = rnd.randrange(size)
        length = rnd.randrange(size // 8, size // 2)
        w = rnd.randrange(2, 14)
        if vertical:
            d.line([(x, rnd.randrange(size - length)), (x + rnd.randint(-8, 8), rnd.randrange(length, size))], fill=rnd.randrange(20, alpha), width=w)
        else:
            d.line([(rnd.randrange(size - length), x), (rnd.randrange(length, size), x + rnd.randint(-8, 8))], fill=rnd.randrange(20, alpha), width=w)
    return np.asarray(img.filter(ImageFilter.GaussianBlur(3))).astype(np.float32) / 255.0


def colourise(height, base_rgb, dark_rgb, light_rgb):
    h = height[..., None]
    low = np.array(dark_rgb, np.float32)[None, None, :]
    mid = np.array(base_rgb, np.float32)[None, None, :]
    high = np.array(light_rgb, np.float32)[None, None, :]
    img = np.where(h < 0.5, low + (mid - low) * (h * 2), mid + (high - mid) * ((h - 0.5) * 2))
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGB")


def normal_from_height(height, strength=2.0):
    gx = np.gradient(height, axis=1) * strength
    gy = -np.gradient(height, axis=0) * strength  # OpenGL Y+
    gz = np.ones_like(height)
    length = np.sqrt(gx * gx + gy * gy + gz * gz)
    n = np.stack([(gx / length) * 0.5 + 0.5, (gy / length) * 0.5 + 0.5, (gz / length) * 0.5 + 0.5], axis=-1)
    return Image.fromarray((np.clip(n, 0, 1) * 255).astype(np.uint8), "RGB")


def save_family(out, name, base, dark, light, rough, metal, seed, extra_streaks=True):
    os.makedirs(out, exist_ok=True)
    size = base_size
    h = blend_height(size, seed)
    if extra_streaks:
        h = np.clip(h - streaks(size, seed + 7, 90) * 0.35 + streaks(size, seed + 9, 28, alpha=30) * 0.12, 0, 1)
    albedo = colourise(h, base, dark, light)
    # damp lower-third darkening: monsoon water climbs walls from the floor
    arr = np.asarray(albedo).astype(np.float32)
    gradient = np.linspace(1.0, 0.62, size).astype(np.float32)[:, None, None]
    arr *= gradient
    albedo = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")

    albedo.save(os.path.join(out, f"{name}_BaseColor.png"))
    normal_from_height(h, 2.4).save(os.path.join(out, f"{name}_Normal.png"))
    mask = np.zeros((size, size, 4), np.uint8)
    mask[..., 0] = int(metal * 255)                                  # R metallic
    mask[..., 1] = (255 * (0.55 + h * 0.45)).astype(np.uint8)        # G ambient occlusion
    mask[..., 2] = 128                                               # B detail mask (neutral)
    mask[..., 3] = (255 * (1.0 - rough) * (0.8 + h * 0.2)).astype(np.uint8)  # A smoothness
    Image.fromarray(mask, "RGBA").save(os.path.join(out, f"{name}_MaskMap.png"))
    Image.fromarray((h * 255).astype(np.uint8), "L").save(os.path.join(out, f"{name}_Height.png"))
    print(f"{name}: 4 maps at {size}px")


base_size = 4096


def main():
    global base_size
    ap = argparse.ArgumentParser()
    ap.add_argument("--size", type=int, default=4096)
    ap.add_argument("--out", default="unity/source/Assets/Art/Textures4K")
    ap.add_argument("--families", default="all")
    args = ap.parse_args()
    base_size = args.size

    families = {
        "peeling_lime_plaster": (DESAT["plaster"], (150, 140, 120), (236, 230, 214), 0.92, 0.0, 101),
        "damp_concrete": (DESAT["concrete"], (34, 36, 33), (104, 108, 100), 0.85, 0.0, 202),
        "moss_concrete": (DESAT["moss"], (16, 24, 19), (70, 92, 74), 0.95, 0.0, 303),
        "rusted_iron_grill": (DESAT["iron"], (20, 18, 16), (112, 82, 58), 0.55, 0.65, 404),
        "wet_asphalt": (DESAT["asphalt"], (16, 17, 16), (72, 74, 70), 0.45, 0.0, 505),
        "teakwood": (DESAT["teak"], (48, 32, 18), (142, 104, 62), 0.72, 0.0, 606),
        "brass_lift_panel": (DESAT["brass"], (78, 58, 26), (196, 158, 92), 0.35, 0.85, 707),
    }
    wanted = families if args.families == "all" else {k: families[k] for k in args.families.split(",") if k in families}
    for name, (base, dark, light, rough, metal, seed) in wanted.items():
        save_family(args.out, name, base, dark, light, rough, metal, seed)
    print("Done. Set textures to ASTC 6x6/8x8, Normal map type on *_Normal, sRGB on *_BaseColor in Unity import settings.")


if __name__ == "__main__":
    main()
