# Device verification harness (task H)

Owner: V. Evidence below was produced on 2026-12-01 on this Mac. A step is VERIFIED only where it names the run and the evidence directory.
Evidence directories (scratch, not committed): `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/scripts-v-harness/` (run-*, ios-smoke-*, logs/).

## Safety

A physical Android phone is attached to this machine and is never a target. `scripts/device/device_guard.py` is the single gate:
adb only with `-s emulator-NNNN` (even console port 5554..5584) as the first option; no `-d`/`-e`/missing `-s`; server and transport commands
(`kill-server`, `connect`, `devices`, ...) refused; `ANDROID_SERIAL` and adb server env vars are dropped; the physical serial is refused anywhere in the arguments;
simctl only for simulator UDIDs or `booted`, non-destructive subcommands (no erase/delete/create). The app only gets a loopback endpoint and the all-zero placeholder token
(`check_endpoint`, `check_token`; the sample also ignores a non-loopback `--endpoint`). Demonstrated: `adb_safe.py -s PHYSICAL0000TEST shell ls` and `adb_safe.py shell ls` both exit 2 with "refused".

## Components

| Path | What | Tests |
|---|---|---|
| `tools/mock-ingest/mock_ingest.py` | loopback-only mock ingest (stdlib). Records every request (path with token redacted, query secrets redacted, headers minus secrets, body size and sha256, body saved under `<run>/bodies/`). Answers `/v2/sessions` (`{"ok":true,"result":{"access_token"}}`, required by Android 7.6.1: found with javap in `communication/d.class`), `POST /v2/issues` (upload URL back to itself), `PUT /upload/*` (503 default: bundle retained), configurable rules (`POST /__respond`), `GET /__requests` (filters), `/__summary`, `/__bundles`, `/__events`, `/__reset`, `/__mode` | `python3 -m unittest discover -s tools/mock-ingest` (20) |
| `scripts/device/device_guard.py`, `adb_safe.py`, `simctl_safe.py`, `emulator_boot.py`, `scenario_cmd.py` | guard, wrappers, boot by AVD name, launch command builders | `python3 -m unittest discover -s scripts/device` (34) |
| `scripts/device/run_android.py`, `run_ios.py` | one scenario on an emulator / simulator, evidence into a run directory | by use (below) |
| `samples/Bugsee.Sample.Maui` | real MAUI app, `net8.0-android;net8.0-ios`, scenarios `smoke`, `crash-managed-null`, `crash-native` (SIGSEGV via native `memset(8)`, SIGABRT via `abort`), `secure` (BugseeSecure entry), `vh`, `idle` (relaunch: uploads retained bundles) | `LaunchConfig` tested in Device.Smoke |
| `tests/Bugsee.Device.Smoke` | assertion library over run directories + its unit tests (synthetic evidence, one broken fact per test, mutation-checked) + `[DeviceFact]` tests over real runs | `dotnet test tests/Bugsee.Device.Smoke` (56 pass, 6 skipped) |

TDD: red and green are separate commits for the mock ingest, the guard, the CLI wrappers, the scenario builders and the assertion library. Not test-first: `RunEvidence.Load` (loader written with the types, tested afterwards; one mutation check on the crash assertions was run), `run_android.py`, `run_ios.py`, `emulator_boot.py` (glue; their logic lives in the tested guard and builders), the sample app.

## Build (exact commands)

```bash
cd next; source scripts/env.sh              # .NET 8.0.428 + maui-android, maui-ios, android, ios workloads in ~/.dotnet-8; JDK 17
bash src/Bugsee.iOS.Bindings/scripts/fetch-native.sh && bash src/Bugsee.iOS.Bindings/scripts/build-glue.sh          # iOS only, once
bash src/Bugsee.Feedback.iOS.Bindings/scripts/fetch-feedback.sh && bash src/Bugsee.Feedback.iOS.Bindings/scripts/build-feedback.sh
dotnet build samples/Bugsee.Sample.Maui -f net8.0-android -c Debug                                       # OK, 0 warnings
dotnet build samples/Bugsee.Sample.Maui -f net8.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-arm64   # OK with Xcode 27.1, 0 warnings
```

