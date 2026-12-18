import csv
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, 'tools/ci')
from validate_build_layout import validate_layout


class BuildLayoutTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.bundle_root = self.root / 'bundles'
        self.bundle_root.mkdir()
        (self.bundle_root / 'core.bundle').write_bytes(b'bundle')
        asset = self.root / 'unity/source/Assets/art.bin'
        asset.parent.mkdir(parents=True)
        asset.write_bytes(b'asset')
        self.approvals = {'assets': [{'path': 'unity/source/Assets/art.bin', 'asset_id': 'ID1', 'approved': True,
                                    'name': 'Artwork', 'author': 'Artist', 'source_url': 'https://example.com/source',
                                    'preview_url': 'https://example.com/preview', 'licence': 'CC0',
                                    'size_bytes': 5, 'sha256': hashlib.sha256(b'asset').hexdigest(),
                                    'notice': 'No attribution required', 'approval_reference': 'user approved'}]}
        self.layout = {'format': 'hollowveil-buildlayout-v1', 'source': 'Unity Addressables BuildLayout', 'complete': True,
                       'bundles': [{'name': 'core.bundle', 'layout_size_bytes': 6,
                                    'assets': [{'path': 'Assets/art.bin', 'kind': 'explicit'}]}]}
        self.ledger = self.root / 'ledger.csv'
        self.write_ledger()

    def write_ledger(self, status='APPROVED', licence='CC0', name='Artwork'):
        with self.ledger.open('w', newline='') as f:
            w = csv.DictWriter(f, fieldnames=['asset_id', 'name', 'author', 'source_url', 'licence', 'tier', 'approval_status'])
            w.writeheader()
            w.writerow(dict(asset_id='ID1', name=name, author='Artist', source_url='https://example.com/source',
                            licence=licence, tier='T1', approval_status=status))

    def validate(self):
        return validate_layout(self.layout, self.root, self.bundle_root, self.ledger, self.approvals)

    def test_report_has_asset_hash_licence_and_bundle_hash(self):
        r = self.validate()
        self.assertEqual(r['total_bundle_bytes'], 6)
        self.assertEqual(r['bundles'][0]['sha256'], hashlib.sha256(b'bundle').hexdigest())
        a = r['bundles'][0]['assets'][0]
        self.assertEqual((a['asset_id'], a['licence'], a['approval_status']), ('ID1', 'CC0', 'APPROVED'))
        self.assertEqual(a['sha256'], hashlib.sha256(b'asset').hexdigest())

    def test_reports_only_measured_sizes(self):
        sizes = self.validate()['size_measurements']
        self.assertEqual(sizes['unique_approved_source_bytes'], 5)
        self.assertEqual(sizes['bundle_file_bytes'], 6)
        self.assertIsNone(sizes['raw_uncompressed_build_bytes'])
        self.assertIsNone(sizes['compressed_build_bytes'])
        self.assertIsNone(sizes['per_device_tier_bytes'])
        self.assertIsNone(sizes['hosted_bytes'])
        self.assertIsNone(sizes['installed_bytes'])
        self.assertFalse(sizes['bundle_compression_verified'])

    def test_implicit_asset_also_must_be_approved(self):
        self.layout['bundles'][0]['assets'].append({'path': 'Assets/unknown.png', 'kind': 'implicit'})
        with self.assertRaisesRegex(ValueError, 'Unapproved BuildLayout asset'):
            self.validate()

    def test_pending_and_blocked_rejected(self):
        for status in ('PENDING', 'BLOCKED', ''):
            with self.subTest(status=status):
                self.write_ledger(status)
                with self.assertRaisesRegex(ValueError, 'not APPROVED'):
                    self.validate()

    def test_missing_ledger_status_rejected(self):
        self.ledger.write_text('asset_id,name\nID1,Artwork\n')
        with self.assertRaisesRegex(ValueError, 'approval_status'):
            self.validate()

    def test_locked_ghost_and_sayuri_rejected(self):
        for name in ('Assets/lxh_ghost_final.glb', 'Assets/Sayuri/model.fbx'):
            with self.subTest(name=name):
                self.layout['bundles'][0]['assets'][0]['path'] = name
                with self.assertRaisesRegex(ValueError, 'Unapproved BuildLayout asset'):
                    self.validate()

    def test_asset_changed_after_approval_rejected(self):
        (self.root / 'unity/source/Assets/art.bin').write_bytes(b'other')
        with self.assertRaisesRegex(ValueError, 'SHA-256 changed'):
            self.validate()

    def test_unlisted_bundle_rejected(self):
        (self.bundle_root / 'extra.bundle').write_bytes(b'extra')
        with self.assertRaisesRegex(ValueError, 'does not cover'):
            self.validate()

    def test_duplicate_bundle_rejected(self):
        self.layout['bundles'].append(self.layout['bundles'][0])
        with self.assertRaisesRegex(ValueError, 'Duplicate bundle'):
            self.validate()

    def test_layout_file_size_mismatch_rejected(self):
        self.layout['bundles'][0]['layout_size_bytes'] = 9
        with self.assertRaisesRegex(ValueError, 'size mismatch'):
            self.validate()

    def test_empty_layout_rejected(self):
        self.layout['bundles'] = []
        with self.assertRaisesRegex(ValueError, 'Empty BuildLayout'):
            self.validate()

    def test_incomplete_layout_rejected(self):
        self.layout['complete'] = False
        with self.assertRaisesRegex(ValueError, 'Incomplete'):
            self.validate()

    def test_exact_bundle_limit_rejected_without_allocating_data(self):
        with (self.bundle_root / 'core.bundle').open('wb') as f:
            f.truncate(200_000_000)
        self.layout['bundles'][0]['layout_size_bytes'] = 200_000_000
        with self.assertRaisesRegex(ValueError, 'below 200,000,000'):
            self.validate()

    def test_ledger_id_missing_rejected(self):
        self.approvals['assets'][0]['asset_id'] = 'MISSING'
        with self.assertRaisesRegex(ValueError, 'missing from ASSET_LEDGER'):
            self.validate()

    def test_unapproved_even_if_ledger_is_approved(self):
        self.approvals['assets'][0]['approved'] = False
        with self.assertRaisesRegex(ValueError, 'not approved'):
            self.validate()

    def test_unknown_inclusion_kind_rejected(self):
        self.layout['bundles'][0]['assets'][0]['kind'] = 'unknown'
        with self.assertRaisesRegex(ValueError, 'Unknown inclusion kind'):
            self.validate()

    def test_unknown_unity_builtin_asset_rejected(self):
        self.layout['bundles'][0]['assets'].append({'path': 'Resources/unity_builtin_extra', 'kind': 'implicit'})
        with self.assertRaisesRegex(ValueError, 'Unsupported or missing asset path'):
            self.validate()

    def test_empty_approval_rejected(self):
        self.approvals['assets'] = []
        with self.assertRaisesRegex(ValueError, 'No approved assets'):
            self.validate()


if __name__ == '__main__':
    unittest.main()
