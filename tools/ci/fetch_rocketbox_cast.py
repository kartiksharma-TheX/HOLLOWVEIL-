#!/usr/bin/env python3
"""CI helper: fetch the Rocketbox cast listed in rocketbox_cast_manifest.json (MIT, Microsoft).

Files come straight from the archived upstream repository (raw.githubusercontent.com) and are laid
out for Unity as

    <dest>/<Avatar>/<Avatar>.fbx
    <dest>/<Avatar>/Textures/<prefix>_{color,normal,opacity_color}.tga
    <dest>/Animations/<variant>/<clip>.fbx
    <dest>/LICENSE-ROCKETBOX.md

Usage: python3 tools/ci/fetch_rocketbox_cast.py [--dest unity/source/Assets/Models/Rocketbox]
                                                 [--manifest tools/ci/rocketbox_cast_manifest.json]
Existing files of the right size are skipped, so this is safe to re-run and to cache.
"""
import argparse
import json
import os
import shutil
import sys
import time
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor

UA = {"User-Agent": "Mozilla/5.0 HOLLOWVEIL CI asset fetch"}


def download(url, dest, size):
    if os.path.exists(dest) and os.path.getsize(dest) == size:
        return "skip"
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    last = None
    for attempt in range(4):
        try:
            req = urllib.request.Request(url, headers=UA)
            with urllib.request.urlopen(req, timeout=300) as r:
                data = r.read()
            if len(data) != size:
                raise IOError(f"size {len(data)} != {size}")
            with open(dest, "wb") as f:
                f.write(data)
            return "ok"
        except Exception as e:  # noqa: BLE001
            last = e
            time.sleep(2 * (attempt + 1))
    return f"FAIL {last}"


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--dest", default="unity/source/Assets/Models/Rocketbox")
    ap.add_argument("--manifest", default=os.path.join(here, "rocketbox_cast_manifest.json"))
    args = ap.parse_args()
    if os.environ.get("ASSET_DETAILS_APPROVED", "").lower() != "true":
        sys.exit("Rocketbox is not approved for acquisition or use. Review each model's name, URL, MIT licence, file size and preview before setting ASSET_DETAILS_APPROVED=true.")

    manifest = json.load(open(args.manifest, encoding="utf-8"))
    raw = manifest["raw"]
    jobs = []
    for f in manifest["files"]:
        name = os.path.basename(f["path"])
        if f["kind"] == "anim":
            variant = f["path"].split("/")[-2]
            dest = os.path.join(args.dest, "Animations", variant, name)
        elif f["kind"] == "fbx":
            dest = os.path.join(args.dest, f["avatar"], name)
        else:
            dest = os.path.join(args.dest, f["avatar"], "Textures", name)
        jobs.append((raw + urllib.parse.quote(f["path"]), dest, f["size"]))

    total = sum(j[2] for j in jobs)
    print(f"fetching {len(jobs)} files, {total / 2**20:.0f} MiB", flush=True)
    failures = []
    done = 0
    with ThreadPoolExecutor(max_workers=4) as ex:
        for (url, dest, size), status in zip(jobs, ex.map(lambda j: download(*j), jobs)):
            done += 1
            if status.startswith("FAIL"):
                failures.append((url, status))
            if done % 10 == 0 or done == len(jobs):
                print(f"  {done}/{len(jobs)}", flush=True)

    lic = download(raw + "LICENSE.md", os.path.join(args.dest, "LICENSE-ROCKETBOX.md"), -1)
    if lic.startswith("FAIL"):
        failures.append(("LICENSE.md", lic))

    if failures:
        print("FAILED:", failures, flush=True)
        sys.exit(1)
    print("DONE", flush=True)


if __name__ == "__main__":
    main()