The iOS app builds and links with Xcode 27.1 and the net8 iOS workload 18.0.8319 (no `ValidateXcodeVersion` override needed). The build output is linker-signed (0x20002):
`run_ios.py` re-signs it ad hoc before install. The sample needs `EmbedAssembliesIntoApk=true` (set in the csproj): without it a plain `adb install` aborts at start ("Fast Deployment").
The sample is not in the default solution build (no Build step) because it needs the maui workloads and the iOS native frameworks, which the default CI runner does not have.
`Bugsee.Device.Smoke` is in the solution and runs by default (unit tests only, plain net8.0, no runner needs); the device tests skip unless `BUGSEE_DEVICE_SMOKE=1`.

## Run

```bash
export ANDROID_HOME=$HOME/Library/Android/sdk
python3 scripts/device/emulator_boot.py Pixel_7_Pro --port 5556 --log <dir>          # prints emulator-5556
python3 scripts/device/run_android.py --serial emulator-5556 --scenario smoke --apk samples/Bugsee.Sample.Maui/bin/Debug/net8.0-android/com.bugsee.sample.maui-Signed.apk --run-dir <dir>/smoke
# crash scenarios: run the scenario, then `--scenario idle --no-clear` for the relaunch (retained bundles upload then); `--signal segv|abrt`
python3 scripts/device/run_ios.py --udid <simulator UDID> --scenario smoke --app samples/Bugsee.Sample.Maui/bin/Debug/net8.0-ios/iossimulator-arm64/Bugsee.Sample.Maui.app --run-dir <dir>
BUGSEE_DEVICE_SMOKE=1 BUGSEE_DEVICE_RUNS=<dir with smoke, vh, secure, null, null-relaunch, segv, segv-relaunch, abrt, abrt-relaunch> dotnet test tests/Bugsee.Device.Smoke
```

Scenario steering: Android intent extras (`--es scenario smoke --es endpoint http://127.0.0.1:8196 --es nonce ..`), iOS **environment variables** (`SIMCTL_CHILD_BUGSEE_SCENARIO` ...): the iOS runtime delivers
no launch arguments to `Main` (measured: argv holds only `monotouch`), so plan 5.3's "launch arguments" does not work on iOS. `adb reverse tcp:PORT tcp:PORT` makes the emulator reach the mock at 127.0.0.1; the simulator shares the host network.
`simctl io screenshot` cannot write to this external volume ("Operation not permitted"); `run_ios.py` shoots into a temp dir and copies.

## Results

### Android emulator Pixel_7_Pro (API 33, arm64), native SDK 7.6.1, emulator-5556: VERIFIED by running

All six `DeviceFact` tests pass over runs `run-smoke-6`, `run-vh-1`, `run-secure-1`, `run-null-1` + `run-null-2-relaunch`, `run-segv-1` + `run-segv-2-relaunch`, `run-abrt-1` + `run-abrt-2-relaunch`
(`logs/device-smoke-android.log`: Passed 62, Failed 0, Skipped 0).

- smoke: Launched, native 7.6.1, event, trace, log, breadcrumb, attribute, user identifier, label, summary (run nonce) all present in the uploaded bug bundle; `environment.sdk.wrapper.type == "dotnet"`; no `$$` keys in `sdk.options`; every request is to loopback.
  Handled exception: one `error` bundle, `crash.json` handled=true, carrier `com.bugsee.library.DotnetManagedException`, payload `System.InvalidOperationException` with a managed frame (mvid, method token, IL offset).
