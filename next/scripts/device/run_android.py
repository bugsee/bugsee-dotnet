#!/usr/bin/env python3
"""Run one sample-app scenario on an Android EMULATOR and keep the evidence in a run directory.

  run_android.py --serial emulator-5556 --scenario smoke --apk <path.apk> --run-dir <dir> [--port 8196] [--wait 45]
                 [--keep-mock] [--no-clear] [--reuse-mock] [--signal segv|abrt] [--crash-signals all|default]

Every adb call goes through device_guard (explicit allowlisted emulator serial; the physical phone is refused). The mock ingest is started on
127.0.0.1:PORT unless --reuse-mock, reached from the emulator through `adb reverse`. Evidence in RUN_DIR: mock/ (requests.jsonl, bodies/),
logcat.txt, screenshot.png, events.json, requests.json, bundles.json, meta.json.
"""
import argparse
import json
import os
import subprocess
import sys
import time
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import adb_safe
import device_guard as g
import scenario_cmd

PACKAGE = "com.bugsee.sample.maui"
MOCK = os.path.join(HERE, "..", "..", "tools", "mock-ingest", "mock_ingest.py")


PHYSICAL = False  # --physical: the one allowed Samsung (guard: exact id, verified model, devlock held by dotnet-sdk)


def adb(serial, *args, timeout=120, binary=False):
    check = g.check_physical_adb_args if PHYSICAL else g.check_adb_args
    cmd = [adb_safe.adb_path()] + check(["-s", serial] + list(args))
    r = subprocess.run(cmd, env=g.sanitized_env(os.environ), capture_output=True, timeout=timeout, stdin=subprocess.DEVNULL)
    return r.stdout if binary else r.stdout.decode(errors="replace") + r.stderr.decode(errors="replace")


def get_json(port, path):
    with urllib.request.urlopen("http://127.0.0.1:%d%s" % (port, path), timeout=10) as r:
        return json.loads(r.read())


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("--serial", required=True)
    ap.add_argument("--scenario", required=True)
    ap.add_argument("--apk")
    ap.add_argument("--run-dir", required=True)
    ap.add_argument("--port", type=int, default=8196)
    ap.add_argument("--wait", type=int, default=45)
    ap.add_argument("--no-clear", action="store_true", help="keep app data (a second launch picks up retained crash bundles)")
    ap.add_argument("--reuse-mock", action="store_true")
    ap.add_argument("--signal", default="segv")
    ap.add_argument("--crash-signals", default="all")
    ap.add_argument("--nonce", default=str(int(time.time()))[-8:])
    ap.add_argument("--physical", action="store_true", help="the allowed real Samsung instead of an emulator (needs the devlock held by dotnet-sdk)")
    a = ap.parse_args(argv)
    global PHYSICAL
    PHYSICAL = a.physical
    try:
        run = lambda args: subprocess.run([adb_safe.adb_path()] + args, capture_output=True, text=True, env=g.sanitized_env(os.environ), stdin=subprocess.DEVNULL).stdout
        if PHYSICAL:
            g.check_physical_adb_args(["-s", a.serial, "shell", "getprop", "ro.product.model"])
            g.require_allowed_android(a.serial, run)
        else:
            g.check_adb_args(["-s", a.serial, "shell", "true"])
            g.require_emulator(a.serial, run)
        extras = {"scenario": a.scenario, "endpoint": "http://127.0.0.1:%d" % a.port, "nonce": a.nonce, "signal": a.signal, "crash-signals": a.crash_signals}
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    os.makedirs(a.run_dir, exist_ok=True)
    mock = None
    if not a.reuse_mock:
        mock = subprocess.Popen([sys.executable, MOCK, str(a.port), os.path.join(a.run_dir, "mock")], stdin=subprocess.DEVNULL,
                                stdout=open(os.path.join(a.run_dir, "mock.out"), "w"), stderr=subprocess.STDOUT)
        for _ in range(50):
            try:
                get_json(a.port, "/__health")
                break
            except Exception:
                time.sleep(0.2)
    meta = {"serial": "<allowed-android-device>" if PHYSICAL else a.serial, "scenario": a.scenario, "nonce": a.nonce, "started": time.time(), "physical": PHYSICAL}
    reversed_port = False
    try:
        if PHYSICAL:
            meta["model"] = adb(a.serial, "shell", "getprop", "ro.product.model").strip()
            meta["android"] = adb(a.serial, "shell", "getprop", "ro.build.version.release").strip()
            existing = adb(a.serial, "reverse", "--list")
            meta["reverse_before"] = existing
            if "tcp:%d" % a.port in existing:
                raise SystemExit("refused: tcp:%d already has a reverse rule (not ours): pick another --port" % a.port)
        print(adb(a.serial, "reverse", "tcp:%d" % a.port, "tcp:%d" % a.port), end="")
        reversed_port = True
        if a.apk:
            meta["install"] = adb(a.serial, "install", "-r", "-t", a.apk, timeout=300).strip()
        adb(a.serial, "shell", "am", "force-stop", PACKAGE)  # a second `am start` would only bring the old process to the front
        if not a.no_clear:
            adb(a.serial, "shell", "pm", "clear", PACKAGE)
        adb(a.serial, "shell", "pm", "grant", PACKAGE, "android.permission.POST_NOTIFICATIONS")
        if not PHYSICAL:
            adb(a.serial, "logcat", "-c")  # a real device's shared log buffer is never cleared
        out = adb(a.serial, "shell", "cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", PACKAGE)
        component = scenario_cmd.launcher_component(out, PACKAGE) or scenario_cmd.launcher_component(adb(a.serial, "shell", "dumpsys", "package", PACKAGE), PACKAGE)
        if not component:
            print("no launcher activity found for " + PACKAGE, file=sys.stderr)
            return 1
        am = scenario_cmd.am_start_args(component, extras)
        meta["adb_start"] = am
        meta["am_start"] = adb(a.serial, *am).strip()
        time.sleep(a.wait)
        pidof = adb(a.serial, "shell", "pidof", PACKAGE)
        meta["pid"] = " ".join(scenario_cmd.app_pids(pidof, adb(a.serial, "shell", "ps") if len(pidof.split()) > 8 and not PHYSICAL else "", PACKAGE))
        with open(os.path.join(a.run_dir, "logcat.txt"), "w") as f:
            f.write(adb(a.serial, "logcat", "-d", "-v", "threadtime", *(("-t", "8000") if PHYSICAL else ()), timeout=240))  # a real device's buffer is large: the last 8000 lines
        with open(os.path.join(a.run_dir, "screenshot.png"), "wb") as f:
            f.write(adb(a.serial, "exec-out", "screencap", "-p", binary=True))
        for name, path in (("events", "/__events"), ("requests", "/__requests"), ("bundles", "/__bundles")):
            with open(os.path.join(a.run_dir, name + ".json"), "w") as f:
                json.dump(get_json(a.port, path), f, indent=1)
        meta["summary"] = get_json(a.port, "/__summary")
    finally:
        if reversed_port:
            meta["reverse_removed"] = adb(a.serial, "reverse", "--remove", "tcp:%d" % a.port).strip()
        meta["ended"] = time.time()
        with open(os.path.join(a.run_dir, "meta.json"), "w") as f:
            json.dump(meta, f, indent=1)
        if mock:
            mock.terminate()
    print(json.dumps(meta["summary"]))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
