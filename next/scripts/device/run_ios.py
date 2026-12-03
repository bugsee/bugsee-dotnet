#!/usr/bin/env python3
"""Run one sample-app scenario on an iOS SIMULATOR and keep the evidence in a run directory.

  run_ios.py --udid <simulator UDID> --scenario smoke --app <path.app> --run-dir <dir> [--port 8196] [--wait 45] [--no-uninstall]

All simctl calls go through device_guard.check_simctl_args (simulators only, non-destructive subcommands). The simulator shares the host's
network: the app reaches the mock ingest at http://127.0.0.1:PORT. The .app is re-signed ad hoc before install (the linker-signed flags 0x20002 of
the build output must not be installed as is, workbook 10.3.6). Evidence: mock/, events.json, requests.json, bundles.json, meta.json, screenshot.png, app.stdout.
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
import device_guard as g
import scenario_cmd

BUNDLE_ID = "com.bugsee.sample.maui"
MOCK = os.path.join(HERE, "..", "..", "tools", "mock-ingest", "mock_ingest.py")


def simctl(*args, timeout=180):
    cmd = ["xcrun", "simctl"] + g.check_simctl_args(list(args))
    r = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, stdin=subprocess.DEVNULL)
    return r.returncode, r.stdout + r.stderr


def get_json(port, path):
    with urllib.request.urlopen("http://127.0.0.1:%d%s" % (port, path), timeout=10) as r:
        return json.loads(r.read())


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("--udid", required=True)
    ap.add_argument("--scenario", required=True)
    ap.add_argument("--app")
    ap.add_argument("--run-dir", required=True)
    ap.add_argument("--port", type=int, default=8196)
    ap.add_argument("--wait", type=int, default=45)
    ap.add_argument("--no-uninstall", action="store_true")
    ap.add_argument("--signal", default="segv")
    ap.add_argument("--crash-signals", default="all")
    ap.add_argument("--nonce", default=str(int(time.time()))[-8:])
    a = ap.parse_args(argv)
    os.makedirs(a.run_dir, exist_ok=True)
    import tempfile
    # simctl cannot open a stdout file on the external volume (launch is denied by SBMainWorkspace): write into a temp dir, copy at the end
    stdout_tmp = tempfile.mkdtemp(prefix="bugsee-ios-")
    stdout_path = os.path.join(stdout_tmp, "app.stdout")
    try:
        extras = {"scenario": a.scenario, "endpoint": "http://127.0.0.1:%d" % a.port, "nonce": a.nonce, "signal": a.signal, "crash-signals": a.crash_signals}
        launch = scenario_cmd.simctl_launch_args(a.udid, BUNDLE_ID, extras)
        launch = ["launch", "--terminate-running-process", "--stdout=" + stdout_path, "--stderr=" + stdout_path] + launch[2:]
        g.check_simctl_args(launch)
        g.check_simctl_args(["install", a.udid, "x"])
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    mock = None
    meta = {"udid": a.udid, "scenario": a.scenario, "nonce": a.nonce, "started": time.time(), "launch": launch}
    try:
        mock = subprocess.Popen([sys.executable, MOCK, str(a.port), os.path.join(a.run_dir, "mock")], stdin=subprocess.DEVNULL,
                                stdout=open(os.path.join(a.run_dir, "mock.out"), "w"), stderr=subprocess.STDOUT)
        for _ in range(50):
            try:
                get_json(a.port, "/__health")
                break
            except Exception:
                time.sleep(0.2)
        if a.app:
            meta["codesign"] = subprocess.run(["codesign", "--force", "--sign", "-", "--timestamp=none", a.app], capture_output=True, text=True).stderr.strip()
            if not a.no_uninstall:
                meta["uninstall"] = simctl("uninstall", a.udid, BUNDLE_ID)  # a fresh data container: no bundles or crash reports of an earlier run
            meta["install"] = simctl("install", a.udid, a.app)
        env = dict(os.environ)
        for k, v in extras.items():
            env["SIMCTL_CHILD_BUGSEE_" + k.upper().replace("-", "_")] = v  # the iOS runtime drops launch arguments
        cmd = ["xcrun", "simctl"] + launch
        r = subprocess.run(cmd, capture_output=True, text=True, env=env, stdin=subprocess.DEVNULL, timeout=180)
        rc, out = r.returncode, r.stdout + r.stderr
        meta["launch_result"] = [rc, out.strip()]
        time.sleep(a.wait)
        meta["pid"] = simctl("spawn", a.udid, "launchctl", "list")[1].count(BUNDLE_ID) > 0 and "running" or ""
        import shutil, tempfile  # simctl cannot write to the external volume (Operation not permitted): shoot into a temp dir, then copy
        with tempfile.TemporaryDirectory() as t:
            simctl("io", a.udid, "screenshot", os.path.join(t, "s.png"))
            if os.path.exists(os.path.join(t, "s.png")):
                shutil.copy(os.path.join(t, "s.png"), os.path.join(a.run_dir, "screenshot.png"))
        for name, path in (("events", "/__events"), ("requests", "/__requests"), ("bundles", "/__bundles")):
            with open(os.path.join(a.run_dir, name + ".json"), "w") as f:
                json.dump(get_json(a.port, path), f, indent=1)
        meta["summary"] = get_json(a.port, "/__summary")
        if os.path.exists(stdout_path):
            import shutil
            shutil.copy(stdout_path, os.path.join(a.run_dir, "app.stdout"))
        meta["data_container"] = simctl("get_app_container", a.udid, BUNDLE_ID, "data")[1].strip()
        # iOS uploads through a background session (the mock never sees the PUT): export the bundles kept in the container as plain zips
        import container_bundles
        meta["container_bundles"] = container_bundles.export(container_bundles.bundles_dir(meta["data_container"]), os.path.join(a.run_dir, "container-bundles"))
    finally:
        meta["ended"] = time.time()
        with open(os.path.join(a.run_dir, "meta.json"), "w") as f:
            json.dump(meta, f, indent=1)
        if mock:
            mock.terminate()
    print(json.dumps(meta.get("summary")))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
