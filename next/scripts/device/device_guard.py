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


def _shell_allowed(rest):
    if not rest:
        raise GuardError("refused: adb shell needs an allowlisted command")
    cmd, a = rest[0], rest[1:]
    ok = False
    if cmd == "getprop":
        ok = len(a) == 1
    elif cmd == "pidof":
        ok = a == [SAMPLE_PACKAGE]
    elif cmd == "am" and a[:1] == ["force-stop"]:
        ok = a[1:] == [SAMPLE_PACKAGE]
    elif cmd == "am" and a[:1] == ["start"]:
        comp = [a[i + 1] for i in range(len(a) - 1) if a[i] == "-n"]
        ok = len(comp) == 1 and comp[0].startswith(SAMPLE_PACKAGE + "/")
    elif cmd == "pm" and a[:1] == ["clear"]:
        ok = a[1:] == [SAMPLE_PACKAGE]
    elif cmd == "pm" and a[:1] == ["grant"]:
        ok = len(a) == 3 and a[1] == SAMPLE_PACKAGE
    elif cmd == "cmd" and a[:2] == ["package", "resolve-activity"]:
        ok = bool(a[2:]) and a[-1] == SAMPLE_PACKAGE
    elif cmd == "input":
        ok = a == ["keyevent", "KEYCODE_WAKEUP"]
    elif cmd == "dumpsys":
        ok = len(a) == 1 and a[0] in ("window", "power")
    if not ok:
        raise GuardError("refused: adb shell %s is not in the allowlist (sample package only)" % " ".join(rest))


def check_physical_adb_args(args, lock_dir=None):
    """Return args unchanged if they target the one allowed Samsung explicitly, hold the devlock, and stay inside the sample's own package."""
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
    if sub == "shell":
        _shell_allowed(rest)
    elif sub == "install":
        if not rest or not set(rest[:-1]) <= {"-r", "-t", "-g"}:
            raise GuardError("refused: adb install takes only -r -t -g and a path")
    elif sub == "uninstall":
        if rest != [SAMPLE_PACKAGE]:
            raise GuardError("refused: only %s may be uninstalled" % SAMPLE_PACKAGE)
    elif sub == "logcat":
        if "-d" not in rest or any(t.startswith("-") and t not in ("-d", "-v", "-T", "-t", "-b") for t in rest):
            raise GuardError("refused: logcat only as a read-only dump (-d; never -c)")
    elif sub == "exec-out":
        if rest != ["screencap", "-p"]:
            raise GuardError("refused: exec-out only for screencap -p")
    elif sub == "reverse":
        port = re.compile(r"^tcp:\d{2,5}$")
        good = (len(rest) == 2 and all(port.match(t) for t in rest)) or (len(rest) == 2 and rest[0] == "--remove" and port.match(rest[1])) or rest == ["--list"]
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
        ok = len(positional) == 1 and positional[0].endswith(".app")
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
