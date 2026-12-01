"""The CLI wrappers must refuse before anything is executed. Uses a fake adb/xcrun that records that it was (not) called."""
import os, stat, subprocess, sys, tempfile, unittest

HERE = os.path.dirname(os.path.abspath(__file__))
PHYSICAL = "PHYSICAL0000TEST"


class Cli(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.marker = os.path.join(self.tmp.name, "called")
        for tool in ("adb", "xcrun"):
            p = os.path.join(self.tmp.name, tool)
            with open(p, "w") as f:
                f.write('#!/bin/sh\necho "$@" >> "%s"\n' % self.marker)
            os.chmod(p, os.stat(p).st_mode | stat.S_IXUSR)
        self.env = {"PATH": self.tmp.name + ":/usr/bin:/bin", "BUGSEE_ADB": os.path.join(self.tmp.name, "adb"), "ANDROID_SERIAL": PHYSICAL}

    def tearDown(self):
        self.tmp.cleanup()

    def run_cli(self, script, *args):
        return subprocess.run([sys.executable, os.path.join(HERE, script), *args], env=self.env, capture_output=True, text=True, timeout=20, stdin=subprocess.DEVNULL)

    def called(self):
        return open(self.marker).read() if os.path.exists(self.marker) else ""

    def test_adb_refuses_physical_serial_without_executing(self):
        r = self.run_cli("adb_safe.py", "-s", PHYSICAL, "shell", "ls")
        self.assertEqual(r.returncode, 2)
        self.assertIn("refused", r.stderr)
        self.assertEqual(self.called(), "")

    def test_adb_refuses_unspecified_target_even_with_android_serial_env(self):
        r = self.run_cli("adb_safe.py", "shell", "ls")
        self.assertEqual(r.returncode, 2)
        self.assertEqual(self.called(), "")

    def test_adb_runs_for_an_emulator_serial(self):
        r = self.run_cli("adb_safe.py", "-s", "emulator-5554", "shell", "echo", "hi")
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertEqual(self.called().strip(), "-s emulator-5554 shell echo hi")

    def test_simctl_refuses_erase_without_executing(self):
        r = self.run_cli("simctl_safe.py", "erase", "all")
        self.assertEqual(r.returncode, 2)
        self.assertEqual(self.called(), "")

    def test_simctl_runs_through_xcrun(self):
        r = self.run_cli("simctl_safe.py", "list", "devices")
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertEqual(self.called().strip(), "simctl list devices")

    def test_device_list_hides_the_physical_phone(self):
        with open(os.path.join(self.tmp.name, "adb"), "w") as f:
            f.write('#!/bin/sh\nprintf "List of devices attached\\nemulator-5554\\tdevice\\n%s\\tdevice\\n"\n' % PHYSICAL)
        r = self.run_cli("adb_safe.py", "--list")
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertIn("emulator-5554", r.stdout)
        self.assertNotIn(PHYSICAL, r.stdout)


if __name__ == "__main__":
    unittest.main()