- crash-managed-null (CrashSignals = All): caught NRE and caught divide-by-zero, process survived, **no crash bundle and no crash issue on this run or the relaunch**.
- crash-native SIGSEGV (`memset` on address 8): process died; relaunch uploaded exactly one `crash` issue, `SIGSEGV`, `ndkCrash:true`, `handled:false`, "null pointer dereference", top frame `libc.so memset`.
- crash-native SIGABRT: same, `SIGABRT`, top frame `abort`.
- vh: bundle holds the native tree and the managed MAUI tree (`framework: maui`, 2 tree events); the secure entry has `secure:true` and no `automation_id`; no text content.
- secure: the secret text `SECRET-TEXT-123` is in no file of the bundle and `secure-entry` is not in the tree.

Observations from the real data (not assertion failures, for the owners):
1. The SDK writes a `traces.user` value again when it assembles a report: one `Bugsee.Trace` call gave 3 entries (same value) in both the error and the bug bundle. Plan 5.5 item 5 ("present with their values") holds; "exactly once" would not. The assertion accepts >= 1.
2. The first managed view tree after a cold start was `truncated: true` (walk_ms 41.2, secure run), the second (vh run, 5.6 ms) complete: the walk budget can truncate a first capture.
3. The app's own evidence POSTs to the endpoint host appear as `http` breadcrumbs (mechanism URLConnection), so the endpoint host is not excluded from capture on Android: a "no capture of own traffic" assertion would fail.
4. The wrapper context says `"runtime":"aot"` for a Debug build.
5. `Bugsee.Version.NativeSdkBuild` is `95a968c019` on Android, null on iOS.

### iOS simulator iPhone 16 Pro (iOS 18.5), native SDK 7.1.0: PARTLY verified (`ios-smoke-3`, `logs/device-smoke-ios.log`)

Launched, native 7.1.0, event/trace/log/attribute/handled exception/create report/upload returned true, `POST /v2/sessions` and one `POST /v2/issues` (type bug, summary = nonce, labels, source `xamarin_dyn_objc_msgSend`) reached the mock.
Not verified / differences: `Bugsee.AddBreadcrumb` returned **false** on iOS (cause not investigated); no bundle was PUT to the mock (iOS hands the upload to a background session; the Flutter harness saw the same), so no bundle-content assertion ran on iOS; the SDK logs "logged exceptions are not filed on the simulator or Mac Catalyst" (expected, plan 5.4) and a keychain error -34018 on the unsigned simulator app.
Crash, secure, vh scenarios were not run on iOS (crash filing needs a physical iPhone, out of scope). The Smoke assertion over this run reports FAIL on `steps.breadcrumb`, `bundle.bug-present`, `exception.handled-carrier`, all explained above.

### iOS simulator iPhone 16 Pro Max (iOS 18.4, UDID 69908B13), native SDK 7.1.0, Xcode 27.1: PARTLY verified (runs `ios18.4-*`, `ios18.4-secure-native`, `ios18.4-vh2` in `scripts-v-i/`)

