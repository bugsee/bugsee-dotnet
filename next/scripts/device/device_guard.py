"""Allowlist guard for the device verification harness.

A PHYSICAL phone may be attached to the machine that runs the harness. It is never a target. Every helper in this directory
goes through this module: adb only with an explicit emulator serial (-s emulator-NNNN, an even console port 5554..5584),
never an implicit selector (-d, -e, no -s, ANDROID_SERIAL), simctl only for simulator UDIDs or 'booted', and the app only with a loopback endpoint and the
all-zero placeholder token. Anything else raises GuardError.
"""
import ipaddress
import json
import os
import re
from urllib.parse import urlsplit

ADB_FORBIDDEN_SUBCOMMANDS = {
    "kill-server", "start-server", "connect", "disconnect", "pair", "tcpip", "usb", "reconnect", "mdns", "devices",
    "wait-for-any-device", "wait-for-usb-device", "wait-for-local-device", "wait-for-usb-recovery", "attach", "detach", "host-features",
}
SIMCTL_ALLOWED = {
    "list", "boot", "shutdown", "bootstatus", "install", "uninstall", "launch", "terminate", "io", "get_app_container", "openurl",
    "status_bar", "privacy", "spawn", "keychain", "ui",
}
SIMCTL_NO_DEVICE = {"list"}
PLACEHOLDER_TOKEN = "00000000-0000-0000-0000-000000000000"
LOOPBACK_HOSTS = {"127.0.0.1", "localhost", "::1", "10.0.2.2"}  # 10.0.2.2: the Android emulator's alias of the host loopback
UDID_RE = re.compile(r"^[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}$")
SERIAL_RE = re.compile(r"^emulator-(\d{4})\Z")
ENV_DROP = ("ANDROID_SERIAL", "ADB_SERVER_SOCKET", "ANDROID_ADB_SERVER_ADDRESS", "ANDROID_ADB_SERVER_PORT", "ADB_VENDOR_KEYS")


class GuardError(Exception):
    pass


def is_emulator_serial(serial):
    m = SERIAL_RE.match(serial or "")
    if not m:
        return False
    port = int(m.group(1))
    return 5554 <= port <= 5584 and port % 2 == 0


def check_adb_args(args):
    """Return args unchanged if they target one emulator explicitly, else raise GuardError."""
    args = list(args)
    if len(args) < 2 or args[0] != "-s":
        raise GuardError("refused: adb needs '-s emulator-NNNN' as its first option (no implicit target)")
    if not is_emulator_serial(args[1]):
        raise GuardError("refused: %r is not an allowlisted emulator serial" % (args[1],))
    if len(args) < 3 or args[2].startswith("-"):
        raise GuardError("refused: adb needs a subcommand right after the serial")
    if args[2] in ADB_FORBIDDEN_SUBCOMMANDS:
        raise GuardError("refused: adb %s is not allowed" % args[2])
    return args


def sanitized_env(env):
    return {k: v for k, v in env.items() if k not in ENV_DROP}


def emulators_in_device_list(output):
    out = []
    for line in output.splitlines():
        parts = line.split()
        if len(parts) >= 2 and is_emulator_serial(parts[0]):
            out.append((parts[0], parts[1]))
    return out


def require_emulator(serial, runner):
    """runner(adb_args) -> stdout. Confirms the allowlisted serial really is an emulator (ro.boot.qemu == 1)."""
    for prop in ("ro.boot.qemu", "ro.kernel.qemu"):  # older system images (API 29) only set the second
        args = check_adb_args(["-s", serial, "shell", "getprop", prop])
        if (runner(args) or "").strip() == "1":
            return
    raise GuardError("refused: %s does not report ro.boot.qemu=1 or ro.kernel.qemu=1, not an emulator" % serial)


