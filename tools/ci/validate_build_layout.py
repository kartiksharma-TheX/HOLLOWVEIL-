#!/usr/bin/env python3
"""Verify the Unity-exported Addressables BuildLayout; never uploads anything.

The exporter reads both explicit and implicit BuildLayout assets. This validator
is a fail-closed dry run, not proof of a complete playable game.
"""
import argparse
import csv
import json
import re
from pathlib import Path
from validate_content_plan import validate as validate_plan, require, sha256


def validate_layout(layout, root, bundle_root, ledger_path, approvals):
    validate_plan(approvals, root, ledger_path)
    require(layout.get('format') == 'hollowveil-buildlayout-v1', 'Unsupported or missing BuildLayout export')
    require(layout.get('source') == 'Unity Addressables BuildLayout', 'Missing BuildLayout provenance')
    require(layout.get('complete') is True, 'Incomplete BuildLayout export')
    with ledger_path.open(newline='', encoding='utf-8-sig') as f:
        rows = {r['asset_id']: r for r in csv.DictReader(f)}
    assets = {a['path']: a for a in approvals['assets']}
    require(len(assets) == len(approvals['assets']), 'Duplicate approval paths')
    bundles = layout.get('bundles')
    require(isinstance(bundles, list) and bundles, 'Empty BuildLayout: no content bundles')
    bundle_root = bundle_root.resolve()
    require(bundle_root.is_dir(), 'Bundle directory missing')
    result, seen_bundles, used_assets = [], set(), set()
    total = 0
    for bundle in bundles:
        require(isinstance(bundle, dict), 'Malformed bundle')
        name = bundle.get('name')
        require(isinstance(name, str) and re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9._-]*\.bundle', name) and '..' not in name, 'Unsafe or unsupported bundle name')
        require(name not in seen_bundles, f'Duplicate bundle: {name}')
        seen_bundles.add(name)
        f = bundle_root / name
        require(f.is_file() and not f.is_symlink() and f.resolve().parent == bundle_root, f'Bundle file missing: {name}')
        size = f.stat().st_size
        require(0 < size < 200_000_000, f'Bundle must be below 200,000,000 bytes: {name}')
        require(type(bundle.get('layout_size_bytes')) is int and bundle['layout_size_bytes'] == size, f'BuildLayout bundle size mismatch: {name}')
        members = bundle.get('assets')
        require(isinstance(members, list) and members, f'Bundle contains no auditable assets: {name}')
        mapped = []
        for member in members:
            require(isinstance(member, dict), f'Malformed asset in {name}')
            path = member.get('path')
            require(isinstance(path, str) and path.startswith('Assets/') and '..' not in path and '\\' not in path, f'Unsupported or missing asset path in {name}')
            path = 'unity/source/' + path
            require(path in assets, f'Unapproved BuildLayout asset: {path}')
            asset = assets[path]
            ledger = rows[asset['asset_id']]
            require(ledger.get('approval_status', '').strip().upper() == 'APPROVED', f'Ledger asset not APPROVED: {path}')
            for field in ('name', 'licence', 'tier', 'approval_status'):
                require(not re.search(r'(?i)pending|blocked|to confirm|sayuri|lxh[_ -]?ghost', ledger.get(field, '')), f'Blocked ledger entry: {path}')
            used_assets.add(path)
            mapped.append({'asset_id': asset['asset_id'], 'name': asset['name'], 'path': path,
                           'size_bytes': asset['size_bytes'], 'sha256': asset['sha256'],
                           'licence': asset['licence'], 'credit': asset['notice'],
                           'approval_status': ledger['approval_status'], 'kind': member.get('kind')})
            require(member.get('kind') in ('explicit', 'implicit'), f'Unknown inclusion kind: {path}')
        total += size
        result.append({'bundle': name, 'size_bytes': size, 'sha256': sha256(f), 'assets': mapped})
    disk = {p.name for p in bundle_root.iterdir() if p.is_file() and p.suffix == '.bundle'}
    require(disk == seen_bundles, 'BuildLayout does not cover every staged bundle')
    return {
        'status': 'DRY_RUN_VALIDATED_NOT_PUBLISHED',
        'bundle_count': len(result),
        'total_bundle_bytes': total,
        'asset_count': len(used_assets),
        'size_measurements': {
            'unique_approved_source_bytes': sum(assets[path]['size_bytes'] for path in used_assets),
            'bundle_file_bytes': total,
            'bundle_compression_verified': False,
            'raw_uncompressed_build_bytes': None,
            'compressed_build_bytes': None,
            'per_device_tier_bytes': None,
            'hosted_bytes': None,
            'installed_bytes': None,
            'note': ('Source bytes and local bundle file bytes are measured separately. '
                     'Compression, tiers, hosting and installation require independent measurements.')
        },
        'bundles': result,
    }


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--layout', required=True)
    p.add_argument('--bundle-root', required=True)
    p.add_argument('--plan', default='unity/content/approved-assets.json')
    p.add_argument('--ledger', default='unity/legal/ASSET_LEDGER.csv')
    p.add_argument('--root', default='.')
    p.add_argument('--report', required=True)
    a = p.parse_args()
    try:
        report = validate_layout(json.loads(Path(a.layout).read_text()), Path(a.root).resolve(), Path(a.bundle_root), Path(a.ledger), json.loads(Path(a.plan).read_text()))
        Path(a.report).write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    except (ValueError, OSError, KeyError, TypeError, json.JSONDecodeError) as exc:
        # Never leave a stale success report after a failed validation.
        Path(a.report).unlink(missing_ok=True)
        print(f'BLOCKED: {exc}')
        return 1
    print(f"Dry run passed: {report['bundle_count']} bundles, {report['asset_count']} assets, {report['total_bundle_bytes']} bytes; nothing published.")
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