Build: `dotnet build -f net8.0-ios -p:RuntimeIdentifier=iossimulator-arm64` succeeded with 0 warnings and 0 errors, no `ValidateXcodeVersion` override (`logs/build-ios.log`). So the iOS binding and glue link at app level (never tested before this branch); the app launches. The output is re-signed ad hoc by `run_ios.py` (`codesign -dvv`: `flags=0x2(adhoc)`).
- smoke, vh, secure, crash-managed-null each: `Launched`, native 7.1.0, mock got `POST /v2/sessions`; smoke/vh/secure also one `POST /v2/issues` (summary = nonce). Scenario steps true except `breadcrumb` (false, see below). crash-managed-null: caught NRE and divide-by-zero, process survived, no issue filed.
- The bug bundle is not PUT to the mock (background session). It was read from the app container instead (`Library/Caches/com.bugsee.data/capture/bundles/*.bundle.zip`: request.json, .mov, screenshot_0.jpg); the iOS bundle has no events/traces/view-hierarchy files, so the Android content assertions do not apply.
- Ground truth, secure: with only `BugseeSecure.IsSecure` set, the bundle screenshot shows the magenta entry and `SECRET-TEXT-123` UNMASKED (`ios18.4-secure/`, `secure-bundle-screenshot.jpg`). The attached property only marks the managed tree; `BugseeSecureView` (K3) is deferred, so no native `AddSecureView` call is made (DEFECT for P6, below). With the sample calling `BugseeSecureViews.AddSecureView(platformView)` the same screenshot has the entry as a solid black rectangle (`secure-native-bundle/screenshot_0.jpg`) and the native tree node has `bugsee_protected_view: true`. The native call works; the facade link is missing.
- vh: the native tree (`Microsoft_Maui_Platform_*`, `secure-entry` as accessibility id) is in the capture data; the managed MAUI tree (`framework`, `framework_version`) was NOT found in the container capture data after `CaptureViewHierarchy()` (0 hits). Not verified on iOS; cause not determined (whether the SDK sent a "vh" requestData and the router answered was not observed).
- Not verified: crash reports (the simulator cannot file native crashes, plan 5.4; the SDK logs "logged exceptions are not filed on the simulator"), handled-exception carrier in a bundle, breadcrumb (returns false, uninvestigated), video pixel privacy (screenshot only).

### Not done

- Plan 5.5 items 7 (pixel privacy on video and screenshot: the `.bgsfile` format is not decoded; only the text/identifier part of secure view is asserted), 2 (lifecycle event order: the sample does not record `LifecycleEvent`), 6 (HttpClient to a dead port, redaction), 4 (ILogger/console/trace-listener lines), 10 (negative before-launch calls), the second MAUI 10 build leg, 16 KB page images, older API levels.
- Staging leg with a real token: not attempted by design.


## Task A: Android emulator pass (2026-12-01)

Evidence (scratch): `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/scripts-v-android/` : `p7a/` (Pixel_7_Pro, API 33, emulator-5554), `p4/` (Pixel_4, API 29, emulator-5556), `device-smoke-android-5554.log`, `device-smoke-android-api29.log`. Every adb call went through the guard; the physical phone was not touched. New this pass: scenario `facade`, `FacadeAssertions`, `screenshot_check.py`, `secure_pixels.py`, `UiAssertions.SecurePixelsHidden`; the guard now accepts `ro.kernel.qemu=1` (API 29 images leave `ro.boot.qemu` empty).

VERIFIED on both AVDs (run, evidence above; 86 of 88 device-smoke tests pass on each, the 2 failures are the defects below):
- Launch status: `Launching` before `Launched` (lifecycle events and `StatusChanged`), `WaitUntilLaunchedAsync` true, native 7.6.1.
- Startup hold released: the app screenshot after launch is not black (non-black fraction 0.974, `screenshot_check.py`), buttons and entry visible (`p7a/smoke/screenshot.png`).
- Report lifecycle: BeforeReportAssembled, AfterReportAssembled, BeforeReportUploaded, ReportUploadFailedWithFutureRetry (503 mock), in order. BlackoutStarted/Ended and `IsBlackout` true/false.
- Managed NRE and divide-by-zero caught: no crash bundle, no crash issue on the run or the relaunch (CrashSignals All and default).
- Native SIGSEGV and SIGABRT with CrashSignals=All: one `crash` issue each on relaunch, `ndkCrash:true`.
- View hierarchy: native tree plus managed MAUI tree in the bundle, no text content.
- Attachment limits: handler offers 3 MiB, 3 MiB+1, 4 small, 1 more: results true,false,true,true,true,true,false; bundle holds exactly five `.attachment.bgsfile` of 10, 11, 12, 13 and 3145728 bytes.
- Network filter side: Authorization is `<redacted>` in the captured HttpClient request; log filter redacts captured console lines; console line once.

