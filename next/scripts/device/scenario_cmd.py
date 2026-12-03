"""Pure builders for the commands that start a sample-app scenario; they validate through device_guard (loopback endpoint, known scenario, no token)."""
import re

import device_guard as g

SCENARIOS = ("smoke", "crash-managed-null", "crash-native", "secure", "vh", "idle", "facade")
ALLOWED_KEYS = ("scenario", "endpoint", "nonce", "signal", "crash-signals")
SAFE_VALUE = re.compile(r"^[A-Za-z0-9._:/-]+$")


def _validate(extras):
    for k, v in extras.items():
        if k not in ALLOWED_KEYS:
            raise g.GuardError("refused: launch extra %r is not allowed (tokens are never passed)" % k)
        if not SAFE_VALUE.match(v):
            raise g.GuardError("refused: launch extra %r has unsafe characters" % k)
    if extras.get("scenario") not in SCENARIOS:
        raise g.GuardError("refused: unknown scenario %r" % extras.get("scenario"))
    if "endpoint" in extras:
        g.check_endpoint(extras["endpoint"])
    return extras


def am_start_args(component, extras):
    """adb args after '-s SERIAL' for: am start of the launcher activity (package/.Activity component) with string extras."""
    _validate(extras)
    a = ["shell", "am", "start", "-W", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", "-n", component]
    for k, v in extras.items():
        a += ["--es", k, v]
    return a


def simctl_launch_args(device, bundle_id, extras):
    _validate(extras)
    a = ["launch", "--console-pty", device, bundle_id]
    for k, v in extras.items():
        a += ["--" + k, v]
    return a


COMPONENT = re.compile(r"(?<![\w.])([A-Za-z0-9_.]+)/([A-Za-z0-9_.$]+)(?![\w.$])")


def launcher_component(text, package):
    """package/Activity from `cmd package resolve-activity --brief` (API 24+) or from `dumpsys package` (API 23 has no `cmd`); None if absent."""
    for line in reversed([l.strip() for l in text.splitlines() if l.strip()]):
        for m in COMPONENT.finditer(line):
            if m.group(1) == package:
                return m.group(1) + "/" + m.group(2)
    return None