def check_simctl_args(args):
    args = list(args)
    if not args:
        raise GuardError("refused: simctl needs a subcommand")
    sub = args[0]
    if sub not in SIMCTL_ALLOWED:
        raise GuardError("refused: simctl %s is not allowed" % sub)
    if sub in SIMCTL_NO_DEVICE:
        return args
    positional = [a for a in args[1:] if not a.startswith("-")]
    if not positional:
        raise GuardError("refused: simctl %s needs an explicit simulator (UDID or 'booted')" % sub)
    dev = positional[0]
    if dev != "booted" and not UDID_RE.match(dev):
        raise GuardError("refused: %r is not a simulator UDID or 'booted'" % dev)
    return args


def check_endpoint(url):
    try:
        p = urlsplit(url or "")
        host = p.hostname
    except ValueError:
        raise GuardError("refused: bad endpoint")
    if p.scheme != "http" or host not in LOOPBACK_HOSTS:
        raise GuardError("refused: endpoint must be http on loopback (127.0.0.1, localhost, 10.0.2.2), got %r" % (url,))


def check_token(token):
    if token != PLACEHOLDER_TOKEN:
        raise GuardError("refused: only the all-zero placeholder app token may be used")


def plan_emulator_boot(avd, port, available_avds):
    if avd not in available_avds or not re.fullmatch(r"[A-Za-z0-9._-]+", avd or ""):
        raise GuardError("refused: unknown or odd AVD name %r" % (avd,))
    serial = "emulator-%d" % port
    if not is_emulator_serial(serial):
        raise GuardError("refused: console port %r is not an even port in 5554..5584" % (port,))
    return {"serial": serial, "args": ["-avd", avd, "-port", str(port), "-no-snapshot-load", "-no-boot-anim", "-netdelay", "none", "-netspeed", "full", "-no-audio"]}


# ---------------------------------------------------------------------------------------------------------------------------------------------
# The two real devices a run may use. ONLY these two ids are allowed; everything else (any other serial or UDID, an unspecified target) is refused.
# The ids are NOT in the repo: they come from the environment (BUGSEE_DEVICE_ALLOW_ANDROID, BUGSEE_DEVICE_ALLOW_IOS) or from the gitignored
# devices.local.json next to this file ({"android": "<adb serial>", "ios": "<udid>"}, see devices.local.example.json). The environment wins.
# Nothing configured means every real-device call is refused (fail closed). Each use also needs the shared device lock (devlock.sh) held by LOCK_OWNER.
CONFIG_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "devices.local.json")
ENV_ALLOW = {"android": "BUGSEE_DEVICE_ALLOW_ANDROID", "ios": "BUGSEE_DEVICE_ALLOW_IOS"}


def _configured(platform):
    v = (os.environ.get(ENV_ALLOW[platform]) or "").strip()
    if v:
        return v
    try:
        with open(CONFIG_FILE, encoding="utf-8") as f:
            data = json.load(f)
    except FileNotFoundError:
        data = {}
    except (OSError, ValueError):
        raise GuardError("refused: %s is unreadable or not JSON" % CONFIG_FILE)
    if not isinstance(data, dict):
        raise GuardError("refused: %s must be a JSON object" % CONFIG_FILE)
    v = data.get(platform)
    if v is not None and not isinstance(v, str):
        raise GuardError("refused: %s: %r must be a string" % (CONFIG_FILE, platform))
    v = (v or "").strip()
    if not v:
        raise GuardError("refused: no allowed %s device configured (set %s or create %s)" % (platform, ENV_ALLOW[platform], CONFIG_FILE))
    return v


def allowed_android_id():
    return _configured("android")


def allowed_ios_udid():
    return _configured("ios")


def _android_ids():
    a = allowed_android_id()  # adb lists a wireless serial with a trailing dot
    return (a, a + ".")


ALLOWED_ANDROID_MODEL = "SM-T725"  # ro.product.model, verified before anything else
LOCK_OWNER = "dotnet-sdk"
LOCK_DIR = "/Volumes/External2TB/tmp-claude/device-locks"
SAMPLE_PACKAGE = "com.bugsee.sample.maui"  # the only package a run may install, clear, stop or remove
SAMPLE_BUNDLE_ID = "com.bugsee.sample.maui"