DEFECTS found (red on device, assertion named; not fixed, owners listed):
1. `secure.pixels-hidden` (P6/P3 privacy): the BugseeSecure entry (magenta, `SECRET-TEXT-123`) is fully visible in the screenshot inside the uploaded report (`p7a/secure/report-screenshot.png`, 14669 magenta pixels vs 170807 on screen; API 29: 19677). The text and identifier are absent from the view tree, the pixels are not blacked out. Video frames not decoded.
2. `logs.filter-redacts-api` (P4, FIXED, see the fix pass below): a filter installed with SetLogFilter is not called for lines written by Bugsee.Log (it sees the trace and console lines); `SECRET-LOG-api-*` reaches the bundle unredacted.
3. `logs.trace-once` (P4, FIXED): a Trace.WriteLine line is recorded twice (source 98 and a logcat-sourced copy with tag); the filter also sees it twice.
4. `network.dead-port-once` (P4, open question 2, FIXED on Android): one HttpClient call through BugseeHttpMessageHandler is captured twice (mechanism `dotnet` and `URLConnection` from AndroidMessageHandler). The app's own evidence POSTs are captured too.
5. `status.before-launch` / `status.transitions` (P2): on a fresh process `Bugsee.Status` before the first launch is `Stopped` and the first `StatusChanged` is Stopped>Launching, not NotLaunched (the native status seed is adopted; public doc says NotLaunched before launch).
6. P7 gate status: with the default crash mask (`CrashSignals` unset) a real native SIGSEGV is NOT reported (`p7a/segv-default*`: process died, relaunch uploads no crash issue), while the managed NRE does not create a crash. The gate that should restore real SEGV capture is not active in this build. With CrashSignals=All the SIGSEGV is captured but a managed NRE would then be a false crash on runtimes that route it through the signal handler (here it was not: the NRE run with All filed nothing).

Not done: older AVDs Pixel_3a, Pixel_XL, Nexus_5X, limiter (16 KB) images; video frame privacy; unhandled-exception-on-UI-thread and unobserved-task scenarios; HttpClient AndroidMessageHandler default decision.


## Task P4 capture defects: fix pass (2026-12-01)

Durable evidence is in the repo, `docs/facade/evidence/p4-fix-a/` (assertion lines with their detail strings for `r1`, `r2` and the final re-run, and the `vh` walk times). The raw run directories
(scratch, may be cleared): `.../scratchpad/scripts-v-fix-a/` (`r1/facade` before the redaction fix, `r2/facade` after, `vh-1`..`vh-3`) and `.../scratchpad/scripts-v-fix-a-2/` (final re-run, below). Device: a fresh Pixel_3a AVD (API 28, arm64) on emulator-5570 for r1/r2 and emulator-5572 for the re-run, each booted with `emulator_boot.py` and shut down afterwards; every adb call went through the guard; the physical phone was not touched. Strict TDD: each fix has a `red:` and a `green:` commit.

Build provenance: the `build-android.log` kept from the r1/r2 session is from 09:19, BEFORE the sanitizer commits (09:22-09:23), so it is NOT the build that produced the APK used for r2 and no claim is made that any retained log is that build. The APK for r2 was built from a tree between `c752b42` and `b741fb5` (r2 ran 09:23; its build log was not kept).
The final re-run below used a fresh `--no-incremental` build of the net8.0-android sample (0 warnings, 0 errors, APK 09:34:01) at the commit named in `evidence/p4-fix-a/README.md`.

VERIFIED on the emulator (scenario `facade`, `FacadeAssertions` over the uploaded bundle, `r2/facade`; assertion lines in `evidence/p4-fix-a/r2-assertions.txt`):
- `logs.filter-redacts-api` PASS (`leaked=0`): `Bugsee.Log` lines now pass the app's `SetLogFilter` filter (wrapper-side, because the Android SDK does not filter them).
- `logs.trace-once` PASS (`count=1`), `logs.kept-once`, `logs.console-once` PASS.
- `network.dead-port-once` PASS (`before events=1 mechanisms=dotnet`): the `URLConnection` copy is dropped.
- `network.harness-not-captured` PASS (new): the sample's evidence posts to the mock no longer appear (sample-level network filter; documented in `capture.md`).
- `network.authorization-redacted` PASS (`unredacted Authorization headers=0`).

