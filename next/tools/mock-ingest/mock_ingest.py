#!/usr/bin/env python3
"""Mock Bugsee ingest for the device verification harness (stdlib only, loopback only, never a real token).

Ported from the Flutter wrapper's integration_test/support/mock_api.py, restructured as an importable class so it is unit tested.

What the native SDKs (Android 7.7.0, iOS 7.2.0) call, as far as the binaries show: POST /v2/issues?app_token=... (answered with an upload
endpoint pointing back here; POST /v2/sessions is answered with result.access_token, which the Android SDK needs before it posts an issue), then PUT/POST of the bundle to that endpoint; other paths (sessions, ping, ...) get 200 {} and are recorded.

Every non-control request is recorded: seq, ts, method, path (the token segment after /apps/ redacted), query (secret values redacted), headers
(secret headers dropped), body_size, body_sha256 and the body itself saved under <run_dir>/bodies/. Records are also appended to
<run_dir>/requests.jsonl.

Control endpoints (never recorded), all on the same loopback port:
  GET  /__health                       -> {"ok": true}
  GET  /__requests[?method=&path=&path_prefix=&since=SEQ]  -> JSON list of records
  GET  /__summary                      -> {"total": n, "by_route": {"POST /v2/issues": n}}
  GET  /__bundles                      -> stored upload zips: entries (size, sha256), request.json, manifest.json
  POST /__mode?upload=503|200&issue=0|1   -> change the built-in answers
  POST /__respond  {"match": {"method":..,"path":..,"path_prefix":..}, "status": 200, "json": {...}, "times": N}  -> a configured answer
                   (first matching rule wins; times omitted = forever)
  POST /__reset                        -> forget records, bodies, rules
  POST /__cmd, GET /__cmd, POST /__event, GET /__events -> the in-app command / event channel of the Flutter harness (kept for parity)

Usage: python3 mock_ingest.py PORT RUN_DIR       (env UPLOAD_STATUS=503, ISSUE_OK=1)
"""
import ipaddress
import glob
import hashlib
import json
import os
import re
import sys
import threading
import time
import zipfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qsl, urlsplit

LOOPBACK = {"127.0.0.1", "::1", "localhost"}
SECRET_HEADERS = {"authorization", "proxy-authorization", "cookie", "set-cookie", "x-api-key", "x-app-token", "x-bugsee-token", "x-auth-token"}
SECRET_QUERY = {"app_token", "token", "access_token", "api_key", "key", "secret", "signature", "sig"}
REDACTED = "<redacted>"
DEFAULT_MAX_BODY = 256 * 1024 * 1024


