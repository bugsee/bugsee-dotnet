"""Allowlist guard for the device verification harness.

A PHYSICAL phone may be attached to the machine that runs the harness. It is never a target. Every helper in this directory
goes through this module: adb only with an explicit emulator serial (-s emulator-NNNN, an even console port 5554..5584),
never an implicit selector (-d, -e, no -s, ANDROID_SERIAL), simctl only for simulator UDIDs or 'booted', and the app only with a loopback endpoint and the
all-zero placeholder token. Anything else raises GuardError.
"""
import os
import re
from urllib.parse import urlsplit

# The physical phone of the development machine. The allowlist alone already refuses it; this is a second, explicit lock.
KNOWN_PHYSICAL_SERIALS = ("PHYSICAL0000TEST",)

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


def _no_physical(args):
    for a in args:
        for p in KNOWN_PHYSICAL_SERIALS:
            if p in a:
                raise GuardError("refused: argument names the physical device")


def check_adb_args(args):
    """Return args unchanged if they target one emulator explicitly, else raise GuardError."""
    args = list(args)
    _no_physical(args)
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
    _no_physical(args)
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
