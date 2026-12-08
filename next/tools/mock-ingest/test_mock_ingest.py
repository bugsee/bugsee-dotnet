"""Unit tests for mock_ingest.py (stdlib unittest). Run: python3 -m unittest discover -s next/tools/mock-ingest -v"""
import hashlib, http.client, io, json, os, tempfile, unittest, zipfile
import urllib.error, urllib.request

import mock_ingest


def call(srv, method, path, body=None, headers=None):
    req = urllib.request.Request(f"http://127.0.0.1:{srv.port}{path}", data=body, method=method, headers=headers or {})
    try:
        with urllib.request.urlopen(req, timeout=5) as r:
            return r.status, r.read(), r.headers
    except urllib.error.HTTPError as e:
        return e.code, e.read(), e.headers


def jget(srv, path):
    s, b, _ = call(srv, "GET", path)
    assert s == 200, (s, b)
    return json.loads(b)


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.srv = mock_ingest.MockIngest(run_dir=self.tmp.name)
        self.srv.start()

    def tearDown(self):
        self.srv.stop()
        self.tmp.cleanup()


class Recording(Base):
    def test_records_path_method_and_body_size(self):
        call(self.srv, "POST", "/v2/ping", b"hello")
        recs = jget(self.srv, "/__requests")
        self.assertEqual(len(recs), 1)
        r = recs[0]
        self.assertEqual((r["method"], r["path"], r["body_size"], r["seq"]), ("POST", "/v2/ping", 5, 1))
        self.assertEqual(r["body_sha256"], hashlib.sha256(b"hello").hexdigest())

    def test_body_saved_under_run_dir(self):
        call(self.srv, "PUT", "/upload/1", b"\x00\x01\x02")
        r = jget(self.srv, "/__requests")[0]
        full = os.path.join(self.tmp.name, r["body_file"])
        self.assertTrue(os.path.realpath(full).startswith(os.path.realpath(self.tmp.name) + os.sep))
        with open(full, "rb") as f:
            self.assertEqual(f.read(), b"\x00\x01\x02")

    def test_secret_headers_and_query_values_are_redacted(self):
        call(self.srv, "POST", "/v2/issues?app_token=SECRET-TOKEN&x=1", b"{}",
             {"Authorization": "Bearer abc", "X-Api-Key": "k", "Cookie": "c=1", "User-Agent": "ua"})
        r = jget(self.srv, "/__requests")[0]
        lowered = {k.lower() for k in r["headers"]}
        self.assertNotIn("authorization", lowered)
        self.assertNotIn("x-api-key", lowered)
        self.assertNotIn("cookie", lowered)
        self.assertEqual(r["headers"]["User-Agent"], "ua")
        self.assertEqual(r["query"]["app_token"], "<redacted>")
        self.assertEqual(r["query"]["x"], "1")
        self.assertNotIn("SECRET-TOKEN", json.dumps(r))
        with open(os.path.join(self.tmp.name, "requests.jsonl")) as f:
            self.assertNotIn("SECRET-TOKEN", f.read())

    def test_token_in_path_is_redacted(self):
        call(self.srv, "POST", "/v2/apps/00000000-0000-0000-0000-000000000000/sessions", b"x")
        r = jget(self.srv, "/__requests")[0]
        self.assertEqual(r["path"], "/v2/apps/<token>/sessions")

    def test_chunked_body_is_decoded(self):
        c = http.client.HTTPConnection("127.0.0.1", self.srv.port, timeout=5)
        c.request("POST", "/v2/x", body=iter([b"abc", b"defg"]), headers={"Transfer-Encoding": "chunked"}, encode_chunked=True)
        c.getresponse().read()
        self.assertEqual(jget(self.srv, "/__requests")[0]["body_size"], 7)

    def test_control_endpoints_are_not_recorded(self):
        call(self.srv, "GET", "/__health")
        call(self.srv, "POST", "/__mode?upload=200")
        self.assertEqual(jget(self.srv, "/__requests"), [])

    def test_query_filters(self):
        call(self.srv, "POST", "/v2/issues", b"{}")
        call(self.srv, "PUT", "/upload/1", b"z")
        call(self.srv, "GET", "/v2/ping")
        self.assertEqual(len(jget(self.srv, "/__requests?method=PUT")), 1)
        self.assertEqual(len(jget(self.srv, "/__requests?path_prefix=/v2/")), 2)
        self.assertEqual(len(jget(self.srv, "/__requests?path=/v2/ping")), 1)
        self.assertEqual([r["seq"] for r in jget(self.srv, "/__requests?since=1")], [2, 3])

    def test_summary_counts_by_method_and_path(self):
        call(self.srv, "POST", "/v2/issues", b"{}")
        call(self.srv, "POST", "/v2/issues", b"{}")
        s = jget(self.srv, "/__summary")
        self.assertEqual(s["total"], 2)
        self.assertEqual(s["by_route"]["POST /v2/issues"], 2)

    def test_reset_forgets_records_and_bodies(self):
        call(self.srv, "PUT", "/upload/1", b"z")
        call(self.srv, "POST", "/__reset")
        self.assertEqual(jget(self.srv, "/__requests"), [])
        self.assertEqual(os.listdir(os.path.join(self.tmp.name, "bodies")), [])
        call(self.srv, "GET", "/x")
        self.assertEqual(jget(self.srv, "/__requests")[0]["seq"], 1)


