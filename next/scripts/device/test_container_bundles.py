import os
import sys
import tempfile
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import container_bundles as cb


def make_zip(path, entries, method):
    with zipfile.ZipFile(path, "w", method) as z:
        for n, d in entries.items():
            z.writestr(n, d)


class ContainerBundles(unittest.TestCase):
    def setUp(self):
        self.t = tempfile.mkdtemp()
        self.src = os.path.join(self.t, "capture", "bundles")
        os.makedirs(self.src)

    def test_zstd_entries_are_rewritten_as_deflate(self):
        make_zip(os.path.join(self.src, "A.bundle.zip"), {"request.json": b'{"type":"bug"}', "x.viewtree.json": b"{}" * 50}, zipfile.ZIP_ZSTANDARD)
        out = os.path.join(self.t, "out")
        n = cb.export(self.src, out)
        self.assertEqual(n, 1)
        z = zipfile.ZipFile(os.path.join(out, "A.bundle.zip"))
        self.assertTrue(all(i.compress_type == zipfile.ZIP_DEFLATED for i in z.infolist()))
        self.assertEqual(z.read("request.json"), b'{"type":"bug"}')
        self.assertEqual(sorted(z.namelist()), ["request.json", "x.viewtree.json"])

    def test_issue_json_sidecars_and_non_bundles_are_ignored(self):
        make_zip(os.path.join(self.src, "A.bundle.zip"), {"a": b"1"}, zipfile.ZIP_STORED)
        open(os.path.join(self.src, "A.bundle.zip.issue.json"), "w").write("{}")
        open(os.path.join(self.src, "junk.txt"), "w").write("x")
        out = os.path.join(self.t, "out")
        self.assertEqual(cb.export(self.src, out), 1)
        self.assertEqual(os.listdir(out), ["A.bundle.zip"])

    def test_missing_source_directory_exports_nothing(self):
        self.assertEqual(cb.export(os.path.join(self.t, "nope"), os.path.join(self.t, "out")), 0)

    def test_corrupt_zip_is_skipped_not_fatal(self):
        open(os.path.join(self.src, "B.bundle.zip"), "wb").write(b"not a zip")
        make_zip(os.path.join(self.src, "A.bundle.zip"), {"a": b"1"}, zipfile.ZIP_DEFLATED)
        self.assertEqual(cb.export(self.src, os.path.join(self.t, "out")), 1)

    def test_bundles_dir_of_a_data_container(self):
        self.assertEqual(cb.bundles_dir("/c"), os.path.join("/c", "Library", "Caches", "com.bugsee.data", "capture", "bundles"))


if __name__ == "__main__":
    unittest.main()
