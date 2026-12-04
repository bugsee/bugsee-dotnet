#!/usr/bin/env python3
"""Stdlib PNG analysis for emulator screenshots: is the screen black (a held startup), and how many pixels have a given colour.
  screenshot_check.py FILE.png [--color R,G,B]   -> JSON"""
import json
import struct
import sys
import zlib

BLACK_LEVEL = 8  # a channel sum under this counts as black


def _decode(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    pos, idat, w = 8, b"", None
    while pos < len(data):
        n, = struct.unpack(">I", data[pos:pos + 4])
        t, body = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + n]
        pos += 12 + n
        if t == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", body[:10])
            if depth != 8 or ctype not in (2, 6):
                raise ValueError("unsupported PNG (need 8 bit RGB/RGBA)")
        elif t == b"IDAT":
            idat += body
    if w is None:
        raise ValueError("no IHDR")
    bpp = 3 if ctype == 2 else 4
    raw, stride, prev, rows = zlib.decompress(idat), w * bpp, bytearray(w * bpp), []
    for y in range(h):
        f, line = raw[y * (stride + 1)], bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            if f == 1: line[i] = (line[i] + a) & 255
            elif f == 2: line[i] = (line[i] + b) & 255
            elif f == 3: line[i] = (line[i] + ((a + b) >> 1)) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(line)
        prev = line
    return w, h, bpp, rows


def analyze(data):
    w, h, bpp, rows = _decode(data)
    non = sum(1 for r in rows for x in range(w) if r[x * bpp] + r[x * bpp + 1] + r[x * bpp + 2] >= BLACK_LEVEL)
    frac = non / float(w * h)
    return {"width": w, "height": h, "non_black_fraction": frac, "black": frac < 0.01}


def count_color(data, rgb):
    w, h, bpp, rows = _decode(data)
    return sum(1 for r in rows for x in range(w) if (r[x * bpp], r[x * bpp + 1], r[x * bpp + 2]) == tuple(rgb))


def near_color_count(data, rgb, tol):
    w, h, bpp, rows = _decode(data)
    return sum(1 for r in rows for x in range(w)
               if abs(r[x * bpp] - rgb[0]) <= tol and abs(r[x * bpp + 1] - rgb[1]) <= tol and abs(r[x * bpp + 2] - rgb[2]) <= tol)


def secure_pixels(ground_truth_png, report_png, rgb, tol):
    """How many pixels of the secure view's colour the device screenshot (ground truth) and the report screenshot hold."""
    return {"ground_truth_pixels": near_color_count(ground_truth_png, rgb, tol), "report_pixels": near_color_count(report_png, rgb, tol)}


if __name__ == "__main__":
    d = open(sys.argv[1], "rb").read()
    out = analyze(d)
    if "--color" in sys.argv:
        out["color_pixels"] = count_color(d, [int(v) for v in sys.argv[sys.argv.index("--color") + 1].split(",")])
    print(json.dumps(out))
