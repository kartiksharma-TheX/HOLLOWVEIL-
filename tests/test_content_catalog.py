import hashlib
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, 'tools/ci')
from validate_content_catalog import validate


class CatalogTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.approvals = {'assets': [{'name': 'A', 'author': 'B', 'licence': 'CC0', 'source_url': 'https://example.com/a', 'notice': 'No attribution', 'approved': True}]}
        self.catalog = {'schemaVersion': 1, 'contentBaseUrls': ['https://huggingface.co/datasets/account/content/resolve/main/v1', 'https://github.com/account/repository/releases/download/v1'],
                        'credits': [{'name': 'A', 'author': 'B', 'licence': 'CC0', 'sourceUrl': 'https://example.com/a', 'notice': 'No attribution'}],
                        'packs': [{'id': 'Core', 'night': 0, 'files': [self.file('core.bundle')]}, {'id': 'Night1', 'night': 1, 'files': [self.file('night.bundle')]}],
                        'addressablesCatalog': self.file('addressables.json')}

    def file(self, name):
        (self.root / name).write_bytes(b'data')
        return {'fileName': name, 'sizeBytes': 4, 'sha256': hashlib.sha256(b'data').hexdigest(), 'addressablesInternalId': 'https://example.com/' + name}

    def test_valid(self):
        self.assertEqual(validate(self.catalog, self.root, self.approvals), 3)

    def test_empty_catalog_blocked(self):
        self.catalog['packs'] = []
        with self.assertRaisesRegex(ValueError, 'Empty catalog'):
            validate(self.catalog, self.root, self.approvals)

    def test_bad_sha_blocked(self):
        self.catalog['packs'][0]['files'][0]['sha256'] = '0' * 64
        with self.assertRaisesRegex(ValueError, 'SHA-256 mismatch'):
            validate(self.catalog, self.root, self.approvals)

    def test_bundle_exact_limit_rejected(self):
        f = self.catalog['packs'][0]['files'][0]
        f['sizeBytes'] = 200_000_000
        with self.assertRaisesRegex(ValueError, 'Invalid file size'):
            validate(self.catalog, self.root, self.approvals)

    def test_missing_credits_blocked(self):
        self.catalog['credits'] = []
        with self.assertRaisesRegex(ValueError, 'Credits'):
            validate(self.catalog, self.root, self.approvals)

    def test_host_order(self):
        self.catalog['contentBaseUrls'].reverse()
        with self.assertRaisesRegex(ValueError, 'Primary'):
            validate(self.catalog, self.root, self.approvals)

    def test_filename_traversal(self):
        self.catalog['packs'][0]['files'][0]['fileName'] = '../core.bundle'
        with self.assertRaisesRegex(ValueError, 'Unsafe'):
            validate(self.catalog, self.root, self.approvals)


if __name__ == '__main__':
    unittest.main()
