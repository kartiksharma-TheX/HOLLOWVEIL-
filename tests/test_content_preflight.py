import csv
import hashlib
import importlib.util
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location('content_preflight', 'tools/ci/validate_content_plan.py')
preflight = importlib.util.module_from_spec(spec)
spec.loader.exec_module(preflight)


class PreflightTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / 'asset.bin').write_bytes(b'test bytes')
        self.asset = dict(asset_id='ID1', path='asset.bin', name='Test asset', author='Author',
                          source_url='https://example.com/source', preview_url='https://example.com/preview',
                          licence='CC0', size_bytes=10, sha256=hashlib.sha256(b'test bytes').hexdigest(),
                          notice='No attribution required', approved=True, approval_reference='owner approval 1')
        self.ledger = self.root / 'ledger.csv'
        with self.ledger.open('w', newline='') as f:
            writer = csv.DictWriter(f, fieldnames=['asset_id', 'name', 'author', 'source_url', 'licence', 'approval_status'])
            writer.writeheader()
            writer.writerow({**{k: self.asset[k] for k in writer.fieldnames if k != 'approval_status'}, 'approval_status': 'APPROVED'})

    def run_check(self):
        return preflight.validate({'assets': [self.asset]}, self.root, self.ledger)

    def test_valid_record(self):
        self.assertEqual(self.run_check(), 1)

    def test_empty_is_blocked(self):
        with self.assertRaisesRegex(ValueError, 'No approved assets'):
            preflight.validate({'assets': []}, self.root, self.ledger)

    def test_requires_owner_approval(self):
        self.asset['approved'] = False
        with self.assertRaisesRegex(ValueError, 'not approved'):
            self.run_check()

    def test_blocks_changed_asset(self):
        (self.root / 'asset.bin').write_bytes(b'changed!!!')
        with self.assertRaisesRegex(ValueError, 'SHA-256 changed'):
            self.run_check()

    def test_blocks_unapproved_licence(self):
        self.asset['licence'] = 'CC-BY-NC'
        with self.assertRaisesRegex(ValueError, 'Licence not allowed'):
            self.run_check()

    def test_blocks_missing_preview(self):
        self.asset['preview_url'] = ''
        with self.assertRaisesRegex(ValueError, 'preview'):
            self.run_check()

    def test_blocks_ghost_hash_even_under_other_name(self):
        self.asset['sha256'] = preflight.BLOCKED_GHOST
        with self.assertRaisesRegex(ValueError, 'ghost'):
            self.run_check()

    def test_blocks_sayuri_name(self):
        self.asset['path'] = 'Sayuri/a.fbx'
        with self.assertRaisesRegex(ValueError, 'Blocked asset'):
            self.run_check()

    def test_blocks_path_traversal(self):
        self.asset['path'] = '../asset.bin'
        with self.assertRaisesRegex(ValueError, 'Unsafe'):
            self.run_check()

    def test_ledger_must_match(self):
        self.asset['author'] = 'Other'
        with self.assertRaisesRegex(ValueError, 'Ledger does not match'):
            self.run_check()


if __name__ == '__main__':
    unittest.main()
