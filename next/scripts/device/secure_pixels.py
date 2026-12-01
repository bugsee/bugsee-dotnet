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


def main(run_dir):
    truth = open(os.path.join(run_dir, "screenshot.png"), "rb").read()
    report_png = None
    for f in sorted(glob.glob(os.path.join(run_dir, "mock", "bodies", "*PUT*"))):
        try:
            z = zipfile.ZipFile(f)
        except zipfile.BadZipFile:
            continue
        for n in z.namelist():
            if n.endswith("screenshot.bgsfile"):
                with tempfile.TemporaryDirectory() as t:
                    w, p = os.path.join(t, "s.webp"), os.path.join(t, "s.png")
                    open(w, "wb").write(z.read(n))
                    subprocess.run(["dwebp", w, "-o", p], capture_output=True, check=True)
                    report_png = open(p, "rb").read()
                break
        if report_png:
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
