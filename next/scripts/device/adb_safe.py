#!/usr/bin/env python3
"""adb that refuses everything but an explicit emulator target.  adb_safe.py -s emulator-5554 shell getprop ...   |   adb_safe.py --list
BUGSEE_ADB overrides the adb path (tests); default $ANDROID_HOME/platform-tools/adb, then PATH."""
import os
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import device_guard as g


def adb_path():
    if os.environ.get("BUGSEE_ADB"):
        return os.environ["BUGSEE_ADB"]
    home = os.environ.get("ANDROID_HOME") or os.path.expanduser("~/Library/Android/sdk")
    p = os.path.join(home, "platform-tools", "adb")
    return p if os.path.exists(p) else (shutil.which("adb") or "adb")


def main(argv):
    env = g.sanitized_env(os.environ)
    try:
        if argv == ["--list"]:  # the only server-level query: prints emulators, hides everything else
            out = subprocess.run([adb_path(), "devices"], env=env, capture_output=True, text=True, timeout=30).stdout
            for serial, state in g.emulators_in_device_list(out):
                print(serial, state)
            return 0
        if argv[:1] == ["--physical"]:  # the one allowed Samsung only; needs the devlock held by dotnet-sdk
            args = g.check_physical_adb_args(argv[1:])
        else:
            args = g.check_adb_args(argv)
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    return subprocess.call([adb_path()] + args, env=env)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
