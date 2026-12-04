import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import secure_pixels as sp


class ReportScreenshotEntry(unittest.TestCase):
    def test_android_webp_entry(self):
        self.assertEqual(sp.report_screenshot_entry(["a.json", "x.screenshot.bgsfile"]), ("x.screenshot.bgsfile", "webp"))

    def test_ios_jpeg_entry(self):
        self.assertEqual(sp.report_screenshot_entry(["request.json", "screenshot_0.jpg"]), ("screenshot_0.jpg", "jpg"))

    def test_none(self):
        self.assertIsNone(sp.report_screenshot_entry(["request.json"]))


if __name__ == "__main__":
    unittest.main()
