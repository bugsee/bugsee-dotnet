#!/usr/bin/env python3
"""Write RUN_DIR/secure-pixels.json: pixels of the secure entry's colour (magenta FF00FF) in the device screenshot and in the screenshot of the uploaded report.
  secure_pixels.py RUN_DIR      needs `dwebp` (the report screenshot is WebP inside a .screenshot.bgsfile entry of the bundle)."""
import glob
import json
import os
import subprocess
import sys
import tempfile
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screenshot_check as sc

MAGENTA, TOL = (255, 0, 255), 12


def report_screenshot_entry(names):
    """(entry name, kind) of the screenshot inside a bundle: Android `*.screenshot.bgsfile` (WebP), iOS `screenshot_0.jpg`; None if absent."""
    for n in names:
        if n.endswith("screenshot.bgsfile"):
            return n, "webp"
        if n.startswith("screenshot_") and n.endswith(".jpg"):
            return n, "jpg"
    return None


def to_png(data, kind, tmp):
    src, dst = os.path.join(tmp, "s." + kind), os.path.join(tmp, "s.png")
    open(src, "wb").write(data)
    if kind == "webp":
        subprocess.run(["dwebp", src, "-o", dst], capture_output=True, check=True)
    else:
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, dst], capture_output=True, check=True)
    return open(dst, "rb").read()


def main(run_dir):
    truth = open(os.path.join(run_dir, "screenshot.png"), "rb").read()
    report_png = None
    for f in sorted(glob.glob(os.path.join(run_dir, "mock", "bodies", "*PUT*")) + glob.glob(os.path.join(run_dir, "container-bundles", "*.zip"))):
        try:
            z = zipfile.ZipFile(f)
        except zipfile.BadZipFile:
            continue
        hit = report_screenshot_entry(z.namelist())
        if hit:
            with tempfile.TemporaryDirectory() as t:
                report_png = to_png(z.read(hit[0]), hit[1], t)
            break
    if report_png is None:
        print("no report screenshot in", run_dir, file=sys.stderr)
        return 1
    r = sc.secure_pixels(truth, report_png, MAGENTA, TOL)
    json.dump(r, open(os.path.join(run_dir, "secure-pixels.json"), "w"))
    print(json.dumps(r))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
