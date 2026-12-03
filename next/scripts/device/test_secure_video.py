import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import secure_video as sv

MAG, BLK, WHT = (255, 0, 255), (0, 0, 0), (255, 255, 255)


def frame(w, h, fill, rect=None, rect_color=None):
    px = bytearray(bytes(fill) * (w * h))
    if rect:
        x0, y0, x1, y1 = rect
        for y in range(y0, y1):
            for x in range(x0, x1):
                px[(y * w + x) * 3:(y * w + x) * 3 + 3] = bytes(rect_color)
    return bytes(px)


class Bbox(unittest.TestCase):
    def test_bbox_of_magenta(self):
        f = frame(20, 10, WHT, (4, 2, 9, 5), MAG)
        self.assertEqual(sv.color_bbox(f, 20, 10, sv.is_magenta), ((4, 2, 9, 5), 15))

    def test_no_magenta_is_none(self):
        self.assertEqual(sv.color_bbox(frame(5, 5, WHT), 5, 5, sv.is_magenta), (None, 0))

    def test_lossy_magenta_still_counts_but_white_text_does_not(self):
        self.assertTrue(sv.is_magenta(230, 40, 220))
        self.assertFalse(sv.is_magenta(255, 255, 255))
        self.assertFalse(sv.is_magenta(0, 0, 0))
        self.assertFalse(sv.is_magenta(40, 90, 110))  # the dark teal buttons


class Mapping(unittest.TestCase):
    def test_android_padding_mapping(self):
        # screen 1080x2400 in a 640x640 video with 176 px horizontal padding: scale 288/1080
        m = sv.android_mapping({"screenW": 1080, "screenH": 2400, "paddingH": 176, "paddingV": 0}, 640, 640)
        self.assertEqual(sv.map_rect((42, 250, 1038, 352), m), (187, 66, 453, 94))

    def test_ios_letterbox_mapping(self):
        # 1320x2868 screen showing a 320x480 point app centred vertically: scale 4.125, top offset 444
        m = sv.ios_mapping({"frameW": 320, "frameH": 480}, 1320, 2868)
        self.assertEqual(sv.map_rect((66, 700, 1254, 840), m), (16, 62, 304, 96))

    def test_choose_mapping_by_aux_shape(self):
        self.assertIsNotNone(sv.mapping_for({"events": [{"paddingH": 1, "paddingV": 0, "screenW": 10, "screenH": 20}]}, 8, 8, 10, 20))
        self.assertIsNotNone(sv.mapping_for({"events": [{"frameW": 320, "frameH": 480}]}, 8, 8, 10, 20))
        self.assertIsNone(sv.mapping_for({"events": []}, 8, 8, 10, 20))


class Inset(unittest.TestCase):
    def test_inset_shrinks_every_side(self):
        self.assertEqual(sv.inset((10, 10, 50, 30), 2), (12, 12, 48, 28))

    def test_tiny_rect_is_left_alone(self):
        self.assertEqual(sv.inset((10, 10, 13, 30), 2), (10, 10, 13, 30))


class Analysis(unittest.TestCase):
    RECT = (4, 2, 9, 5)

    def test_masked_frame(self):
        s = sv.frame_stats(frame(20, 10, WHT, self.RECT, BLK), 20, 10, self.RECT)
        self.assertEqual(s["rect_black_fraction"], 1.0)
        self.assertEqual(s["rect_magenta_pixels"], 0)
        self.assertEqual(s["outside_non_black_fraction"], 1.0)

    def test_leaking_frame(self):
        s = sv.frame_stats(frame(20, 10, WHT, self.RECT, MAG), 20, 10, self.RECT)
        self.assertEqual(s["rect_black_fraction"], 0.0)
        self.assertEqual(s["rect_magenta_pixels"], 15)

    def test_all_black_frame_has_no_outside_content(self):
        s = sv.frame_stats(frame(20, 10, BLK), 20, 10, self.RECT)
        self.assertEqual(s["outside_non_black_fraction"], 0.0)

    def test_summary_counts_masked_leaking_and_blank_frames(self):
        fs = [sv.frame_stats(frame(20, 10, WHT, self.RECT, c), 20, 10, self.RECT) for c in (WHT, MAG, BLK)]
        fs.append(sv.frame_stats(frame(20, 10, BLK), 20, 10, self.RECT))
        r = sv.summarize(fs)
        self.assertEqual(r["frames"], 4)
        self.assertEqual(r["leaking_frames"], 1)
        self.assertEqual(r["masked_frames"], 2)  # the white one is neither: not black, not magenta (pre-mount frame)
        self.assertEqual(r["content_frames"], 3)
        self.assertEqual(r["max_rect_magenta_pixels"], 15)
        self.assertTrue(r["last_masked"])

    def test_last_masked_is_false_when_the_final_frame_is_not_black(self):
        fs = [sv.frame_stats(frame(20, 10, WHT, self.RECT, c), 20, 10, self.RECT) for c in (BLK, WHT)]
        self.assertFalse(sv.summarize(fs)["last_masked"])


if __name__ == "__main__":
    unittest.main()