FOUND and fixed during this pass (not in the earlier list): with the sample's network filter installed the first device run FAILED `network.authorization-redacted` (`unredacted Authorization headers=1`, `r1/facade`, `evidence/p4-fix-a/r1-assertions.txt`). On Android a native network filter replaces the SDK's built-in redaction.
This was latent for every app that calls `SetNetworkEventFilter`, and the dedupe filter would have removed redaction for every `HttpClient` user. The default sanitizer is now bound and called first in every Android network filter (re-run: PASS).

Still FAILING on the same run, not in this module: `status.before-launch` (`Stopped`) and `status.transitions` (`Stopped>Launching`), the P2 defect 5 above, unchanged.

NOT VERIFIED:
- iOS: none of the three fixes ran on iOS (`NativeFiltersExplicitLog` and `NativeCapturesHttpClientTraffic` keep their defaults there; whether the iOS SDK filters `Bugsee.Log` lines or records NSURLSession traffic twice is unmeasured).
- The dedupe composite filter without any user network filter was not run on a device on its own (same code path: the sanitizer wrapper and the echo check are shared; unit tests cover the echo table).
- A `TraceEvent` (structured) line whose logcat text differs from the message; `Debug.WriteLine`.
- Pixel_7_Pro / Pixel_4 re-runs (emulators in use by other sessions).

Android first managed view-hierarchy tree "truncated after cold start": investigated, NOT changed. The walk budget is 40 ms (`ViewTreeLimits.TimeBudgetMs`); the earlier truncated tree had `walk_ms` 41.2 (just over budget, the first walk pays JIT cost), the second 5.6.
Three fresh cold starts of scenario `vh` on API 28 (`vh-1`..`vh-3`, `evidence/p4-fix-a/vh-walk-ms.txt`): first walk 17.8, 16.6, 12.7 ms, second walk 1.4, 1.3, 1.5 ms, none truncated. So the first walk is 10x the warm one and the budget has 2 to 3x headroom on this emulator; a loaded host or a slow phone can still truncate the first capture.
A one-off larger first-walk budget would block the UI thread longer once and is a behaviour decision for the owner (P6), not a cheap safe fix; left as is, truncation is marked (`truncated: true`) in the tree.

### Review fixes after the P4 pass (2026-12-01)

Code changes (red and green commits): the HttpClient echo key is now canonical (scheme, host, port, escaped path) on both sides, so escapes, userinfo and the default sanitizer's query redaction no longer defeat it; the credit expiry and the Before-only stage check are test-pinned (mutation-checked: deleting the expiry loop fails 1 test, deleting the stage check fails 3);
the Trace echo drop is gated on `INativeCapture.NativeEchoesTraceToProcessLog` (Android only) and skipped for tagged lines.

Device re-run on the final code: Pixel_3a API 28, emulator-5572, scenario `facade`, `evidence/p4-fix-a/rerun-final-assertions.txt`. VERIFIED PASS: `logs.trace-once count=1`, `logs.filter-redacts-api leaked=0`, `network.dead-port-once before events=1 mechanisms=dotnet`, `network.harness-not-captured`, `network.authorization-redacted`, lifecycle, attachments.
Still FAIL: `status.before-launch` and `status.transitions` (P2 defect 5, unchanged, not in this module).
NOT VERIFIED on a device: an HttpClient URL with percent-escapes, userinfo or a secret query parameter (unit tests only; the sample's scenario only calls the plain dead-port URL); `Trace.WriteLine(message, category)` and `TraceEvent` (documented limitation, unit-tested that no credit is left); iOS for all three fixes (the trace gate keeps iOS unchanged: no native log filter is installed for trace lines).
