#!/usr/bin/env python3
"""Run one sample-app scenario on the allowed PHYSICAL iPhone (devicectl) and keep the evidence in a run directory.

  run_ios_device.py --scenario smoke --run-dir <dir> --lan-host <Mac LAN IPv4> [--app <path.app>] [--port 8231] [--wait 45]
                    [--signal segv|abrt] [--crash-signals all|default] [--uninstall]

Every devicectl call goes through device_guard.check_devicectl_args (exactly the allowed UDID, devlock held by dotnet-sdk, sample bundle only). The mock
ingest binds ONE private LAN address (--lan-host) for this process only (BUGSEE_MOCK_LAN_HOST), because a physical iPhone has no loopback tunnel to the Mac.
Evidence in RUN_DIR: mock/, events.json, requests.json, bundles.json, app.stdout (console), container/ (the app's Library/Caches/com.bugsee.data), device.json, meta.json.
"""
import argparse
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import device_guard as g
import scenario_cmd

MOCK = os.path.join(HERE, "..", "..", "tools", "mock-ingest", "mock_ingest.py")
UDID = None  # resolved in main() from BUGSEE_DEVICE_ALLOW_IOS / devices.local.json (see device_guard); never written to the repo or the evidence
PLACEHOLDER = "<allowed-ios-device>"
BUNDLE = g.SAMPLE_BUNDLE_ID


def dc(*args, timeout=300):
    cmd = ["xcrun", "devicectl"] + g.check_devicectl_args(list(args))
    r = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, stdin=subprocess.DEVNULL)
    return r.returncode, r.stdout + r.stderr


def dc_json(*args):
    with tempfile.TemporaryDirectory() as t:
        out = os.path.join(t, "o.json")
        rc, text = dc(*args, "--json-output", out)
        try:
            with open(out) as f:
                return rc, json.load(f), text
        except (OSError, ValueError):
            return rc, None, text


def sample_crash_logs():
    rc, text = dc("device", "info", "files", "--device", UDID, "--domain-type", "systemCrashLogs")
    return sorted({t for line in text.splitlines() for t in line.split() if t.startswith("Bugsee.Sample.Maui") and t.endswith(".ips")})


