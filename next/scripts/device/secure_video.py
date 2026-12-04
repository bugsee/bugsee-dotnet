#!/usr/bin/env python3
"""Video-frame pixel privacy: is the secure view's rectangle black in the frames of the recorded video of an uploaded/retained bug bundle?

  secure_video.py RUN_DIR     writes RUN_DIR/secure-video.json. Needs ffmpeg.

Ground truth: the device screenshot RUN_DIR/screenshot.png shows the secure entry in a known colour (magenta FF00FF); its bounding box is mapped to
video coordinates with the video's aux json (Android: paddingH/paddingV/screenW/screenH, content scaled to fit the video width; iOS: frameW/frameH in
points, the app letterboxed and centred in the screen). The video is read from the Android bundle in mock/bodies (*.video0.bgsfile, mp4) or the iOS bundle
exported to RUN_DIR/container-bundles (*.mov)."""
import glob
import json
import math
import os
import subprocess
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screenshot_check as sc

BLACK_SUM = 48          # channel sum under this is black (h264 black comes out near 0 after yuv->rgb)
MASKED_FRACTION = 0.95  # rect is masked when at least this much of it is black
LEAK_FRACTION = 0.05    # rect leaks when at least this much of it is the secret colour
CONTENT_FRACTION = 0.10  # a frame shows the app when this much of it outside the rect is not black
MAX_FRAMES = 24
INSET = 2
EPS = 1e-6  # float noise must not widen the rect by a pixel


def is_magenta(r, g, b):
    return r > 140 and b > 140 and g < 110


def color_bbox(rgb, w, h, pred):
    x0 = y0 = None
    x1 = y1 = -1
    n = 0
    for y in range(h):
        row = rgb[y * w * 3:(y + 1) * w * 3]
        for x in range(w):
            if pred(row[x * 3], row[x * 3 + 1], row[x * 3 + 2]):
                n += 1
                x0 = x if x0 is None else min(x0, x)
                y0 = y if y0 is None else min(y0, y)
                x1, y1 = max(x1, x), max(y1, y)
    return ((x0, y0, x1 + 1, y1 + 1), n) if n else (None, 0)


def android_mapping(ev, vw, vh):
    s = (vw - 2 * ev["paddingH"]) / float(ev["screenW"])
    return (s, ev["paddingH"], s, ev["paddingV"])  # video = screen * s + offset


def ios_mapping(ev, screen_w, screen_h):
    s = screen_w / float(ev["frameW"])
    return (1 / s, 0.0, 1 / s, -(screen_h - ev["frameH"] * s) / 2 / s)


def mapping_for(aux, vw, vh, screen_w, screen_h):
    evs = aux.get("events") or []
    if not evs:
        return None
    ev = evs[0]
    if "paddingH" in ev and "screenW" in ev:
        return android_mapping(ev, vw, vh)
    if "frameW" in ev:
        return ios_mapping(ev, screen_w, screen_h)
    return None


def map_rect(rect, m):
    sx, ox, sy, oy = m
    x0, y0, x1, y1 = rect
    return (int(math.floor(x0 * sx + ox + EPS)), int(math.floor(y0 * sy + oy + EPS)), int(math.ceil(x1 * sx + ox - EPS)), int(math.ceil(y1 * sy + oy - EPS)))


def inset(rect, n):
    x0, y0, x1, y1 = rect
    return (x0 + n, y0 + n, x1 - n, y1 - n) if x1 - x0 > 2 * n and y1 - y0 > 2 * n else rect


def frame_stats(rgb, w, h, rect):
    rx0, ry0, rx1, ry1 = rect
    rx0, ry0, rx1, ry1 = max(rx0, 0), max(ry0, 0), min(rx1, w), min(ry1, h)
    inside = black = mag = outside = outside_non = 0
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 3
            r, g, b = rgb[i], rgb[i + 1], rgb[i + 2]
            is_black = r + g + b < BLACK_SUM
            if rx0 <= x < rx1 and ry0 <= y < ry1:
                inside += 1
                black += is_black
                mag += is_magenta(r, g, b)
            else:
                outside += 1
                outside_non += not is_black
    return {"rect_pixels": inside, "rect_black_fraction": black / inside if inside else 0.0, "rect_magenta_pixels": mag,
            "outside_non_black_fraction": outside_non / outside if outside else 0.0}


