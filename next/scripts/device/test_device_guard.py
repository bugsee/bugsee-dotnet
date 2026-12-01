"""Tests for the device allowlist guard. Run: python3 -m unittest discover -s next/scripts/device -v
The physical phone attached to the dev machine (serial below) must never be a target of any helper."""
import os, unittest

import device_guard as g

PHYSICAL = "PHYSICAL0000TEST"


class AdbGuard(unittest.TestCase):
    def ok(self, *args):
        return g.check_adb_args(list(args))

    def refused(self, *args):
        with self.assertRaises(g.GuardError):
            g.check_adb_args(list(args))

    def test_allows_explicit_emulator_serial(self):
        self.assertEqual(self.ok("-s", "emulator-5554", "shell", "getprop"), ["-s", "emulator-5554", "shell", "getprop"])
        self.ok("-s", "emulator-5556", "logcat", "-d")

    def test_refuses_the_physical_serial(self):
        self.refused("-s", PHYSICAL, "shell", "ls")
        self.refused("-s", PHYSICAL, "install", "a.apk")
        self.refused("-s", PHYSICAL, "reboot")

    def test_refuses_a_second_serial_option(self):
        self.refused("-s", "emulator-5554", "-s", PHYSICAL, "shell")

    def test_refuses_unspecified_and_implicit_targets(self):
        self.refused("shell", "ls")
        self.refused("-d", "shell", "ls")
        self.refused("-e", "shell", "ls")

    def test_guard_names_no_device_serial(self):
        self.assertFalse(hasattr(g, "KNOWN_PHYSICAL_SERIALS"))

    def test_refuses_unspecified_target(self):
        self.refused("shell", "ls")
        self.refused("install", "a.apk")
        self.refused()
        self.refused("logcat")

    def test_refuses_implicit_target_selectors(self):
        self.refused("-d", "shell", "ls")
        self.refused("-e", "shell", "ls")
        self.refused("-t", "1", "shell")
        self.refused("-a", "shell")
        self.refused("-H", "host", "-s", "emulator-5554", "shell")
        self.refused("-P", "5037", "-s", "emulator-5554", "shell")
        self.refused("--serial", "emulator-5554", "shell")

    def test_refuses_non_emulator_serials(self):
        for s in ("", "emulator", "emulator-", "emulator-55", "emulator-5554x", "emulator-5554 ", "xemulator-5554", "192.168.1.5:5555",
                  "R5CT1234567", "emulator-5555", "emulator-5586", "emulator-5552", "EMULATOR-5554", "emulator-05554"):
            with self.subTest(serial=s):
                self.refused("-s", s, "shell")

    def test_serial_must_be_the_first_option(self):
        self.refused("shell", "-s", "emulator-5554", "ls")

    def test_missing_subcommand_refused(self):
        self.refused("-s", "emulator-5554")

    def test_refuses_server_and_transport_commands(self):
        for c in ("kill-server", "start-server", "connect", "disconnect", "pair", "tcpip", "usb", "reconnect", "mdns", "devices", "wait-for-any-device"):
            with self.subTest(cmd=c):
                self.refused("-s", "emulator-5554", c)

    def test_sanitized_env_drops_android_serial_and_adb_options(self):
        env = g.sanitized_env({"ANDROID_SERIAL": PHYSICAL, "ADB_SERVER_SOCKET": "tcp:host:5037", "PATH": "/bin", "ANDROID_ADB_SERVER_ADDRESS": "x"})
        self.assertEqual(env, {"PATH": "/bin"})

    def test_device_list_only_shows_emulators(self):
        out = "List of devices attached\nemulator-5554\tdevice\n" + PHYSICAL + "\tdevice\nemulator-5556\toffline\n"
        self.assertEqual(g.emulators_in_device_list(out), [("emulator-5554", "device"), ("emulator-5556", "offline")])

    def test_older_images_report_qemu_in_ro_kernel_qemu(self):
        # API 29 images leave ro.boot.qemu empty and set ro.kernel.qemu=1 (seen on the Pixel_4 AVD)
        g.require_emulator("emulator-5556", lambda args: "1\n" if args[-1] == "ro.kernel.qemu" else "")
        with self.assertRaises(g.GuardError):
            g.require_emulator("emulator-5556", lambda args: "0\n")

    def test_is_emulator_check_uses_qemu_property_and_refuses_otherwise(self):
        calls = []

        def runner(args):
            calls.append(args)
            return "1\n" if args[-1] == "ro.boot.qemu" else ""

        g.require_emulator("emulator-5554", runner)
        self.assertEqual(calls[0][:2], ["-s", "emulator-5554"])
        with self.assertRaises(g.GuardError):
            g.require_emulator("emulator-5554", lambda a: "")
        with self.assertRaises(g.GuardError):
            g.require_emulator(PHYSICAL, runner)


