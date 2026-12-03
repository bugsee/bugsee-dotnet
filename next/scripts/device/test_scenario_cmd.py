import unittest

import device_guard as g
import scenario_cmd as s

PKG = "com.bugsee.sample.maui/crc64abc.MainActivity"  # an explicit component: `am start -p pkg` with extras did not resolve on the test emulator


class AmStart(unittest.TestCase):
    def test_builds_launcher_intent_with_string_extras(self):
        a = s.am_start_args(PKG, {"scenario": "smoke", "endpoint": "http://127.0.0.1:8196", "nonce": "abc123"})
        self.assertEqual(a[:2], ["shell", "am"])
        self.assertIn("start", a)
        self.assertEqual(a[a.index("-n") + 1], PKG)
        self.assertNotIn("-p", a)
        i = a.index("scenario")
        self.assertEqual(a[i - 1:i + 2], ["--es", "scenario", "smoke"])

    def test_refuses_non_loopback_endpoint(self):
        with self.assertRaises(g.GuardError):
            s.am_start_args(PKG, {"scenario": "smoke", "endpoint": "https://api.bugsee.com"})

    def test_refuses_unknown_scenario_and_shell_metacharacters(self):
        with self.assertRaises(g.GuardError):
            s.am_start_args(PKG, {"scenario": "nope"})
        with self.assertRaises(g.GuardError):
            s.am_start_args(PKG, {"scenario": "smoke", "nonce": "a; rm -rf /"})

    def test_refuses_a_token_extra(self):
        with self.assertRaises(g.GuardError):
            s.am_start_args(PKG, {"scenario": "smoke", "token": "abc"})


class SimctlLaunch(unittest.TestCase):
    def test_launch_args(self):
        a = s.simctl_launch_args("booted", "com.bugsee.sample.maui", {"scenario": "smoke", "endpoint": "http://127.0.0.1:8196"})
        self.assertEqual(a[0], "launch")
        self.assertIn("--scenario", a)
        self.assertEqual(a[a.index("--scenario") + 1], "smoke")
        g.check_simctl_args(a)

    def test_refuses_bad_endpoint(self):
        with self.assertRaises(g.GuardError):
            s.simctl_launch_args("booted", "x", {"scenario": "smoke", "endpoint": "http://192.168.0.2:1"})



class FacadeScenario(unittest.TestCase):
    def test_facade_scenario_is_allowed(self):
        a = s.am_start_args(PKG, {"scenario": "facade", "endpoint": "http://127.0.0.1:8196", "nonce": "abc123"})
        self.assertIn("facade", a)

    def test_unknown_scenario_still_refused(self):
        with self.assertRaises(g.GuardError):
            s.am_start_args(PKG, {"scenario": "facadex", "endpoint": "http://127.0.0.1:8196"})

class DevicectlLaunch(unittest.TestCase):
    LAN = "192.168.1.20"

    def test_builds_launch_args_with_environment_json(self):
        import json
        a = s.devicectl_launch_args(g.ALLOWED_IOS_UDID, g.SAMPLE_BUNDLE_ID, {"scenario": "smoke", "endpoint": "http://192.168.1.20:8231", "nonce": "n1", "crash-signals": "default"}, self.LAN)
        self.assertEqual(a[:3], ["device", "process", "launch"])
        self.assertEqual(a[-1], g.SAMPLE_BUNDLE_ID)
        env = json.loads(a[a.index("--environment-variables") + 1])
        self.assertEqual(env, {"BUGSEE_SCENARIO": "smoke", "BUGSEE_ENDPOINT": "http://192.168.1.20:8231", "BUGSEE_NONCE": "n1", "BUGSEE_CRASH_SIGNALS": "default"})
        self.assertEqual(a[a.index("--device") + 1], g.ALLOWED_IOS_UDID)
        self.assertIn("--terminate-existing", a)

    def test_refuses_other_endpoints_and_keys(self):
        for ep in ("http://192.168.1.21:8231", "https://api.bugsee.com", "http://127.0.0.1:8231"):
            with self.subTest(ep=ep), self.assertRaises(g.GuardError):
                s.devicectl_launch_args(g.ALLOWED_IOS_UDID, g.SAMPLE_BUNDLE_ID, {"scenario": "smoke", "endpoint": ep}, self.LAN)
        with self.assertRaises(g.GuardError):
            s.devicectl_launch_args(g.ALLOWED_IOS_UDID, g.SAMPLE_BUNDLE_ID, {"scenario": "smoke", "token": "x"}, self.LAN)
        with self.assertRaises(g.GuardError):
            s.devicectl_launch_args(g.ALLOWED_IOS_UDID, g.SAMPLE_BUNDLE_ID, {"scenario": "nope"}, self.LAN)


if __name__ == "__main__":
    unittest.main()
