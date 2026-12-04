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


class PhysicalGuard(unittest.TestCase):
    """The two real devices the run may use (one config constant each), only while the shared lock is held by dotnet-sdk."""
    SAM = "synthetic-android-0001._adb-tls-connect._tcp"
    IPH = "SYNTHETIC-IOS-0001"
    OTHER_ANDROID = "OTHERPHONE0000TEST"
    OTHER_UDID = "SYNTHETIC-IOS-0002"

    def setUp(self):
        import tempfile
        from unittest import mock
        env = mock.patch.dict(os.environ, {"BUGSEE_DEVICE_ALLOW_ANDROID": self.SAM, "BUGSEE_DEVICE_ALLOW_IOS": self.IPH})
        env.start()
        self.addCleanup(env.stop)
        cfg = mock.patch.object(g, "CONFIG_FILE", "/nonexistent/devices.local.json")
        cfg.start()
        self.addCleanup(cfg.stop)
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.locks = self.tmp.name
        self.build_root = os.path.join(self.tmp.name, "sample")
        br = mock.patch.object(g, "SAMPLE_BUILD_ROOT", self.build_root)
        br.start()
        self.addCleanup(br.stop)

    def lock(self, device_id, owner="dotnet-sdk"):
        d = os.path.join(self.locks, "".join(c if c.isalnum() or c in "._-" else "_" for c in device_id) + ".lock")
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "info"), "w") as f:
            f.write("owner=%s\npurpose=t\nsince=now\n" % owner)

    def apk(self, name="com.bugsee.sample.maui-Signed.apk", package=None, where=None):
        """A synthetic APK under the (patched) sample build output; its manifest names `package` (UTF-16LE, as in a compiled APK)."""
        import zipfile
        d = where or os.path.join(self.build_root, "bin", "Release", "net8.0-android")
        os.makedirs(d, exist_ok=True)
        path = os.path.join(d, name)
        with zipfile.ZipFile(path, "w") as z:
            z.writestr("AndroidManifest.xml", (package or g.SAMPLE_PACKAGE).encode("utf-16-le"))
        return path

    def app_bundle(self, bundle_id=None, name="Bugsee.Sample.Maui.app"):
        d = os.path.join(self.build_root, "bin", "Release", "net8.0-ios", "ios-arm64", name)
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "Info.plist"), "w") as f:
            f.write("<plist><key>CFBundleIdentifier</key><string>%s</string></plist>" % (bundle_id or g.SAMPLE_BUNDLE_ID))
        return d

    def adb(self, *args):
        return g.check_physical_adb_args(list(args), lock_dir=self.locks)

    def adb_refused(self, *args):
        with self.assertRaises(g.GuardError):
            g.check_physical_adb_args(list(args), lock_dir=self.locks)

    def test_ids_are_the_two_configured_ones(self):
        self.assertEqual(g.allowed_android_id(), self.SAM)
        self.assertEqual(g.allowed_ios_udid(), self.IPH)
        self.assertEqual(g.ALLOWED_ANDROID_MODEL, "SM-T725")
        self.assertEqual(g.LOCK_OWNER, "dotnet-sdk")

    def test_allowed_serial_needs_the_lock(self):
        self.adb_refused("-s", self.SAM, "shell", "getprop", "ro.product.model")
        self.lock(self.SAM)
        self.assertEqual(self.adb("-s", self.SAM, "shell", "getprop", "ro.product.model")[:2], ["-s", self.SAM])

    def test_adb_lists_the_serial_with_a_trailing_dot(self):
        self.lock(self.SAM)
        self.adb("-s", self.SAM + ".", "shell", "pidof", g.SAMPLE_PACKAGE)

    def test_lock_of_another_owner_is_refused(self):
        self.lock(self.SAM, owner="someone-else")
        self.adb_refused("-s", self.SAM, "shell", "getprop", "x")

    def test_other_serials_are_refused_even_with_a_lock(self):
        self.lock(self.OTHER_ANDROID)
        self.lock("emulator-5554")
        self.adb_refused("-s", self.OTHER_ANDROID, "shell", "getprop", "x")
        self.adb_refused("-s", "emulator-5554", "shell", "getprop", "x")
        self.adb_refused("-s", "192.168.1.5:5555", "shell", "getprop", "x")

    def test_unspecified_targets_refused(self):
        self.lock(self.SAM)
        self.adb_refused("shell", "getprop")
        self.adb_refused("-d", "shell", "ls")
        self.adb_refused("-e", "shell", "ls")
        self.adb_refused("-s", self.SAM, "-s", self.OTHER_ANDROID, "shell", "getprop")
        self.adb_refused()

    def test_dangerous_subcommands_refused(self):
        self.lock(self.SAM)
        for c in (["kill-server"], ["root"], ["unroot"], ["reboot"], ["remount"], ["disconnect"], ["connect", "x"], ["tcpip", "5555"], ["usb"],
                  ["sideload", "a.zip"], ["emu", "kill"], ["reverse", "--remove-all"], ["forward", "--remove-all"], ["shell", "reboot"], ["shell", "su", "-c", "id"],
                  ["shell", "rm", "-rf", "/sdcard"], ["shell", "pm", "clear", "com.other.app"], ["shell", "pm", "uninstall", "com.other.app"],
                  ["uninstall", "com.other.app"], ["shell", "am", "force-stop", "com.other.app"], ["shell", "settings", "put", "global", "x", "1"],
                  ["shell", "svc", "wifi", "disable"], ["shell", "setprop", "a", "b"], ["logcat", "-c"], ["shell", "logcat", "-c"], ["shell", "pm", "clear"]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_the_sample_workflow_is_allowed(self):
        self.lock(self.SAM)
        for c in (["shell", "getprop", "ro.product.model"], ["install", "-r", "-t", self.apk()], ["uninstall", g.SAMPLE_PACKAGE],
                  ["shell", "pm", "clear", g.SAMPLE_PACKAGE], ["shell", "pm", "grant", g.SAMPLE_PACKAGE, "android.permission.POST_NOTIFICATIONS"],
                  ["shell", "am", "force-stop", g.SAMPLE_PACKAGE], ["shell", "am", "start", "-W", "-n", g.SAMPLE_PACKAGE + "/.MainActivity", "--es", "scenario", "smoke"],
                  ["shell", "pidof", g.SAMPLE_PACKAGE], ["shell", "cmd", "package", "resolve-activity", "--brief", g.SAMPLE_PACKAGE],
                  ["logcat", "-d", "-v", "threadtime"], ["exec-out", "screencap", "-p"], ["reverse", "tcp:8231", "tcp:8231"], ["reverse", "--remove", "tcp:8231"],
                  ["shell", "input", "keyevent", "KEYCODE_WAKEUP"], ["shell", "dumpsys", "window"]):
            with self.subTest(cmd=c):
                self.adb("-s", self.SAM, *c)

    # ---- review round 3: the device shell parses what adb joins, so every token must be inert and the values pinned ----
    META = list(";&|`$()<>\n\r\t \"'\\*?~#{}[]!") + ["a;b", "a&&b", "a|b", "a`b`", "$(b)", "a\nb", "a b", ">x", "<x", "", "a\"b", "a'b"]

    def test_shell_metacharacters_in_any_token_are_refused(self):
        P = g.SAMPLE_PACKAGE
        for bad in ("ro.x; pm uninstall com.other", "ro.product.model;reboot", "x&&reboot", "x|cat", "x`id`", "$(id)", "x\nreboot", "x>y", "x<y", "x y"):
            for c in (["shell", "getprop", bad], ["shell", "pidof", bad], ["shell", "am", "force-stop", bad], ["shell", "pm", "clear", bad],
                      ["shell", "am", "start", "-n", P + "/.A" + bad], ["shell", "cmd", "package", "resolve-activity", bad, P],
                      ["shell", "pm", "grant", P, "android.permission." + bad], ["logcat", "-d", "-b", bad], ["logcat", "-d", "-v", bad],
                      ["logcat", "-d", "-t", bad], ["logcat", "-d", "-T", bad], ["shell", "dumpsys", bad], ["exec-out", bad, "-p"], ["reverse", "tcp:1" + bad, "tcp:2"]):
                with self.subTest(bad=bad, cmd=c):
                    self.lock(self.SAM)
                    self.adb_refused("-s", self.SAM, *c)

    def test_the_reviewed_bypasses_are_refused(self):
        self.lock(self.SAM)
        P = g.SAMPLE_PACKAGE
        for c in (["shell", "getprop", "ro.x; pm uninstall com.other"], ["shell", "am", "start", "-n", P + "/.A", ";", "reboot"],
                  ["shell", "am", "start", "-n", P + "/.A ; reboot"], ["shell", "cmd", "package", "resolve-activity", "x;reboot;", P],
                  ["logcat", "-d", "-b", "main;reboot"], ["install", "-r", "/tmp/other.apk"]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_no_shell_wrappers_or_chaining(self):
        self.lock(self.SAM)
        P = g.SAMPLE_PACKAGE
        for c in (["shell", "sh", "-c", "reboot"], ["shell", "sh", "-c", "pidof " + P], ["shell", "su", "0", "id"], ["shell", "run-as", P, "id"],
                  ["shell", "pidof", P, "&&", "reboot"], ["shell", "pidof", P, ";", "reboot"], ["shell", "pidof", P, "|", "cat"],
                  ["shell", "getprop", "ro.product.model", ">", "/sdcard/x"], ["shell", "pm", "clear", P, "com.other"], ["shell", "am", "force-stop", P, "com.other"],
                  ["shell", "pm", "uninstall", P], ["shell", "pm", "grant", P, "android.permission.CAMERA", "x"], ["shell", "settings", "put", "global", "a", "b"],
                  ["shell", "reboot"], ["shell"], ["shell", "ps"], ["shell", "dumpsys", "package", "com.other"], ["shell", "dumpsys", "package"],
                  ["shell", "dumpsys", "activity"], ["shell", "input", "text", "x"], ["shell", "input", "keyevent", "KEYCODE_POWER"]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_getprop_is_pinned_to_a_fixed_set_of_keys(self):
        self.lock(self.SAM)
        for k in ("ro.product.model", "ro.build.version.release", "ro.build.version.sdk"):
            self.adb("-s", self.SAM, "shell", "getprop", k)
        for k in ("persist.sys.x", "ro.serialno", "ro.boot.serialno", "ril.imei", "ro.product.model.x", "", "-h"):
            with self.subTest(k=k):
                self.adb_refused("-s", self.SAM, "shell", "getprop", k)

    def test_am_start_is_the_sample_launcher_with_only_known_extras(self):
        self.lock(self.SAM)
        P = g.SAMPLE_PACKAGE
        good = ["shell", "am", "start", "-W", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", "-n", P + "/crc64abc.MainActivity",
                "--es", "scenario", "smoke", "--es", "endpoint", "http://192.168.1.20:8231"]
        self.adb("-s", self.SAM, *good)
        for c in (good + ["--user", "0"], good + ["-d", "http://x"], good + ["--es", "token", "x"], good + ["--ez", "a", "true"], good + ["-S"],
                  ["shell", "am", "start", "-n", "com.other/.A"], ["shell", "am", "start", "-n", P + "x/.A"], ["shell", "am", "start", "-n", P + "/.A", "-n", "com.other/.B"],
                  ["shell", "am", "start", "-W"], ["shell", "am", "start", "com.other"], ["shell", "am", "start", "-a", "android.intent.action.VIEW", "-n", P + "/.A"],
                  ["shell", "am", "start", "-n", P + "/.A", "--es", "scenario"], ["shell", "am", "broadcast", "-n", P + "/.A"], ["shell", "am", "instrument", P]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_pm_grant_takes_only_a_permission_name(self):
        self.lock(self.SAM)
        for perm in ("android.permission.POST_NOTIFICATIONS",):
            self.adb("-s", self.SAM, "shell", "pm", "grant", g.SAMPLE_PACKAGE, perm)
        for perm in ("--user", "com.other.perm", "android.permission", "x"):
            with self.subTest(perm=perm):
                self.adb_refused("-s", self.SAM, "shell", "pm", "grant", g.SAMPLE_PACKAGE, perm)
        self.adb_refused("-s", self.SAM, "shell", "pm", "grant", "com.other", "android.permission.CAMERA")

    def test_resolve_activity_and_dumpsys_package_are_sample_only(self):
        self.lock(self.SAM)
        P = g.SAMPLE_PACKAGE
        self.adb("-s", self.SAM, "shell", "cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", P)
        self.adb("-s", self.SAM, "shell", "dumpsys", "package", P)
        for c in (["resolve-activity", "--user", "0", P], ["resolve-activity", "--brief", "com.other"], ["resolve-activity"], ["query-activities", P],
                  ["resolve-activity", "-a", "android.intent.action.VIEW", P], ["resolve-activity", "--brief", "--brief", "--brief", P]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, "shell", "cmd", "package", *c)

    def test_logcat_values_are_pinned_and_it_stays_a_plain_dump(self):
        self.lock(self.SAM)
        for c in (["-d"], ["-d", "-v", "threadtime"], ["-d", "-v", "threadtime", "-t", "8000"], ["-d", "-b", "main"], ["-d", "-b", "crash", "-T", "100"]):
            with self.subTest(cmd=c):
                self.adb("-s", self.SAM, "logcat", *c)
        for c in (["-d", "-b", "radio"], ["-d", "-b", "all"], ["-d", "-v", "x"], ["-d", "-t", "x"], ["-d", "-t", "-1"], ["-d", "-T", "1.5"], ["-d", "-t"], ["-d", "-v"],
                  ["-d", "-f", "/sdcard/x"], ["-d", "-c"], ["-d", "-G", "1m"], ["-d", "*:S"], ["-d", "--", "x"], ["-d", "-s"], ["-d", "-b", "main,radio"], ["-v", "threadtime"], []):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, "logcat", *c)

    def test_install_takes_only_the_sample_apk_under_the_build_output(self):
        self.lock(self.SAM)
        good = self.apk()
        self.adb("-s", self.SAM, "install", "-r", "-t", good)
        self.adb("-s", self.SAM, "install", good)
        self.adb("-s", self.SAM, "install", "-r", "-t", "-g", self.apk(name="com.bugsee.sample.maui.apk"))
        outside = self.apk(where=self.tmp.name)  # right name, wrong place
        other_pkg = self.apk(name="com.other-Signed.apk")  # wrong name
        wrong_manifest = self.apk(name="com.bugsee.sample.maui-Signed.apk", package="com.other.app", where=os.path.join(self.build_root, "bin", "x"))
        link_dir = os.path.join(self.tmp.name, "elsewhere")
        os.makedirs(link_dir)
        real_other = self.apk(where=link_dir)
        link = os.path.join(self.build_root, "bin", "link.apk")
        os.symlink(real_other, link)
        link_named = os.path.join(self.build_root, "bin", "Release", "net8.0-android", "com.bugsee.sample.maui-Link.apk")
        os.symlink(real_other, link_named)
        traversal = os.path.join(self.build_root, "bin", "..", "..", os.path.basename(self.tmp.name), "elsewhere", "com.bugsee.sample.maui-Signed.apk")
        for c in (["install", "-r", "/tmp/other.apk"], ["install", "-r", outside], ["install", "-r", other_pkg], ["install", "-r", wrong_manifest], ["install", "-r", link],
                  ["install", "-r", link_named], ["install", "-r", traversal], ["install"], ["install", "-r"], ["install", "-r", "-d", good], ["install", "-r", good, good],
                  ["install", "-r", good + ";reboot"], ["install", "-r", os.path.join(self.build_root, "bin", "missing", "com.bugsee.sample.maui-Signed.apk")],
                  ["install", "-r", "-t", "--user", "0", good], ["install-multiple", "-r", good], ["install", "--abi", "x", good], ["install", "-r", self.build_root]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_exec_out_and_reverse_stay_pinned(self):
        self.lock(self.SAM)
        for c in (["exec-out", "screencap", "-p", "x"], ["exec-out", "cat", "/sdcard/x"], ["exec-out", "sh", "-c", "reboot"], ["reverse", "tcp:8231", "tcp:8231;x"],
                  ["reverse", "--remove-all"], ["reverse", "--remove", "tcp:8231", "tcp:1"], ["reverse", "tcp:8231", "localabstract:x"], ["reverse", "tcp:1", "tcp:2", "tcp:3"]):
            with self.subTest(cmd=c):
                self.adb_refused("-s", self.SAM, *c)

    def test_devicectl_install_takes_only_the_sample_app_under_the_build_output(self):
        self.lock(self.IPH)
        good = self.app_bundle()
        self.dc("device", "install", "app", "--device", self.IPH, good)
        outside = os.path.join(self.tmp.name, "Bugsee.Sample.Maui.app")
        os.makedirs(outside)
        for c in (["device", "install", "app", "--device", self.IPH, "/a/Other.app"], ["device", "install", "app", "--device", self.IPH, outside],
                  ["device", "install", "app", "--device", self.IPH, self.app_bundle(name="Other.app")],
                  ["device", "install", "app", "--device", self.IPH, self.app_bundle(bundle_id="com.other.app", name="Bugsee.Sample.Maui.app").replace("net8.0-ios", "net8.0-ios") + "/../Other.app"],
                  ["device", "install", "app", "--device", self.IPH, good, good], ["device", "install", "app", "--device", self.IPH, good + ";reboot"],
                  ["device", "install", "app", "--device", self.IPH]):
            with self.subTest(cmd=c):
                self.dc_refused(*c)
        wrong = os.path.join(self.build_root, "bin", "Release", "net8.0-ios", "other", "Bugsee.Sample.Maui.app")
        os.makedirs(wrong)
        with open(os.path.join(wrong, "Info.plist"), "w") as f:
            f.write("<string>com.other.app</string>")
        self.dc_refused("device", "install", "app", "--device", self.IPH, wrong)

    def test_devicectl_values_are_inert_and_the_environment_json_is_pinned(self):
        self.lock(self.IPH)
        bid = g.SAMPLE_BUNDLE_ID
        env = '{"BUGSEE_SCENARIO": "smoke", "BUGSEE_ENDPOINT": "http://192.168.1.20:8231", "BUGSEE_NONCE": "n-1"}'
        self.dc("device", "process", "launch", "--device", self.IPH, "--terminate-existing", "--console", "--environment-variables", env, bid)
        for bad_env in ('{"BUGSEE_SCENARIO": "smoke; reboot"}', '{"PATH": "x"}', '{"DYLD_INSERT_LIBRARIES": "/x"}', '{"BUGSEE_TOKEN": "x"}', "not json", "[]", '{"BUGSEE_SCENARIO": 1}',
                        '{"BUGSEE_SCENARIO": "smoke"} ; reboot'):
            with self.subTest(env=bad_env):
                self.dc_refused("device", "process", "launch", "--device", self.IPH, "--terminate-existing", "--console", "--environment-variables", bad_env, bid)
        for c in (["device", "info", "processes", "--device", self.IPH, "--json-output", "/tmp/x;reboot"], ["device", "info", "processes", "--device", self.IPH, "--timeout", "5;x"],
                  ["device", "copy", "from", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", bid, "--source", "Library;x", "--destination", "/tmp/x"],
                  ["device", "copy", "from", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", bid, "--source", "Library", "--destination", "/tmp/$(id)"],
                  ["device", "copy", "from", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", bid, "--source", "Library", "--destination", "/tmp/x\nreboot"]):
            with self.subTest(cmd=c):
                self.dc_refused(*c)

    def test_run_android_does_not_reach_outside_the_physical_allowlist(self):
        """The runner must not issue 'adb shell ps' on the real device (it is not allowlisted and would abort the run mid-way)."""
        src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "run_android.py")).read()
        lines = [l for l in src.splitlines() if '"shell", "ps"' in l]
        self.assertTrue(lines)
        for l in lines:
            self.assertIn("not PHYSICAL", l, "ps must be skipped on a physical device")

    def test_every_physical_token_goes_through_one_strict_pattern(self):
        self.assertTrue(g.SAFE_TOKEN.fullmatch("com.bugsee.sample.maui/.MainActivity"))
        for t in self.META:
            with self.subTest(t=t):
                self.assertIsNone(g.SAFE_TOKEN.fullmatch(t))
        self.assertIsNone(g.SAFE_TOKEN.fullmatch("abc\n"))  # '$' would let a trailing newline through; fullmatch must not

    def test_model_must_be_the_verified_one(self):
        g.require_allowed_android(self.SAM, lambda args: "SM-T725\n")
        with self.assertRaises(g.GuardError):
            g.require_allowed_android(self.SAM, lambda args: "WOD-LX1\n")
        with self.assertRaises(g.GuardError):
            g.require_allowed_android(self.SAM, lambda args: "")
        with self.assertRaises(g.GuardError):
            g.require_allowed_android(self.OTHER_ANDROID, lambda args: "SM-T725\n")

    def test_the_model_check_itself_needs_no_lock_but_asks_the_right_device(self):
        calls = []
        g.require_allowed_android(self.SAM, lambda args: calls.append(args) or "SM-T725")
        self.assertEqual(calls[0], ["-s", self.SAM, "shell", "getprop", "ro.product.model"])

    def dc(self, *args):
        return g.check_devicectl_args(list(args), lock_dir=self.locks)

    def dc_refused(self, *args):
        with self.assertRaises(g.GuardError):
            g.check_devicectl_args(list(args), lock_dir=self.locks)

    def test_devicectl_needs_the_exact_udid_and_the_lock(self):
        self.dc_refused("device", "info", "details", "--device", self.IPH)
        self.lock(self.IPH)
        self.dc("device", "info", "details", "--device", self.IPH)
        self.dc_refused("device", "info", "details", "--device", self.OTHER_UDID)
        self.dc_refused("device", "info", "details")
        self.dc_refused("device", "info", "details", "--device", "iPhone")
        self.dc_refused("device", "info", "details", "--device", self.IPH, "--device", self.OTHER_UDID)
        self.dc_refused("list", "devices")

    def test_devicectl_other_owner_refused(self):
        self.lock(self.IPH, owner="vh-fair-walk")
        self.dc_refused("device", "info", "details", "--device", self.IPH)

    def test_devicectl_workflow_and_limits(self):
        self.lock(self.IPH)
        bid = g.SAMPLE_BUNDLE_ID
        self.dc("device", "install", "app", "--device", self.IPH, self.app_bundle())
        self.dc("device", "uninstall", "app", "--device", self.IPH, bid)
        self.dc("device", "process", "launch", "--device", self.IPH, "--terminate-existing", "--console", "--environment-variables", "{}", bid)
        self.dc("device", "info", "processes", "--device", self.IPH)
        self.dc("device", "copy", "from", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", bid, "--source", "Library", "--destination", "/tmp/x")
        for c in (["device", "uninstall", "app", "--device", self.IPH, "com.other.app"], ["device", "reboot", "--device", self.IPH],
                  ["device", "process", "launch", "--device", self.IPH, "com.other.app"], ["device", "process", "terminate", "--device", self.IPH, "--pid", "1"],
                  ["device", "erase", "--device", self.IPH], ["manage", "pair", "--device", self.IPH], ["device", "uninstall", "app", "--device", self.IPH],
                  ["device", "copy", "to", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", "com.other.app", "--source", "a", "--destination", "b"],
                  ["device", "copy", "from", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", "com.other.app", "--source", "Library", "--destination", "/tmp/x"]):
            with self.subTest(cmd=c):
                self.dc_refused(*c)

    def test_crash_logs_of_the_sample_may_be_listed_and_read(self):
        self.lock(self.IPH)
        self.dc("device", "info", "files", "--device", self.IPH, "--domain-type", "systemCrashLogs")
        self.dc("device", "info", "files", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", g.SAMPLE_BUNDLE_ID, "--subdirectory", "Library")
        self.dc("device", "copy", "from", "--device", self.IPH, "--domain-type", "systemCrashLogs", "--source", "Bugsee.Sample.Maui-2026-12-03-173842.ips", "--destination", "/tmp/x")
        for c in (["device", "copy", "from", "--device", self.IPH, "--domain-type", "systemCrashLogs", "--source", "Other.app-2026.ips", "--destination", "/tmp/x"],
                  ["device", "copy", "from", "--device", self.IPH, "--domain-type", "systemCrashLogs", "--source", "../x", "--destination", "/tmp/x"],
                  ["device", "info", "files", "--device", self.IPH, "--domain-type", "appDataContainer"],
                  ["device", "info", "files", "--device", self.IPH, "--domain-type", "appDataContainer", "--domain-identifier", "com.other.app"],
                  ["device", "copy", "to", "--device", self.IPH, "--domain-type", "systemCrashLogs", "--source", "Bugsee.Sample.Maui-x.ips", "--destination", "x"]):
            with self.subTest(cmd=c):
                self.dc_refused(*c)

    def test_lan_endpoint_only_for_the_one_given_private_host(self):
        g.check_lan_endpoint("http://192.168.1.20:8231", "192.168.1.20")
        for e, host in (("http://192.168.1.21:8231", "192.168.1.20"), ("https://192.168.1.20:8231", "192.168.1.20"), ("http://8.8.8.8:80", "8.8.8.8"),
                        ("http://example.com", "192.168.1.20"), ("http://192.168.1.20.evil.com", "192.168.1.20"), ("http://0.0.0.0:80", "0.0.0.0")):
            with self.subTest(e=e), self.assertRaises(g.GuardError):
                g.check_lan_endpoint(e, host)

    def test_guard_stores_only_the_allowed_ids(self):
        with open(g.__file__) as f:
            src = f.read()
        self.assertNotIn("WOD-LX1", src)
        self.assertNotIn("AMRJ", src)
        self.assertNotIn("000554DC", src)


class AllowedConfig(unittest.TestCase):
    """The allowed ids come from the environment or the untracked devices.local.json; nothing configured means everything is refused."""

    def setUp(self):
        import tempfile
        from unittest import mock
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.cfg = os.path.join(self.tmp.name, "devices.local.json")
        env = {k: v for k, v in os.environ.items() if not k.startswith("BUGSEE_DEVICE_ALLOW_")}
        p = mock.patch.dict(os.environ, env, clear=True)
        p.start()
        self.addCleanup(p.stop)
        c = mock.patch.object(g, "CONFIG_FILE", self.cfg)
        c.start()
        self.addCleanup(c.stop)

    def write(self, text):
        with open(self.cfg, "w") as f:
            f.write(text)

    def test_nothing_configured_refuses_everything(self):
        for fn in (g.allowed_android_id, g.allowed_ios_udid):
            with self.assertRaises(g.GuardError):
                fn()
        with self.assertRaises(g.GuardError):
            g.check_physical_adb_args(["-s", "anything", "shell", "getprop", "x"], lock_dir=self.tmp.name)
        with self.assertRaises(g.GuardError):
            g.check_devicectl_args(["device", "info", "details", "--device", "anything"], lock_dir=self.tmp.name)
        with self.assertRaises(g.GuardError):
            g.require_allowed_android("anything", lambda a: "SM-T725")

    def test_empty_values_count_as_unconfigured(self):
        os.environ["BUGSEE_DEVICE_ALLOW_ANDROID"] = "  "
        self.write('{"android": "", "ios": null}')
        for fn in (g.allowed_android_id, g.allowed_ios_udid):
            with self.assertRaises(g.GuardError):
                fn()

    def test_environment_variables(self):
        os.environ["BUGSEE_DEVICE_ALLOW_ANDROID"] = "env-android"
        os.environ["BUGSEE_DEVICE_ALLOW_IOS"] = "ENV-IOS"
        self.assertEqual(g.allowed_android_id(), "env-android")
        self.assertEqual(g.allowed_ios_udid(), "ENV-IOS")

    def test_local_file(self):
        self.write('{"android": "file-android", "ios": "FILE-IOS"}')
        self.assertEqual(g.allowed_android_id(), "file-android")
        self.assertEqual(g.allowed_ios_udid(), "FILE-IOS")

    def test_environment_wins_over_file(self):
        self.write('{"android": "file-android", "ios": "FILE-IOS"}')
        os.environ["BUGSEE_DEVICE_ALLOW_IOS"] = "ENV-IOS"
        self.assertEqual(g.allowed_ios_udid(), "ENV-IOS")
        self.assertEqual(g.allowed_android_id(), "file-android")

    def test_one_platform_configured_leaves_the_other_closed(self):
        os.environ["BUGSEE_DEVICE_ALLOW_IOS"] = "ENV-IOS"
        self.assertEqual(g.allowed_ios_udid(), "ENV-IOS")
        with self.assertRaises(g.GuardError):
            g.allowed_android_id()

    def test_broken_file_fails_closed(self):
        for text in ("not json", "[1]", '{"android": 5}'):
            self.write(text)
            with self.subTest(text=text), self.assertRaises(g.GuardError):
                g.allowed_android_id()

    def test_the_example_file_has_placeholders_only(self):
        import json
        ex = os.path.join(os.path.dirname(os.path.abspath(__file__)), "devices.local.example.json")
        with open(ex) as f:
            d = json.load(f)
        self.assertEqual(d, {"android": "<allowed-android-device>", "ios": "<allowed-ios-device>"})


if __name__ == "__main__":
    unittest.main()
