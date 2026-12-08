"""Pure builders for the commands that start a sample-app scenario; they validate through device_guard (loopback endpoint, known scenario, no token)."""
import json
import re

import device_guard as g

SCENARIOS = ("smoke", "crash-managed-null", "crash-native", "secure", "vh", "idle", "facade", "crash-hook-default", "crash-hook-optout")
ALLOWED_KEYS = ("scenario", "endpoint", "nonce", "signal", "crash-signals")
SAFE_VALUE = re.compile(r"^[A-Za-z0-9._:/-]+$")


def _validate(extras, lan_host=None):
    for k, v in extras.items():
        if k not in ALLOWED_KEYS:
            raise g.GuardError("refused: launch extra %r is not allowed (tokens are never passed)" % k)
        if not SAFE_VALUE.match(v):
            raise g.GuardError("refused: launch extra %r has unsafe characters" % k)
    if extras.get("scenario") not in SCENARIOS:
        raise g.GuardError("refused: unknown scenario %r" % extras.get("scenario"))
    if "endpoint" in extras:
        if lan_host:
            g.check_lan_endpoint(extras["endpoint"], lan_host)
        else:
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


def devicectl_launch_args(udid, bundle_id, extras, lan_host):
    """`devicectl device process launch` for the physical iPhone: the iOS runtime reads BUGSEE_* environment variables, and the endpoint is the one LAN host."""
    _validate(extras, lan_host)
    env = {"BUGSEE_" + k.upper().replace("-", "_"): v for k, v in extras.items()}
    return ["device", "process", "launch", "--device", udid, "--terminate-existing", "--console", "--environment-variables", json.dumps(env, sort_keys=False), bundle_id]

COMPONENT = re.compile(r"(?<![\w.])([A-Za-z0-9_.]+)/([A-Za-z0-9_.$]+)(?![\w.$])")


def launcher_component(text, package):
    """package/Activity from `cmd package resolve-activity --brief` (API 24+, the last component line) or from the MAIN entry of
    `dumpsys package` (API 23 has no `cmd`; the output also names providers and receivers of the package); None if absent."""
    marker = text.find("android.intent.action.MAIN:")
    scope = text[marker:] if marker >= 0 else text
    lines = [l.strip() for l in scope.splitlines() if l.strip()]
    for line in (lines if marker >= 0 else reversed(lines)):
        for m in COMPONENT.finditer(line):
            if m.group(1) == package:
                return m.group(1) + "/" + m.group(2)
    return None


def app_pids(pidof_out, ps_out, package):
    """PIDs of the app. `pidof` is trusted when it prints a few numbers or nothing; API 23's prints every process, then `ps` (name in the last column) decides."""
    toks = pidof_out.split()
    if not toks:
        return []
    if len(toks) <= 8 and all(t.isdigit() for t in toks):
        return toks
    pids = []
    for line in ps_out.splitlines():
        cols = line.split()
        if len(cols) >= 2 and cols[-1] == package and cols[1].isdigit():
            pids.append(cols[1])
    return pids
