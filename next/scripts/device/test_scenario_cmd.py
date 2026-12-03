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

class LauncherComponent(unittest.TestCase):
    PKG_NAME = "com.bugsee.sample.maui"

    def test_resolve_activity_brief_output(self):
        out = "priority=0 preferredOrder=0 match=0x108000 specificIndex=-1 isDefault=true\ncom.bugsee.sample.maui/crc64abc.MainActivity\n"
        self.assertEqual(s.launcher_component(out, self.PKG_NAME), "com.bugsee.sample.maui/crc64abc.MainActivity")

    def test_dumpsys_resolver_table_when_cmd_is_missing_api23(self):
        out = "Activity Resolver Table:\n  Non-Data Actions:\n      android.intent.action.MAIN:\n        7ad732d com.bugsee.sample.maui/crc64abc.MainActivity\n\nReceiver Resolver Table:\n"
        self.assertEqual(s.launcher_component(out, self.PKG_NAME), "com.bugsee.sample.maui/crc64abc.MainActivity")

    def test_dumpsys_with_providers_around_picks_the_main_activity(self):
        out = ("Registered ContentProviders:\n  com.bugsee.sample.maui/androidx.startup.InitializationProvider:\n"
               "Activity Resolver Table:\n  Non-Data Actions:\n      android.intent.action.MAIN:\n        7ad732d com.bugsee.sample.maui/crc64abc.MainActivity\n\n"
               "Receiver Resolver Table:\nProvider Resolver Table:\n  com.bugsee.sample.maui/androidx.startup.InitializationProvider\n"
               "Key Set Manager:\n  [com.bugsee.sample.maui]\nPackages:\n  Package [com.bugsee.sample.maui] (1):\n    codePath=/data/app/com.bugsee.sample.maui-1\n")
        self.assertEqual(s.launcher_component(out, self.PKG_NAME), "com.bugsee.sample.maui/crc64abc.MainActivity")

    def test_a_shell_error_is_not_a_component(self):
        self.assertIsNone(s.launcher_component("/system/bin/sh: cmd: not found\n", self.PKG_NAME))

    def test_other_package_is_ignored(self):
        self.assertIsNone(s.launcher_component("        7ad com.other/crc.MainActivity\n", self.PKG_NAME))


class AppPids(unittest.TestCase):
    PKG = "com.bugsee.sample.maui"
    PS = ("USER     PID   PPID  VSIZE  RSS     WCHAN    PC         NAME\n"
          "root      1     0     2760   1100  SyS_epoll_ 00000000 S /init\n"
          "u0_a64    4207  1223  1400000 90000 SyS_epoll_ 00000000 S com.bugsee.sample.maui\n"
          "u0_a65    4300  1223  1400000 90000 SyS_epoll_ 00000000 S com.other.app\n")

    def test_pidof_output_is_used_when_it_is_sane(self):
        self.assertEqual(s.app_pids("4207\n", self.PS, self.PKG), ["4207"])

    def test_empty_pidof_means_not_running(self):
        self.assertEqual(s.app_pids("", self.PS, self.PKG), [])

    def test_api23_pidof_that_lists_every_process_falls_back_to_ps(self):
        every = " ".join(str(n) for n in range(1, 120)) + "\n"
        self.assertEqual(s.app_pids(every, self.PS, self.PKG), ["4207"])

    def test_fallback_finds_nothing_when_the_app_is_not_in_ps(self):
        every = " ".join(str(n) for n in range(1, 120)) + "\n"
        self.assertEqual(s.app_pids(every, self.PS.replace("com.bugsee.sample.maui", "com.x"), self.PKG), [])

    def test_a_package_that_only_prefixes_another_name_is_not_a_match(self):
        self.assertEqual(s.app_pids("1 2 3 4 5 6 7 8 9 10\n", "u0_a1 99 1 0 0 x 0 S com.bugsee.sample.maui.extra\n", self.PKG), [])


if __name__ == "__main__":
    unittest.main()
