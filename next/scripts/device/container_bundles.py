#!/usr/bin/env python3
"""Export the bug bundles the iOS SDK keeps in the app container as standard (deflate) zips.

iOS uploads through a background session, so the mock ingest never sees the PUT; the bundle stays in
<data container>/Library/Caches/com.bugsee.data/capture/bundles/*.bundle.zip. Its entries use zstd (zip method 93), which .NET's ZipArchive
cannot read, so each bundle is rewritten with deflate (needs Python 3.14 zipfile zstd support).
  container_bundles.py DATA_CONTAINER OUT_DIR"""
import os
import sys
import zipfile


def bundles_dir(container):
    return os.path.join(container, "Library", "Caches", "com.bugsee.data", "capture", "bundles")


def export(src_dir, out_dir):
    """Rewrite every *.bundle.zip of src_dir into out_dir; returns how many were written. Unreadable zips are skipped."""
    if not os.path.isdir(src_dir):
        return 0
    n = 0
    for name in sorted(os.listdir(src_dir)):
        if not name.endswith(".bundle.zip"):
            continue
        try:
            with zipfile.ZipFile(os.path.join(src_dir, name)) as zin:
                data = [(i.filename, zin.read(i)) for i in zin.infolist()]
        except (zipfile.BadZipFile, NotImplementedError):
            continue
        os.makedirs(out_dir, exist_ok=True)
        with zipfile.ZipFile(os.path.join(out_dir, name), "w", zipfile.ZIP_DEFLATED) as zout:
            for fn, d in data:
                zout.writestr(fn, d)
        n += 1
    return n


if __name__ == "__main__":
    print(export(bundles_dir(sys.argv[1]), sys.argv[2]))
