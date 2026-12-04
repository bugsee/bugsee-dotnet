import os
import struct
import sys
import unittest
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import screenshot_check as sc


def png(w, h, pixel, color_type=2, rows=None, filt=0):
    """Minimal PNG, 8 bit, color type 2 (RGB) or 6 (RGBA), every row the given filter type 0 unless rows are given."""
    bpp = 3 if color_type == 2 else 4
    raw = b""
    for y in range(h):
        row = rows[y] if rows else pixel * w
        raw += bytes([filt]) + row
    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")


class ScreenshotCheck(unittest.TestCase):
    def test_all_black_is_black(self):
        r = sc.analyze(png(10, 10, b"\x00\x00\x00"))
        self.assertTrue(r["black"])
        self.assertEqual(r["non_black_fraction"], 0.0)

    def test_white_is_not_black(self):
        r = sc.analyze(png(10, 10, b"\xff\xff\xff"))
        self.assertFalse(r["black"])
        self.assertEqual(r["non_black_fraction"], 1.0)

    def test_rgba_half_content(self):
        rows = [b"\x00\x00\x00\xff" * 4 if y < 2 else b"\x10\x80\x20\xff" * 4 for y in range(4)]
        r = sc.analyze(png(4, 4, None, color_type=6, rows=rows))
        self.assertAlmostEqual(r["non_black_fraction"], 0.5)
        self.assertFalse(r["black"])

    def test_sub_filter_rows_are_decoded(self):
        # filter 1 (Sub): first pixel white, next pixels add 0 => all white
        row = b"\xff\xff\xff" + b"\x00" * 9
        r = sc.analyze(png(4, 1, None, rows=[row], filt=1))
        self.assertEqual(r["non_black_fraction"], 1.0)

    def test_near_black_threshold(self):
        self.assertTrue(sc.analyze(png(5, 5, b"\x02\x02\x02"))["black"])

    def test_not_a_png_raises(self):
        with self.assertRaises(ValueError):
            sc.analyze(b"nope")

    def test_color_found(self):
        data = png(4, 4, b"\xff\x00\xff")
        self.assertEqual(sc.count_color(data, (255, 0, 255)), 16)
        self.assertEqual(sc.count_color(data, (0, 0, 0)), 0)

    def test_near_color_counts_within_tolerance(self):
        data = png(4, 4, b"\xfa\x04\xfb")
        self.assertEqual(sc.count_color(data, (255, 0, 255)), 0)
        self.assertEqual(sc.near_color_count(data, (255, 0, 255), 12), 16)
        self.assertEqual(sc.near_color_count(data, (255, 0, 255), 2), 0)

    def test_pixel_report_json(self):
        shot = png(4, 4, b"\xff\x00\xff")
        masked = png(4, 4, b"\x00\x00\x00")
        r = sc.secure_pixels(shot, masked, (255, 0, 255), 12)
        self.assertEqual(r, {"ground_truth_pixels": 16, "report_pixels": 0})


if __name__ == "__main__":
    unittest.main()