def summarize(stats):
    leaking = masked = content = 0
    for s in stats:
        area = s["rect_pixels"] or 1
        leaking += s["rect_magenta_pixels"] / area >= LEAK_FRACTION
        masked += s["rect_black_fraction"] >= MASKED_FRACTION
        content += s["outside_non_black_fraction"] >= CONTENT_FRACTION
    last = stats[-1] if stats else None
    return {"last_masked": bool(last and last["rect_black_fraction"] >= MASKED_FRACTION), "frames": len(stats), "leaking_frames": leaking, "masked_frames": masked, "content_frames": content,
            "max_rect_magenta_pixels": max([s["rect_magenta_pixels"] for s in stats] or [0])}


def decode_frames(video_path, w, h):
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", video_path, "-fps_mode", "passthrough", "-frames:v", "400", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         capture_output=True, check=True).stdout
    size = w * h * 3
    frames = [out[i:i + size] for i in range(0, len(out) - size + 1, size)]
    step = max(1, len(frames) // MAX_FRAMES)
    return frames[::step]


def probe_size(video_path):
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height", "-of", "csv=p=0", video_path],
                         capture_output=True, text=True, check=True).stdout.strip().split(",")
    return int(out[0]), int(out[1])


def find_video(run_dir):
    """(video bytes, suffix, aux dict) of the biggest recorded video among the bundles of the run."""
    best = None
    zips = glob.glob(os.path.join(run_dir, "mock", "bodies", "*PUT*")) + glob.glob(os.path.join(run_dir, "container-bundles", "*.zip"))
    for f in zips:
        try:
            z = zipfile.ZipFile(f)
        except zipfile.BadZipFile:
            continue
        for n in z.namelist():
            if n.endswith(".video0.bgsfile") or n.endswith(".mov"):
                base = n.rsplit(".", 2)[0] if n.endswith(".bgsfile") else n[:-4]
                aux = next((a for a in z.namelist() if a.startswith(base) and a.endswith("aux.json")), None)
                data = z.read(n)
                if best is None or len(data) > len(best[0]):
                    best = (data, ".mp4" if n.endswith(".bgsfile") else ".mov", json.loads(z.read(aux)) if aux else {})
    return best


def main(run_dir):
    found = find_video(run_dir)
    if not found:
        print("no video in the bundles of", run_dir, file=sys.stderr)
        return 1
    data, suffix, aux = found
    vp = os.path.join(run_dir, "report-video" + suffix)
    open(vp, "wb").write(data)
    truth = open(os.path.join(run_dir, "screenshot.png"), "rb").read()
    sw, sh, bpp, rows = sc._decode(truth)
    rgb = b"".join(bytes(r[x * bpp + c] for x in range(sw) for c in range(3)) for r in rows)
    box, n = color_bbox(rgb, sw, sh, is_magenta)
    vw, vh = probe_size(vp)
    m = mapping_for(aux, vw, vh, sw, sh)
    result = {"video": os.path.basename(vp), "video_size": [vw, vh], "truth_rect_pixels": n, "truth_rect": box}
    if box and m:
        rect = inset(map_rect(box, m), INSET)  # video compression and rounding blur the edge: measure the core
        result["video_rect"] = rect
        stats = [frame_stats(f, vw, vh, rect) for f in decode_frames(vp, vw, vh)]
        result.update(summarize(stats))
        result["per_frame"] = stats
    json.dump(result, open(os.path.join(run_dir, "secure-video.json"), "w"), indent=1)
    print(json.dumps({k: v for k, v in result.items() if k != "per_frame"}))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
