"""Fails if any file under next/ carries a real device identifier (an iPhone UDID, an adb serial or a wireless-adb mDNS name).
The allowed devices are configured locally (BUGSEE_DEVICE_ALLOW_* or the untracked devices.local.json), never committed; evidence uses placeholders."""
import os, re, unittest

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SKIP_DIRS = {"bin", "obj", "__pycache__", ".git", "node_modules", ".vs"}
SKIP_FILES = {"devices.local.json"}  # gitignored, holds the real ids by design
PLACEHOLDERS = ("<allowed-android-device>", "<allowed-ios-device>")
PATTERNS = {
    "iPhone UDID": re.compile(r"\b0000[89][0-9A-Fa-f]{3}-[0-9A-Fa-f]{16}\b"),
    # an old-style 40-hex UDID; bare 40-hex strings are git commit ids, so only when labelled as a device id
    "40-hex device id": re.compile(r"(?i)(?:udid|serial|device[ _-]?id(?:entifier)?)\W{1,4}[0-9a-f]{40}\b"),
    "wireless adb name": re.compile(r"adb-[A-Z0-9]+-[A-Za-z0-9]+\._adb-tls-connect"),
}
DEVICE_ID_KEYS = re.compile(r'"(?:serial|udid|deviceIdentifier)"\s*:\s*"([^"]*)"')
SERIAL_OK = re.compile(r"^emulator-\d{4}$")
TEXT_EXT = {".json", ".md", ".py", ".cs", ".csproj", ".props", ".txt", ".yml", ".yaml", ".sh", ".xml", ".plist", ".log", ".sln", ".targets"}


def files():
    for d, dirs, names in os.walk(ROOT):
        dirs[:] = [x for x in dirs if x not in SKIP_DIRS]
        for n in names:
            if n not in SKIP_FILES and os.path.splitext(n)[1].lower() in TEXT_EXT:
                yield os.path.join(d, n)


def scan_text(text):
    """Return a list of findings; placeholders are removed first so they never match."""
    for ph in PLACEHOLDERS:
        text = text.replace(ph, "")
    found = [(name, m.group(0)[:6] + "...") for name, rx in PATTERNS.items() for m in rx.finditer(text)]
    return found


class ScanRules(unittest.TestCase):
    def test_detects_the_shapes(self):
        self.assertTrue(scan_text("udid " + "00008" + "140-" + "0123456789ABCDEF"))
        self.assertTrue(scan_text("adb-" + "ABCDE12345-xYz123._adb-tls-connect._tcp"))
        self.assertTrue(scan_text("udid: " + "a1" * 20))
        self.assertEqual(scan_text("commit " + "a1" * 20), [])

    def test_allows_placeholders_and_emulators(self):
        self.assertEqual(scan_text('"serial": "<allowed-android-device>", "udid": "<allowed-ios-device>", "emulator-5554"'), [])


class RepoScan(unittest.TestCase):
    def test_no_real_device_ids_under_next(self):
        bad = []
        for path in files():
            try:
                with open(path, encoding="utf-8") as f:
                    text = f.read()
            except (OSError, UnicodeDecodeError):
                continue
            for name, what in scan_text(text):
                bad.append("%s: %s %s" % (os.path.relpath(path, ROOT), name, what))
            for m in DEVICE_ID_KEYS.finditer(text):
                v = m.group(1)
                if v not in PLACEHOLDERS and not SERIAL_OK.match(v):
                    bad.append("%s: device id field with %r" % (os.path.relpath(path, ROOT), v[:6] + "..."))
        self.assertEqual(bad, [], "real device identifiers found; use the placeholders")


if __name__ == "__main__":
    unittest.main()