class Responses(Base):
    def test_default_answer_is_200_empty_json(self):
        s, b, _ = call(self.srv, "GET", "/anything")
        self.assertEqual((s, json.loads(b)), (200, {}))

    def test_issue_post_answers_upload_url_back_to_itself(self):
        s, b, _ = call(self.srv, "POST", "/v2/issues?app_token=t", b"{}")
        self.assertEqual(s, 200)
        self.assertIs(json.loads(b)["ok"], True)
        res = json.loads(b)["result"]
        self.assertTrue(res["endpoint"].startswith(f"http://127.0.0.1:{self.srv.port}/upload/"))
        self.assertTrue(res["issue_id"] and res["recording_id"])

    def test_session_post_answers_an_access_token(self):
        # The Android SDK 7.6.1 reads result.access_token from the /v2/sessions answer (found in the SDK's own code); without it
        # it retries the session and never posts an issue.
        s, b, _ = call(self.srv, "POST", "/v2/sessions", b"{}")
        self.assertEqual(s, 200)
        body = json.loads(b)
        self.assertIs(body["ok"], True)  # the SDK reads getBoolean("ok") first (javap of communication/d.class)
        self.assertTrue(body["result"]["access_token"])

    def test_upload_answers_503_by_default_and_mode_changes_it(self):
        self.assertEqual(call(self.srv, "PUT", "/upload/1", b"z")[0], 503)
        call(self.srv, "POST", "/__mode?upload=200")
        self.assertEqual(call(self.srv, "PUT", "/upload/2", b"z")[0], 200)

    def test_mode_issue_off_answers_503(self):
        call(self.srv, "POST", "/__mode?issue=0")
        self.assertEqual(call(self.srv, "POST", "/v2/issues", b"{}")[0], 503)

    def test_configured_rule_overrides_and_expires(self):
        rule = {"match": {"method": "POST", "path_prefix": "/v2/ping"}, "status": 418, "json": {"a": 1}, "times": 2}
        s, _, _ = call(self.srv, "POST", "/__respond", json.dumps(rule).encode())
        self.assertEqual(s, 200)
        got = [call(self.srv, "POST", "/v2/ping", b"")[0] for _ in range(3)]
        self.assertEqual(got, [418, 418, 200])
        s, b, _ = call(self.srv, "POST", "/__respond", json.dumps({**rule, "times": 1}).encode())
        self.assertEqual(json.loads(call(self.srv, "POST", "/v2/ping", b"")[1]), {"a": 1})

    def test_bad_rule_is_400(self):
        self.assertEqual(call(self.srv, "POST", "/__respond", b"not json")[0], 400)
        self.assertEqual(call(self.srv, "POST", "/__respond", b'{"status": 99}')[0], 400)


class Bundles(Base):
    def test_stored_upload_bundle_is_listed_with_request_json(self):
        buf = io.BytesIO()
        with zipfile.ZipFile(buf, "w") as z:
            z.writestr("request.json", json.dumps({"summary": "nonce-1"}))
            z.writestr("a.txt", "abc")
        call(self.srv, "PUT", "/upload/1", buf.getvalue())
        b = jget(self.srv, "/__bundles")
        self.assertEqual(len(b), 1)
        self.assertEqual(b[0]["request"], {"summary": "nonce-1"})
        self.assertEqual(b[0]["entries"]["a.txt"]["size"], 3)

    def test_non_zip_upload_is_skipped(self):
        call(self.srv, "PUT", "/upload/1", b"not a zip")
        self.assertEqual(jget(self.srv, "/__bundles"), [])


class Safety(unittest.TestCase):
    def test_refuses_non_loopback_bind(self):
        with tempfile.TemporaryDirectory() as d:
            for host in ("0.0.0.0", "192.168.1.5", "", "::"):
                with self.assertRaises(ValueError):
                    mock_ingest.MockIngest(run_dir=d, host=host)

    def test_lan_bind_needs_the_explicit_opt_in_and_one_private_address(self):
        # physical iPhone runs: the mock binds one private LAN address for the run, never a wildcard, never a public or named host
        with tempfile.TemporaryDirectory() as d:
            for host in ("0.0.0.0", "8.8.8.8", "", "::", "example.com", "169.254.0.0", "192.168.1.5"):
                with self.subTest(host=host), self.assertRaises(ValueError):
                    mock_ingest.MockIngest(run_dir=d, host=host, allow_lan=host == "0.0.0.0" or host == "8.8.8.8" or host == "example.com" or host == "" or host == "::")
            with self.assertRaises(ValueError):
                mock_ingest.MockIngest(run_dir=d, host="192.168.1.5")

    def test_lan_bind_accepts_a_private_address_of_this_machine(self):
        with tempfile.TemporaryDirectory() as d:
            assert mock_ingest.is_private_lan_host("10.1.2.3") and mock_ingest.is_private_lan_host("192.168.0.9") and mock_ingest.is_private_lan_host("172.16.5.5")
            self.assertFalse(mock_ingest.is_private_lan_host("127.0.0.1"))
            self.assertFalse(mock_ingest.is_private_lan_host("0.0.0.0"))
            self.assertFalse(mock_ingest.is_private_lan_host("172.32.0.1"))

    def test_oversized_body_is_413(self):
        with tempfile.TemporaryDirectory() as d:
            s = mock_ingest.MockIngest(run_dir=d, max_body=10)
            s.start()
            try:
                self.assertEqual(call(s, "POST", "/x", b"x" * 11)[0], 413)
            finally:
                s.stop()


if __name__ == "__main__":
    unittest.main()
