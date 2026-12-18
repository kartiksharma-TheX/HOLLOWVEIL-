#!/usr/bin/env python3
"""Fail-closed preflight for a future Addressables content build.

This checks records and local files, NOT the transitive Unity dependency graph.
It must not be used as permission to publish bundles.
"""
import argparse
import csv
import hashlib
import json
import re
from pathlib import Path
from urllib.parse import urlparse

MAX_BUNDLE = 200_000_000
BLOCKED_GHOST = '5de2929de320b1691f0c4293fe3919782f2fd29894cd89ea6d996a38fcf348f6'
ALLOWED = {'CC0', 'CC-BY', 'MIT', 'INDIVIDUALLY_CLEARED'}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sha256(path):
    h = hashlib.sha256()
    with path.open('rb') as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest()


def https(url):
    if not isinstance(url, str):
        return False
    parsed = urlparse(url)
    return parsed.scheme == 'https' and bool(parsed.hostname) and not parsed.username and not parsed.password


def safe_path(root, name):
    require(isinstance(name, str) and name and '\\' not in name, 'Invalid asset path')
    parts = Path(name).parts
    require(not Path(name).is_absolute() and all(p not in ('..', '.') for p in parts), 'Unsafe asset path')
    path = root / name
    require(not any((root.joinpath(*parts[:i])).is_symlink() for i in range(1, len(parts) + 1)), 'Symlinks are not permitted')
    require(path.is_file() and path.resolve().is_relative_to(root.resolve()), 'Asset missing or outside project')
    return path


def validate(plan, root, ledger_path):
    assets = plan.get('assets')
    require(isinstance(assets, list) and assets, 'No approved assets: content build and publication are blocked')
    with ledger_path.open(newline='', encoding='utf-8-sig') as source:
        reader = csv.DictReader(source)
        require(reader.fieldnames and 'approval_status' in reader.fieldnames, 'Ledger missing approval_status column')
        ledger = {}
        for row in reader:
            key = row['asset_id']
            require(key and key not in ledger, 'Ledger has missing or duplicate asset IDs')
            ledger[key] = row
    seen = set()
    for asset in assets:
        require(isinstance(asset, dict), 'Invalid asset record')
        name = asset.get('path')
        require(isinstance(name, str), 'Missing asset path')
        lowered = name.lower()
        require('sayuri' not in lowered and 'lxh_ghost_final' not in lowered, 'Blocked asset is forbidden')
        require(name not in seen, 'Duplicate asset path')
        seen.add(name)
        require(asset.get('approved') is True, f'Asset is not approved: {name}')
        for field in ('name', 'author', 'notice', 'approval_reference', 'asset_id'):
            require(isinstance(asset.get(field), str) and asset[field].strip(), f'Missing {field}: {name}')
        require(https(asset.get('source_url')) and https(asset.get('preview_url')), f'Source and preview must be HTTPS: {name}')
        require(asset.get('licence') in ALLOWED, f'Licence not allowed: {name}')
        require(isinstance(asset.get('size_bytes'), int) and not isinstance(asset['size_bytes'], bool) and asset['size_bytes'] > 0, f'Invalid size: {name}')
        expected = asset.get('sha256', '')
        require(isinstance(expected, str) and bool(re.fullmatch(r'[0-9a-f]{64}', expected)), f'Invalid SHA-256: {name}')
        require(expected != BLOCKED_GHOST, 'Locked ghost hash is forbidden')
        row = ledger.get(asset['asset_id'])
        require(row is not None, f'Asset is missing from ASSET_LEDGER.csv: {name}')
        require(row.get('approval_status', '').strip().upper() == 'APPROVED', f'Ledger asset not APPROVED: {name}')
        require(not any(re.search(r'(?i)blocked|pending|to confirm|sayuri|lxh[_ -]?ghost', str(row.get(field, ''))) for field in ('name', 'licence', 'tier', 'approval_status')), f'Blocked or pending ledger entry: {name}')
        require(row['name'] == asset['name'] and row['author'] == asset['author'] and row['source_url'] == asset['source_url'] and row['licence'] == asset['licence'], f'Ledger does not match approval: {name}')
        path = safe_path(root, name)
        require(path.stat().st_size == asset['size_bytes'], f'Asset size changed: {name}')
        require(sha256(path) == expected, f'Asset SHA-256 changed: {name}')
    return len(assets)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--plan', default='unity/content/approved-assets.json')
    parser.add_argument('--root', default='.')
    parser.add_argument('--ledger', default='unity/legal/ASSET_LEDGER.csv')
    args = parser.parse_args()
    root = Path(args.root).resolve()
    try:
        count = validate(json.loads(Path(args.plan).read_text(encoding='utf-8')), root, Path(args.ledger))
    except (ValueError, OSError, KeyError, json.JSONDecodeError) as exc:
        print(f'BLOCKED: {exc}')
        return 1
    print(f'Preflight passed for {count} records. NOT permission to publish: Unity dependency coverage and bundle inspection are still required.')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
