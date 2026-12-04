# P4 fix pass evidence (durable copy)

Assertion output of `FacadeAssertions` (`tests/Bugsee.Device.Smoke`) over real emulator runs of the sample scenario `facade`, copied from the session scratchpad, which may be cleared.

* `r1-assertions.txt`: before the default-sanitizer fix. `FAIL network.authorization-redacted: unredacted Authorization headers=1` is the redaction finding.
* `r2-assertions.txt`: after it (Pixel_3a API 28, emulator-5570).
* `rerun-final-assertions.txt`: re-run on the final code of this review pass (emulator-5572), commit ee8e090 plus the docs commit that follows it.
* `vh-walk-ms.txt`: first and second managed view-tree walk per cold start (`walk_ms`), three runs, none truncated.

Lines are truncated to 300 characters; the multi-line `blackout.state` detail is cut at its first line. No tokens or real endpoints: loopback mock only.