def lock_info_path(device_id, lock_dir=None):
    safe = re.sub(r"[^A-Za-z0-9._-]", "_", device_id)
    return os.path.join(lock_dir or LOCK_DIR, safe + ".lock", "info")


def check_lock(device_id, lock_dir=None):
    """The devlock for device_id must exist and name LOCK_OWNER."""
    try:
        with open(lock_info_path(device_id, lock_dir)) as f:
            lines = f.read().splitlines()
    except OSError:
        raise GuardError("refused: no devlock held for %s (acquire it as %s first)" % (device_id, LOCK_OWNER))
    if ("owner=" + LOCK_OWNER) not in lines:
        raise GuardError("refused: the devlock for %s is not held by %s" % (device_id, LOCK_OWNER))


# `adb shell` joins its arguments into ONE string that the device shell parses, so a token with ; & | ` $ ( ) < > a newline, a quote, a space,
# a glob or an escape would start or alter a second command that this guard never sees. On a real device EVERY token (shell or not) must therefore
# match this one inert pattern; fullmatch, so a trailing newline cannot slip past a '$' anchor. Values are then pinned below.
SAFE_TOKEN = re.compile(r"[A-Za-z0-9._:/=-]+")
SAMPLE_BUILD_ROOT = os.path.realpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "samples", "Bugsee.Sample.Maui"))
APK_NAME = re.compile(r"com\.bugsee\.sample\.maui(-Signed)?\.apk")
GETPROP_KEYS = ("ro.product.model", "ro.build.version.release", "ro.build.version.sdk")
LOGCAT_BUFFERS = ("main", "system", "crash", "events", "default")
LOGCAT_FORMATS = ("threadtime", "brief", "time", "long", "process", "tag", "thread", "raw")
LAUNCH_EXTRA_KEYS = ("scenario", "endpoint", "nonce", "signal", "crash-signals")
MAIN_ACTION, LAUNCHER_CATEGORY = "android.intent.action.MAIN", "android.intent.category.LAUNCHER"
COMPONENT_RE = re.compile(re.escape(SAMPLE_PACKAGE) + r"/[A-Za-z0-9_.]+")
PERMISSION_RE = re.compile(r"android\.permission\.[A-Z_]+")
DIGITS = re.compile(r"[0-9]{1,6}")


def _require_inert(tokens):
    for t in tokens:
        if not isinstance(t, str) or SAFE_TOKEN.fullmatch(t) is None:
            raise GuardError("refused: argument %r has characters a device shell could interpret" % (t,))


def _am_start_ok(a):
    """Exactly: start -W -a MAIN -c LAUNCHER -n <sample>/<activity> [--es <known key> <value>]*  (the order scenario_cmd.am_start_args builds); -W/-a/-c optional."""
    i = 1
    if a[i:i + 1] == ["-W"]:
        i += 1
    if a[i:i + 2] == ["-a", MAIN_ACTION]:
        i += 2
    if a[i:i + 2] == ["-c", LAUNCHER_CATEGORY]:
        i += 2
    if a[i:i + 1] != ["-n"] or len(a) < i + 2 or COMPONENT_RE.fullmatch(a[i + 1]) is None:
        return False
    i += 2
    rest = a[i:]
    return len(rest) % 3 == 0 and all(rest[j] == "--es" and rest[j + 1] in LAUNCH_EXTRA_KEYS for j in range(0, len(rest), 3))


def _resolve_activity_ok(a):
    if not a or a[-1] != SAMPLE_PACKAGE:
        return False
    rest, seen = a[:-1], set()
    while rest:
        if rest[0] == "--brief" and "b" not in seen:
            seen.add("b")
            rest = rest[1:]
        elif rest[:2] == ["-a", MAIN_ACTION] and "a" not in seen:
            seen.add("a")
            rest = rest[2:]
        elif rest[:2] == ["-c", LAUNCHER_CATEGORY] and "c" not in seen:
            seen.add("c")
            rest = rest[2:]
        else:
            return False
    return True


