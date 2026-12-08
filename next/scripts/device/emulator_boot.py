#!/usr/bin/env python3
"""Boot an Android emulator by AVD name on an explicit console port and wait for sys.boot_completed.
  emulator_boot.py Pixel_7_Pro [--port 5556] [--log DIR] [--headless]
Prints the serial (emulator-PORT) on success. Never touches another device: the serial comes from the allowlist plan, adb goes through the guard."""
import argparse
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import adb_safe
import device_guard as g


def sdk():
    return os.environ.get("ANDROID_HOME") or os.path.expanduser("~/Library/Android/sdk")


def adb(serial, *args, timeout=30):
    cmd = [adb_safe.adb_path()] + g.check_adb_args(["-s", serial] + list(args))
    return subprocess.run(cmd, env=g.sanitized_env(os.environ), capture_output=True, text=True, timeout=timeout, stdin=subprocess.DEVNULL).stdout


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("avd")
    ap.add_argument("--port", type=int, default=5556)
    ap.add_argument("--log", default=os.getcwd())
    ap.add_argument("--headless", action="store_true")
    ap.add_argument("--timeout", type=int, default=300)
    a = ap.parse_args(argv)
    emu = os.path.join(sdk(), "emulator", "emulator")
    avds = subprocess.run([emu, "-list-avds"], capture_output=True, text=True, stdin=subprocess.DEVNULL).stdout.split()
    try:
        plan = g.plan_emulator_boot(a.avd, a.port, avds)
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    serial = plan["serial"]
    if any(s == serial for s, _ in g.emulators_in_device_list(subprocess.run([adb_safe.adb_path(), "devices"], capture_output=True, text=True, env=g.sanitized_env(os.environ), stdin=subprocess.DEVNULL).stdout)):
        print("refused: %s already exists; not reusing a running emulator blindly" % serial, file=sys.stderr)
        return 2
    os.makedirs(a.log, exist_ok=True)
    log = open(os.path.join(a.log, "emulator-%s.log" % a.avd), "w")
    subprocess.Popen([emu] + plan["args"] + (["-no-window"] if a.headless else []), stdout=log, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, start_new_session=True)
    deadline = time.time() + a.timeout
    while time.time() < deadline:
        try:
            if adb(serial, "shell", "getprop", "sys.boot_completed").strip() == "1":
                g.require_emulator(serial, lambda args: subprocess.run([adb_safe.adb_path()] + args, capture_output=True, text=True, env=g.sanitized_env(os.environ), stdin=subprocess.DEVNULL).stdout)
                print(serial)
                return 0
        except (subprocess.TimeoutExpired, g.GuardError):
            pass
        time.sleep(3)
    print("timeout waiting for %s" % serial, file=sys.stderr)
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