def get_json(host, port, path):
    with urllib.request.urlopen("http://%s:%d%s" % (host, port, path), timeout=10) as r:
        return json.loads(r.read())


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("--scenario", required=True)
    ap.add_argument("--run-dir", required=True)
    ap.add_argument("--lan-host", required=True)
    ap.add_argument("--app")
    ap.add_argument("--port", type=int, default=8231)
    ap.add_argument("--wait", type=int, default=45)
    ap.add_argument("--signal", default="segv")
    ap.add_argument("--crash-signals", default="all")
    ap.add_argument("--nonce", default=str(int(time.time()))[-8:])
    ap.add_argument("--uninstall", action="store_true", help="only uninstall the sample and exit")
    a = ap.parse_args(argv)
    global UDID
    try:
        UDID = g.allowed_ios_udid()
        if a.uninstall:
            rc, out = dc("device", "uninstall", "app", "--device", UDID, BUNDLE)
            print(rc, out.strip())
            return rc
        endpoint = "http://%s:%d" % (a.lan_host, a.port)
        extras = {"scenario": a.scenario, "endpoint": endpoint, "nonce": a.nonce, "signal": a.signal, "crash-signals": a.crash_signals}
        launch = scenario_cmd.devicectl_launch_args(UDID, BUNDLE, extras, a.lan_host)
        g.check_devicectl_args(launch)
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    os.makedirs(a.run_dir, exist_ok=True)
    meta = {"udid": PLACEHOLDER, "scenario": a.scenario, "nonce": a.nonce, "started": time.time(), "endpoint": endpoint, "crash_signals": a.crash_signals, "signal": a.signal}
    mock = launcher = None
    try:
        rc, info, _ = dc_json("device", "info", "details", "--device", UDID)
        if info:
            r = info.get("result", {})
            meta["device"] = {"model": r.get("hardwareProperties", {}).get("marketingName"), "product": r.get("hardwareProperties", {}).get("productType"),
                              "os": r.get("deviceProperties", {}).get("osVersionNumber"), "build": r.get("deviceProperties", {}).get("osBuildUpdate")}
        _, lock, text = dc_json("device", "info", "lockState", "--device", UDID)
        meta["lock_state"] = lock.get("result") if lock else text.strip()[-300:]
        if isinstance(meta["lock_state"], dict) and "deviceIdentifier" in meta["lock_state"]:
            meta["lock_state"]["deviceIdentifier"] = PLACEHOLDER  # a stable hardware id: never kept in the evidence
        env = dict(os.environ, BUGSEE_MOCK_LAN_HOST=a.lan_host)
        mock = subprocess.Popen([sys.executable, MOCK, str(a.port), os.path.join(a.run_dir, "mock")], stdin=subprocess.DEVNULL, env=env,
                                stdout=open(os.path.join(a.run_dir, "mock.out"), "w"), stderr=subprocess.STDOUT)
        for _ in range(50):
            try:
                get_json(a.lan_host, a.port, "/__health")
                break
            except Exception:
                time.sleep(0.2)
        if a.app:
            meta["install"] = dc("device", "install", "app", "--device", UDID, a.app)[1].strip()[-600:]
        logs_before = set(sample_crash_logs())
        with open(os.path.join(a.run_dir, "app.stdout"), "w") as out:
            launcher = subprocess.Popen(["xcrun", "devicectl"] + launch, stdout=out, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)
            t0 = time.time()
            while time.time() - t0 < a.wait and launcher.poll() is None:
                time.sleep(1)
            meta["launcher_exit"] = launcher.poll()  # None: the app still ran at the end of the wait (devicectl --console is detached below)
        with open(os.path.join(a.run_dir, "app.stdout")) as f:  # the app echoes every evidence step to the console as well (the mock may be unreachable)
            lines = [json.loads(l.split("BUGSEE-EVIDENCE ", 1)[1]) for l in f if "BUGSEE-EVIDENCE " in l]
        with open(os.path.join(a.run_dir, "console-events.json"), "w") as f:
            json.dump(lines, f, indent=1)
        new_logs = [n for n in sample_crash_logs() if n not in logs_before]
        meta["new_crash_logs"] = new_logs
        for n in new_logs:
            dc("device", "copy", "from", "--device", UDID, "--domain-type", "systemCrashLogs", "--source", n, "--destination", os.path.join(a.run_dir, "crashlogs", n))
        rc, procs, text = dc_json("device", "info", "processes", "--device", UDID)
        running = [p for p in (procs or {}).get("result", {}).get("runningProcesses", []) if BUNDLE.split(".")[-1] in json.dumps(p) or "Bugsee.Sample" in json.dumps(p)]
        meta["running_after_wait"] = [p.get("executable") for p in running]
        rc, out = dc("device", "copy", "from", "--device", UDID, "--domain-type", "appDataContainer", "--domain-identifier", BUNDLE,
                     "--source", "Library/Caches/com.bugsee.data", "--destination", os.path.join(a.run_dir, "container"))
        meta["copy_container"] = [rc, out.strip()[-300:]]
        for name, path in (("events", "/__events"), ("requests", "/__requests"), ("bundles", "/__bundles")):
            with open(os.path.join(a.run_dir, name + ".json"), "w") as f:
                json.dump(get_json(a.lan_host, a.port, path), f, indent=1)
        meta["summary"] = get_json(a.lan_host, a.port, "/__summary")
    finally:
        if launcher and launcher.poll() is None:
            launcher.terminate()
        meta["ended"] = time.time()
        with open(os.path.join(a.run_dir, "meta.json"), "w") as f:
            json.dump(meta, f, indent=1)
        if mock:
            mock.terminate()
    print(json.dumps(meta.get("summary")))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