def _shell_allowed(rest):
    if not rest:
        raise GuardError("refused: adb shell needs an allowlisted command")
    cmd, a = rest[0], rest[1:]
    ok = False
    if cmd == "getprop":
        ok = len(a) == 1 and a[0] in GETPROP_KEYS
    elif cmd == "pidof":
        ok = a == [SAMPLE_PACKAGE]
    elif cmd == "am" and a[:1] == ["force-stop"]:
        ok = a[1:] == [SAMPLE_PACKAGE]
    elif cmd == "am" and a[:1] == ["start"]:
        ok = _am_start_ok(a)
    elif cmd == "pm" and a[:1] == ["clear"]:
        ok = a[1:] == [SAMPLE_PACKAGE]
    elif cmd == "pm" and a[:1] == ["grant"]:
        ok = len(a) == 3 and a[1] == SAMPLE_PACKAGE and PERMISSION_RE.fullmatch(a[2]) is not None
    elif cmd == "cmd" and a[:2] == ["package", "resolve-activity"]:
        ok = _resolve_activity_ok(a[2:])
    elif cmd == "input":
        ok = a == ["keyevent", "KEYCODE_WAKEUP"]
    elif cmd == "dumpsys":
        ok = a in (["window"], ["power"], ["package", SAMPLE_PACKAGE])
    if not ok:
        raise GuardError("refused: adb shell %s is not in the allowlist (sample package only)" % " ".join(rest))


def _check_sample_apk(path):
    """Only the sample's own APK, built under the repo's sample build output (symlinks and '..' resolved first), whose manifest names the sample package."""
    import zipfile
    real = os.path.realpath(path)
    root = os.path.join(os.path.realpath(SAMPLE_BUILD_ROOT), "bin") + os.sep
    if path != real and os.path.islink(path):
        raise GuardError("refused: adb install does not follow symlinks")
    if not real.startswith(root) or APK_NAME.fullmatch(os.path.basename(real)) is None or not os.path.isfile(real):
        raise GuardError("refused: adb install takes only the sample's own APK (%s) under its build output" % APK_NAME.pattern)
    if os.path.realpath(os.path.abspath(path)) != real or os.path.normpath(path) != path:
        raise GuardError("refused: adb install needs a normalised, symlink-free path")
    try:
        with zipfile.ZipFile(real) as z:
            manifest = z.read("AndroidManifest.xml")
    except (OSError, KeyError, zipfile.BadZipFile):
        raise GuardError("refused: the APK has no readable AndroidManifest.xml")
    if SAMPLE_PACKAGE.encode("utf-16-le") not in manifest and SAMPLE_PACKAGE.encode() not in manifest:
        raise GuardError("refused: the APK does not declare package %s" % SAMPLE_PACKAGE)


def _logcat_ok(rest):
    """Only a plain dump: -d, optionally -v <format>, -b <one buffer>, -t/-T <count>, each at most once, nothing positional."""
    seen, i = set(), 0
    while i < len(rest):
        t = rest[i]
        if t == "-d" and "d" not in seen:
            seen.add("d")
            i += 1
            continue
        pinned = {"-v": LOGCAT_FORMATS, "-b": LOGCAT_BUFFERS}.get(t)
        counted = t in ("-t", "-T")
        if (pinned is None and not counted) or t in seen or i + 1 >= len(rest):
            return False
        value = rest[i + 1]
        if (counted and DIGITS.fullmatch(value) is None) or (pinned is not None and value not in pinned):
            return False
        seen.add(t)
        i += 2
    return "d" in seen


