#!/usr/bin/env python3
"""Validate a locally staged catalog and bundle bytes; never uploads content.

This cannot prove that bundle contents are limited to approved Unity dependencies.
"""
import argparse
import json
import re
from pathlib import Path
from urllib.parse import urlparse

from validate_content_plan import https, require, sha256


def validate(catalog, root, approvals):
    require(catalog.get('schemaVersion') == 1, 'Invalid catalog schema')
    hosts = catalog.get('contentBaseUrls')
    require(isinstance(hosts, list) and len(hosts) == 2 and all(https(x) for x in hosts), 'Exactly two HTTPS hosts required')
    hf, gh = [urlparse(x) for x in hosts]
    require(hf.hostname == 'huggingface.co' and hf.path.startswith('/datasets/') and '/resolve/' in hf.path and not hf.query and not hf.fragment, 'Primary must be a Hugging Face dataset URL')
    require(gh.hostname == 'github.com' and '/releases/' in gh.path and '/download' in gh.path and not gh.query and not gh.fragment, 'Mirror must be a GitHub Release download URL')
    require(not any(re.search(r'(?i)(?:^|[/_-])(owner|repo|placeholder)(?:$|[/_-])', x) for x in hosts), 'Placeholder host forbidden')
    assets = approvals.get('assets', [])
    require(isinstance(assets, list) and assets and all(a.get('approved') is True for a in assets), 'No approved assets')
    expected = {(a['name'], a['author'], a['licence'], a['source_url'], a['notice']) for a in assets}
    credits = catalog.get('credits')
    require(isinstance(credits, list) and credits, 'Credits are required')
    actual = {(c.get('name'), c.get('author'), c.get('licence'), c.get('sourceUrl'), c.get('notice')) for c in credits}
    require(expected == actual, 'Credits must match all approvals exactly')
    packs = catalog.get('packs')
    require(isinstance(packs, list) and packs, 'Empty catalog is not a release')
    require(any(p.get('night') == 0 for p in packs) and any(p.get('night') == 1 for p in packs), 'Core and Night 1 packs required')
    files = []
    for pack in packs:
        require(isinstance(pack, dict) and isinstance(pack.get('files'), list) and pack['files'], 'Each pack must contain files')
        files.extend((item, 200_000_000, True) for item in pack['files'])
    files.append((catalog.get('addressablesCatalog'), 10_000_001, False))
    seen = set()
    for item, exclusive_limit, bundle in files:
        require(isinstance(item, dict), 'Missing file metadata')
        name = item.get('fileName')
        require(isinstance(name, str) and re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9._-]*', name) and '..' not in name, 'Unsafe filename')
        require(name not in seen, 'Duplicate filename')
        seen.add(name)
        path = root / name
        require(path.is_file() and not path.is_symlink(), f'Missing file: {name}')
        size = item.get('sizeBytes')
        require(isinstance(size, int) and not isinstance(size, bool) and 0 < size < exclusive_limit, f'Invalid file size: {name}')
        require(path.stat().st_size == size, f'Size mismatch: {name}')
        require(isinstance(item.get('sha256'), str) and re.fullmatch(r'[0-9a-f]{64}', item['sha256']) and item['sha256'] == sha256(path), f'SHA-256 mismatch: {name}')
        if bundle:
            require(isinstance(item.get('addressablesInternalId'), str) and item['addressablesInternalId'].strip(), f'Missing Addressables internal ID: {name}')
    return len(files)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--catalog', required=True)
    parser.add_argument('--files', required=True)
    parser.add_argument('--approvals', default='unity/content/approved-assets.json')
    args = parser.parse_args()
    try:
        catalog = json.loads(Path(args.catalog).read_text(encoding='utf-8'))
        approvals = json.loads(Path(args.approvals).read_text(encoding='utf-8'))
        count = validate(catalog, Path(args.files), approvals)
    except (ValueError, OSError, KeyError, TypeError, json.JSONDecodeError) as exc:
        print(f'BLOCKED: {exc}')
        return 1
    print(f'Validated {count} staged files. NOT approved for upload: Unity dependency coverage remains unverified.')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