class SimctlGuard(unittest.TestCase):
    UDID = "449B49D1-F0BB-44E9-BE68-541235E5B675"

    def test_allows_known_subcommands_on_udid_or_booted(self):
        self.assertEqual(g.check_simctl_args(["launch", "--console-pty", "booted", "com.x", "--scenario", "smoke"])[0], "launch")
        g.check_simctl_args(["install", self.UDID, "/a/b.app"])
        g.check_simctl_args(["list", "devices", "available"])
        g.check_simctl_args(["io", "booted", "screenshot", "/tmp/a.png"])
        g.check_simctl_args(["get_app_container", "booted", "com.x", "data"])

    def test_refuses_destructive_subcommands(self):
        for c in ("erase", "delete", "create", "clone", "rename", "upgrade", "shutdown"):
            if c == "shutdown":
                continue  # shutting a simulator down is allowed, see below
            with self.subTest(cmd=c), self.assertRaises(g.GuardError):
                g.check_simctl_args([c, "all"])

    def test_refuses_all_target(self):
        with self.assertRaises(g.GuardError):
            g.check_simctl_args(["shutdown", "all"])
        with self.assertRaises(g.GuardError):
            g.check_simctl_args(["boot", "all"])

    def test_refuses_unspecified_or_odd_device(self):
        with self.assertRaises(g.GuardError):
            g.check_simctl_args(["install"])
        with self.assertRaises(g.GuardError):
            g.check_simctl_args(["install", "iPhone", "/a.app"])
        with self.assertRaises(g.GuardError):
            g.check_simctl_args([])


class Endpoints(unittest.TestCase):
    def test_loopback_endpoint_and_placeholder_token_pass(self):
        g.check_endpoint("http://127.0.0.1:8196")
        g.check_endpoint("http://10.0.2.2:8196")
        g.check_endpoint("http://localhost:8196")
        g.check_token("00000000-0000-0000-0000-000000000000")

    def test_non_loopback_endpoint_refused(self):
        for e in ("https://api.bugsee.com", "http://192.168.1.5:8196", "http://127.0.0.1.evil.com:80", "", "http://example.com"):
            with self.subTest(e=e), self.assertRaises(g.GuardError):
                g.check_endpoint(e)

    def test_real_looking_token_refused(self):
        for t in ("5e0d1a52-1111-4222-8333-444455556666", "", "abc"):
            with self.subTest(t=t), self.assertRaises(g.GuardError):
                g.check_token(t)


class Boot(unittest.TestCase):
    def test_plan_uses_explicit_port_and_known_avd(self):
        plan = g.plan_emulator_boot("Pixel_7_Pro", 5556, ["Pixel_7_Pro", "Pixel_4"])
        self.assertEqual(plan["serial"], "emulator-5556")
        self.assertEqual(plan["args"][:4], ["-avd", "Pixel_7_Pro", "-port", "5556"])
        self.assertIn("-no-snapshot-load", plan["args"])

    def test_unknown_avd_or_bad_port_refused(self):
        with self.assertRaises(g.GuardError):
            g.plan_emulator_boot("Nope", 5556, ["Pixel_7_Pro"])
        for p in (5555, 5553, 5587, 80, 5554 + 1):
            with self.subTest(p=p), self.assertRaises(g.GuardError):
                g.plan_emulator_boot("Pixel_7_Pro", p, ["Pixel_7_Pro"])
        with self.assertRaises(g.GuardError):
            g.plan_emulator_boot("Pixel_7_Pro; rm", 5556, ["Pixel_7_Pro; rm"])


if __name__ == "__main__":
    unittest.main()