def check_physical_adb_args(args, lock_dir=None):
    """Return args unchanged if they target the one allowed Samsung explicitly, hold the devlock, and stay inside the sample's own package.
    Fail closed: every token must be inert (SAFE_TOKEN) and the values of each allowed command are pinned."""
    args = list(args)
    if len(args) < 2 or args[0] != "-s":
        raise GuardError("refused: adb needs '-s <allowed id>' as its first option (no implicit target)")
    ids = _android_ids()
    if args[1] not in ids:
        raise GuardError("refused: %r is not an allowed device id" % (args[1],))
    check_lock(ids[0], lock_dir)
    if len(args) < 3 or args[2].startswith("-"):
        raise GuardError("refused: adb needs a subcommand right after the serial")
    sub, rest = args[2], args[3:]
    _require_inert(args[2:])
    if sub == "shell":
        _shell_allowed(rest)
    elif sub == "install":
        flags, path = rest[:-1], rest[-1:]
        if not path or not set(flags) <= {"-r", "-t", "-g"} or len(set(flags)) != len(flags):
            raise GuardError("refused: adb install takes only -r -t -g and one path")
        _check_sample_apk(path[0])
    elif sub == "uninstall":
        if rest != [SAMPLE_PACKAGE]:
            raise GuardError("refused: only %s may be uninstalled" % SAMPLE_PACKAGE)
    elif sub == "logcat":
        if not _logcat_ok(rest):
            raise GuardError("refused: logcat only as a read-only dump (-d, optional -v/-b/-t/-T with pinned values; never -c)")
    elif sub == "exec-out":
        if rest != ["screencap", "-p"]:
            raise GuardError("refused: exec-out only for screencap -p")
    elif sub == "reverse":
        port = re.compile(r"tcp:\d{2,5}")
        good = (len(rest) == 2 and all(port.fullmatch(t) for t in rest)) or (len(rest) == 2 and rest[0] == "--remove" and port.fullmatch(rest[1])) or rest == ["--list"]
        if not good:
            raise GuardError("refused: reverse only tcp:PORT tcp:PORT, --remove tcp:PORT or --list (never --remove-all)")
    else:
        raise GuardError("refused: adb %s is not allowed on a real device" % sub)
    return args


def require_allowed_android(serial, runner):
    """runner(adb_args) -> stdout. The allowed id must really report the allowed model."""
    if serial not in _android_ids():
        raise GuardError("refused: %r is not the allowed device id" % (serial,))
    model = (runner(["-s", serial, "shell", "getprop", "ro.product.model"]) or "").strip()
    if model != ALLOWED_ANDROID_MODEL:
        raise GuardError("refused: %s reports model %r, expected %s" % (serial, model, ALLOWED_ANDROID_MODEL))


_DC_FLAGS_WITH_VALUE = {"--subdirectory", "--device", "--environment-variables", "--json-output", "--log-output", "--timeout", "--domain-type", "--domain-identifier", "--source", "--destination"}
_DC_FLAGS = {"--terminate-existing", "--console", "--quiet", "--verbose", "--start-stopped"}


def _check_launch_env(text):
    """The only environment the sample is launched with: BUGSEE_<known key> -> inert string (never a token, never PATH/DYLD_*)."""
    try:
        env = json.loads(text)
    except ValueError:
        raise GuardError("refused: --environment-variables is not JSON")
    allowed = {"BUGSEE_" + k.upper().replace("-", "_") for k in LAUNCH_EXTRA_KEYS}
    if not isinstance(env, dict) or not set(env) <= allowed or not all(isinstance(v, str) and SAFE_TOKEN.fullmatch(v) for v in env.values()):
        raise GuardError("refused: --environment-variables may only carry BUGSEE_{%s} with inert string values" % ",".join(sorted(allowed)))


def _sample_app_ok(path):
    """The sample's own .app under its build output (symlinks and '..' resolved), whose Info.plist names the sample bundle id."""
    real = os.path.realpath(path)
    root = os.path.join(os.path.realpath(SAMPLE_BUILD_ROOT), "bin") + os.sep
    if os.path.normpath(path) != path or os.path.islink(path) or not real.startswith(root) or os.path.basename(real) != "Bugsee.Sample.Maui.app" or not os.path.isdir(real):
        return False
    try:
        with open(os.path.join(real, "Info.plist"), "rb") as f:
            return SAMPLE_BUNDLE_ID.encode() in f.read()
    except OSError:
        return False