RFC1918 = [ipaddress.ip_network(n) for n in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")]


def is_private_lan_host(host):
    """True only for a literal RFC1918 IPv4 address (no wildcard, no loopback, no name)."""
    try:
        ip = ipaddress.IPv4Address(host)
    except ValueError:
        return False
    return any(ip in n for n in RFC1918)


def redact_path(path):
    return re.sub(r"/apps/[^/]+", "/apps/<token>", path)


class MockIngest:
    def __init__(self, run_dir, host="127.0.0.1", port=0, upload_status=503, issue_ok=True, max_body=DEFAULT_MAX_BODY, allow_lan=False):
        # loopback only, except for the explicit physical-iPhone opt-in: exactly one private LAN address (never a wildcard) for the duration of the run
        if host not in LOOPBACK and not (allow_lan and is_private_lan_host(host)):
            raise ValueError("the mock ingest binds loopback only (or one private LAN address with allow_lan), got %r" % (host,))
        self.run_dir = os.path.abspath(run_dir)
        self.bodies_dir = os.path.join(self.run_dir, "bodies")
        os.makedirs(self.bodies_dir, exist_ok=True)
        self.log_path = os.path.join(self.run_dir, "requests.jsonl")
        self.upload_status = upload_status
        self.issue_ok = issue_ok
        self.max_body = max_body
        self.records = []
        self.rules = []
        self.commands = []
        self.events = []
        self._seq = 0
        self._issues = 0
        self._lock = threading.Lock()
        self._httpd = ThreadingHTTPServer((host, port), _make_handler(self))
        self._thread = None

    @property
    def port(self):
        return self._httpd.server_address[1]

    def start(self):
        self._thread = threading.Thread(target=self._httpd.serve_forever, daemon=True)
        self._thread.start()
        return self

    def stop(self):
        self._httpd.shutdown()
        self._httpd.server_close()
        if self._thread:
            self._thread.join(timeout=5)

    # -- recording
    def record(self, method, raw_path, headers, body):
        split = urlsplit(raw_path)
        query = {k: (REDACTED if k.lower() in SECRET_QUERY else v) for k, v in parse_qsl(split.query, keep_blank_values=True)}
        with self._lock:
            self._seq += 1
            seq = self._seq
            path = redact_path(split.path)
            name = "%04d-%s-%s.bin" % (seq, method, re.sub(r"[^A-Za-z0-9._-]+", "_", path.strip("/"))[:80])
            with open(os.path.join(self.bodies_dir, name), "wb") as f:
                f.write(body)
            rec = {
                "seq": seq, "ts": time.time(), "method": method, "path": path, "query": query,
                "headers": {k: v for k, v in headers if k.lower() not in SECRET_HEADERS},
                "body_size": len(body), "body_sha256": hashlib.sha256(body).hexdigest(),
                "body_file": os.path.join("bodies", name),
            }
            self.records.append(rec)
            with open(self.log_path, "a") as f:
                f.write(json.dumps(rec) + "\n")
            return rec

    def query_records(self, q):
        with self._lock:
            out = list(self.records)
        if "method" in q:
            out = [r for r in out if r["method"] == q["method"].upper()]
        if "path" in q:
            out = [r for r in out if r["path"] == q["path"]]
        if "path_prefix" in q:
            out = [r for r in out if r["path"].startswith(q["path_prefix"])]
        if "since" in q:
            out = [r for r in out if r["seq"] > int(q["since"])]
        return out

    def summary(self):
        by = {}
        with self._lock:
            for r in self.records:
                k = r["method"] + " " + r["path"]
                by[k] = by.get(k, 0) + 1
            return {"total": len(self.records), "by_route": by}

    def reset(self):
        with self._lock:
            self.records.clear()
            self.rules.clear()
            self.commands.clear()
            self.events.clear()
            self._seq = 0
            for f in glob.glob(os.path.join(self.bodies_dir, "*")):
                os.remove(f)
            open(self.log_path, "w").close()

    def bundles(self):
        out, seen = [], set()
        for path in sorted(glob.glob(os.path.join(self.bodies_dir, "*-upload_*.bin"))):
            try:
                z = zipfile.ZipFile(path)
                entries = {i.filename: {"size": i.file_size, "sha256": hashlib.sha256(z.read(i)).hexdigest()} for i in z.infolist()}
                request = json.loads(z.read("request.json")) if "request.json" in entries else None
                manifest = json.loads(z.read("manifest.json")) if "manifest.json" in entries else None
            except Exception:
                continue
            key = json.dumps(entries, sort_keys=True)  # the SDK retries a refused upload: one bundle arrives several times
            if key in seen:
                continue
            seen.add(key)
            out.append({"file": os.path.basename(path), "entries": entries, "request": request, "manifest": manifest})
        return out

    # -- answers
    def add_rule(self, spec):
        status = spec.get("status", 200)
        if not isinstance(status, int) or not 100 <= status <= 599:
            raise ValueError("status")
        match = spec.get("match") or {}
        if not isinstance(match, dict):
            raise ValueError("match")
        times = spec.get("times")
        if times is not None and (not isinstance(times, int) or times < 1):
            raise ValueError("times")
        with self._lock:
            self.rules.append({"match": match, "status": status, "json": spec.get("json", {}), "times": times})

    def _rule_for(self, method, path):
        with self._lock:
            for rule in list(self.rules):
                m = rule["match"]
                if ("method" in m and m["method"].upper() != method) or ("path" in m and m["path"] != path) or \
                        ("path_prefix" in m and not path.startswith(m["path_prefix"])):
                    continue
                if rule["times"] is not None:
                    rule["times"] -= 1
                    if rule["times"] <= 0:
                        self.rules.remove(rule)
                return rule
        return None

    def builtin_answer(self, method, path, host):
        if method == "POST" and path.endswith("/v2/issues"):
            if not self.issue_ok:
                return 503, {}
            with self._lock:
                self._issues += 1
                n = self._issues
            return 200, {"ok": True, "result": {"endpoint": "http://%s/upload/%d" % (host, n), "issue_id": "issue-%d" % n, "recording_id": "rec-%d" % n}}
        if method == "POST" and path.endswith("/v2/sessions"):
            return 200, {"ok": True, "result": {"access_token": "mock-access-token"}}
        if method in ("PUT", "POST") and path.startswith("/upload/"):
            return self.upload_status, {}
        return 200, {}

    def answer(self, method, path, host):
        rule = self._rule_for(method, path)
        if rule:
            return rule["status"], rule["json"]
        return self.builtin_answer(method, path, host)


def _make_handler(srv):
    class H(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def _read_body(self):
            if (self.headers.get("transfer-encoding") or "").lower() == "chunked":
                body = b""
                while True:
                    size = int(self.rfile.readline().split(b";")[0].strip() or b"0", 16)
                    if size == 0:
                        self.rfile.readline()
                        return body
                    if len(body) + size > srv.max_body:
                        return None
                    body += self.rfile.read(size)
                    self.rfile.readline()
            n = int(self.headers.get("content-length") or 0)
            if n > srv.max_body:
                return None
            return self.rfile.read(n) if n else b""

        def _send(self, status, payload, ctype="application/json", close=False):
            data = payload if isinstance(payload, bytes) else json.dumps(payload).encode()
            if status == 204:
                data = b""
            self.send_response(status)
            self.send_header("content-type", ctype)
            self.send_header("content-length", str(len(data)))
            if close:
                self.send_header("connection", "close")
                self.close_connection = True
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(data)

        def _do(self):
            body = self._read_body()
            if body is None:
                return self._send(413, b"", close=True)
            split = urlsplit(self.path)
            path, q = split.path, dict(parse_qsl(split.query, keep_blank_values=True))
            if path.startswith("/__"):
                return self._control(path, q, body)
            srv.record(self.command, self.path, self.headers.items(), body)
            status, out = srv.answer(self.command, redact_path(path), self.headers.get("host") or "127.0.0.1:%d" % srv.port)
            self._send(status, out)

        def _control(self, path, q, body):
            m = self.command
            if path == "/__health":
                return self._send(200, {"ok": True})
            if path == "/__requests" and m == "GET":
                try:
                    return self._send(200, srv.query_records(q))
                except ValueError:
                    return self._send(400, {"error": "bad query"})
            if path == "/__summary" and m == "GET":
                return self._send(200, srv.summary())
            if path == "/__bundles" and m == "GET":
                return self._send(200, srv.bundles())
            if path == "/__mode" and m == "POST":
                if "upload" in q:
                    srv.upload_status = int(q["upload"])
                if "issue" in q:
                    srv.issue_ok = q["issue"] == "1"
                return self._send(200, {})
            if path == "/__respond" and m == "POST":
                try:
                    spec = json.loads(body)
                    if not isinstance(spec, dict):
                        raise ValueError("spec")
                    srv.add_rule(spec)
                except ValueError:  # JSONDecodeError is a ValueError
                    return self._send(400, {"error": "bad rule"})
                return self._send(200, {})
            if path == "/__reset" and m == "POST":
                srv.reset()
                return self._send(200, {})
            if path == "/__cmd" and m == "POST":
                srv.commands.append(body.decode())
                return self._send(200, {})
            if path == "/__cmd" and m == "GET":
                return self._send(200, srv.commands.pop(0).encode(), "text/plain") if srv.commands else self._send(204, b"")
            if path == "/__event" and m == "POST":
                srv.events.append(body.decode())
                return self._send(200, {})
            if path == "/__events" and m == "GET":
                return self._send(200, [json.loads(e) if e.startswith("{") else e for e in srv.events])
            return self._send(404, {"error": "unknown control endpoint"})

        do_GET = do_POST = do_PUT = do_DELETE = do_HEAD = do_PATCH = _do

        def log_message(self, *a):
            pass

    return H


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    lan = os.environ.get("BUGSEE_MOCK_LAN_HOST")  # physical iPhone runs: the one private address to bind, for this process only
    srv = MockIngest(run_dir=argv[2], host=lan or "127.0.0.1", allow_lan=bool(lan), port=int(argv[1]), upload_status=int(os.environ.get("UPLOAD_STATUS", "503")),
                     issue_ok=os.environ.get("ISSUE_OK", "1") == "1")
    print("mock ingest on %s:%d, run dir %s" % (lan or "127.0.0.1", srv.port, srv.run_dir), flush=True)
    try:
        srv._httpd.serve_forever()
    except KeyboardInterrupt:
        pass
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