def check_devicectl_args(args, lock_dir=None):
    """Return args unchanged for `devicectl device ...` aimed at exactly the allowed iPhone, with the devlock held, inside the sample's bundle."""
    args = list(args)
    devs = [args[i + 1] for i in range(len(args) - 1) if args[i] == "--device"]
    if len(args) < 3 or args[0] != "device" or len(devs) != 1 or args.count("--device") != 1:
        raise GuardError("refused: devicectl needs 'device <verb> ... --device <allowed udid>' exactly once")
    udid = allowed_ios_udid()
    if devs[0] != udid:
        raise GuardError("refused: %r is not an allowed device id" % (devs[0],))
    check_lock(udid, lock_dir)
    verb = tuple(args[1:3])
    rest = args[3:]
    for j, t in enumerate(args):  # every token inert; the one JSON value is parsed and pinned instead
        if j > 0 and args[j - 1] == "--environment-variables":
            _check_launch_env(t)
        else:
            _require_inert([t])
    positional, i = [], 0
    while i < len(rest):
        t = rest[i]
        if t in _DC_FLAGS_WITH_VALUE:
            i += 2
            continue
        if t in _DC_FLAGS:
            i += 1
            continue
        if t.startswith("-"):
            raise GuardError("refused: devicectl option %s is not allowed" % t)
        positional.append(t)
        i += 1
    opts = {rest[j]: rest[j + 1] for j in range(len(rest) - 1) if rest[j] in _DC_FLAGS_WITH_VALUE}
    if verb[0] == "info" and verb[1] in ("details", "processes", "apps", "lockState"):
        ok = not positional
    elif verb == ("install", "app"):
        ok = len(positional) == 1 and _sample_app_ok(positional[0])
    elif verb == ("uninstall", "app"):
        ok = positional == [SAMPLE_BUNDLE_ID]
    elif verb == ("process", "launch"):
        ok = positional == [SAMPLE_BUNDLE_ID] and args[-1] == SAMPLE_BUNDLE_ID
    elif verb == ("copy", "from") and opts.get("--domain-type") == "systemCrashLogs":
        src = opts.get("--source", "")
        ok = not positional and re.fullmatch(r"Bugsee\.Sample\.Maui[A-Za-z0-9._-]*\.ips", src) is not None  # only this sample's own crash logs
    elif verb == ("info", "files"):
        dt = opts.get("--domain-type")
        ok = not positional and (dt == "systemCrashLogs" or (dt == "appDataContainer" and opts.get("--domain-identifier") == SAMPLE_BUNDLE_ID))
    elif verb == ("copy", "from"):
        ok = not positional and opts.get("--domain-identifier") == SAMPLE_BUNDLE_ID
    else:
        ok = False
    if not ok:
        raise GuardError("refused: devicectl %s is not in the allowlist (sample bundle only)" % " ".join(args[:3]))
    return args


def check_lan_endpoint(url, lan_host):
    """Physical iPhone only: the endpoint is http on exactly the one private IPv4 the mock binds to for the run (nothing else, never a wildcard)."""
    try:
        ip = ipaddress.ip_address(lan_host)
    except ValueError:
        raise GuardError("refused: %r is not an IP address" % (lan_host,))
    if ip.version != 4 or not ip.is_private or ip.is_loopback or ip.is_unspecified:
        raise GuardError("refused: %s is not a private LAN IPv4" % lan_host)
    try:
        p = urlsplit(url or "")
        host = p.hostname
    except ValueError:
        raise GuardError("refused: bad endpoint")
    if p.scheme != "http" or host != lan_host:
        raise GuardError("refused: endpoint must be http on %s, got %r" % (lan_host, url))
