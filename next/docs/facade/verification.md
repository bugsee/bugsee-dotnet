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

VERIFIED by observation outside the app: the app launched, the native SDK version string is 7.1.0, and `POST /v2/sessions` and one `POST /v2/issues` (type bug, summary = nonce, labels, source `xamarin_dyn_objc_msgSend`) reached the mock ingest.
NOT VERIFIED (app only reports its own API results): the literal `true` the sample posted for event, trace, log, attribute, handled exception, create report and upload. Those are the return values of the facade calls as the app saw them; nothing in the mock or in a bundle confirms the content arrived (no iOS bundle is PUT, see below).
Not verified / differences: `Bugsee.AddBreadcrumb` returned **false** on iOS (cause not investigated); no bundle was PUT to the mock (iOS hands the upload to a background session; the Flutter harness saw the same), so no bundle-content assertion ran on iOS; the SDK logs "logged exceptions are not filed on the simulator or Mac Catalyst" (expected, plan 5.4) and a keychain error -34018 on the unsigned simulator app.
Crash, secure, vh scenarios were not run on iOS (crash filing needs a physical iPhone, out of scope). The Smoke assertion over this run reports FAIL on `steps.breadcrumb`, `bundle.bug-present`, `exception.handled-carrier`, all explained above.

### iOS simulator iPhone 16 Pro Max (iOS 18.4, UDID 69908B13), native SDK 7.1.0, Xcode 27.1: PARTLY verified (runs `ios18.4-*`, `ios18.4-secure-native`, `ios18.4-vh2` in `scripts-v-i/`)

Build: `dotnet build -f net8.0-ios -p:RuntimeIdentifier=iossimulator-arm64` succeeded with 0 warnings and 0 errors, no `ValidateXcodeVersion` override (`logs/build-ios.log`). So the iOS binding and glue link at app level (never tested before this branch); the app launches. The output is re-signed ad hoc by `run_ios.py` (`codesign -dvv`: `flags=0x2(adhoc)`).
- smoke, vh, secure, crash-managed-null each: `Launched`, native 7.1.0, mock got `POST /v2/sessions`; smoke/vh/secure also one `POST /v2/issues` (summary = nonce): VERIFIED (seen at the mock). The scenario step results the app posted (true except `breadcrumb`, false) and crash-managed-null "caught NRE and divide-by-zero, process survived": app-reported, NOT VERIFIED beyond the absence of any issue at the mock (a missing issue is also what an iOS simulator does for any crash, so it does not show the gate or the capture behaved).
- The bug bundle is not PUT to the mock (background session). It was read from the app container instead (`Library/Caches/com.bugsee.data/capture/bundles/*.bundle.zip`: request.json, .mov, screenshot_0.jpg); the iOS bundle has no events/traces/view-hierarchy files, so the Android content assertions do not apply.
- Ground truth, secure: with only `BugseeSecure.IsSecure` set, the bundle screenshot shows the magenta entry and `SECRET-TEXT-123` UNMASKED (`ios18.4-secure/`, `secure-bundle-screenshot.jpg`). The attached property only marks the managed tree; `BugseeSecureView` (K3) is deferred, so no native `AddSecureView` call is made (DEFECT for P6, below). With the sample calling `BugseeSecureViews.AddSecureView(platformView)` the same screenshot has the entry as a solid black rectangle (`secure-native-bundle/screenshot_0.jpg`) and the native tree node has `bugsee_protected_view: true`. The native call works; the facade link is missing.
- Provenance of the `AddSecureView` workaround (correction): the sample's call `BugseeSecureViews.AddSecureView(platformView)` was added in commit `5cd5153` (`samples/Bugsee.Sample.Maui/App.cs` and `Scenarios.cs`), not in `9c9fd28`. `9c9fd28` has "sample applies native AddSecureView on iOS" in its subject but changed only this file (9 lines of documentation); an earlier version of this document and that subject wrongly suggested otherwise. The workaround is test scaffolding only (it hides the K3 gap, it is not the facade's behaviour); the iOS UI chain (b) removes it, and `App.cs` is not touched here.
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
2. `logs.filter-redacts-api` (P4): a filter installed with SetLogFilter is not called for lines written by Bugsee.Log (it sees the trace and console lines); `SECRET-LOG-api-*` reaches the bundle unredacted.
3. `logs.trace-once` (P4): a Trace.WriteLine line is recorded twice (source 98 and a logcat-sourced copy with tag); the filter also sees it twice.
4. `network.dead-port-once` (P4, open question 2): one HttpClient call through BugseeHttpMessageHandler is captured twice (mechanism `dotnet` and `URLConnection` from AndroidMessageHandler). The app's own evidence POSTs are captured too.
5. (RESOLVED as a contract correction, see "Review follow-up" below) `status.before-launch` / `status.transitions` (P2): on a fresh process `Bugsee.Status` before the first launch is `Stopped` and the first `StatusChanged` is Stopped>Launching, not NotLaunched (the native status seed is adopted; public doc says NotLaunched before launch).
6. (Wired, still inert, see "Review follow-up" below) P7 gate status: with the default crash mask (`CrashSignals` unset) a real native SIGSEGV is NOT reported (`p7a/segv-default*`: process died, relaunch uploads no crash issue), while the managed NRE does not create a crash. The gate that should restore real SEGV capture is not active in this build. With CrashSignals=All the SIGSEGV is captured but a managed NRE would then be a false crash on runtimes that route it through the signal handler (here it was not: the NRE run with All filed nothing).
2. `logs.filter-redacts-api` (P4, FIXED, see the fix pass below): a filter installed with SetLogFilter is not called for lines written by Bugsee.Log (it sees the trace and console lines); `SECRET-LOG-api-*` reaches the bundle unredacted.
3. `logs.trace-once` (P4, FIXED): a Trace.WriteLine line is recorded twice (source 98 and a logcat-sourced copy with tag); the filter also sees it twice.
4. `network.dead-port-once` (P4, open question 2, FIXED on Android): one HttpClient call through BugseeHttpMessageHandler is captured twice (mechanism `dotnet` and `URLConnection` from AndroidMessageHandler). The app's own evidence POSTs are captured too.
5. `status.before-launch` / `status.transitions` (P2): on a fresh process `Bugsee.Status` before the first launch is `Stopped` and the first `StatusChanged` is Stopped>Launching, not NotLaunched (the native status seed is adopted; public doc says NotLaunched before launch).
6. P7 gate status: with the default crash mask (`CrashSignals` unset) a real native SIGSEGV is NOT reported (`p7a/segv-default*`: process died, relaunch uploads no crash issue), while the managed NRE does not create a crash. The gate that should restore real SEGV capture is not active in this build. With CrashSignals=All the SIGSEGV is captured but a managed NRE would then be a false crash on runtimes that route it through the signal handler (here it was not: the NRE run with All filed nothing).

Not done: older AVDs Pixel_3a, Pixel_XL, Nexus_5X, limiter (16 KB) images; video frame privacy; unhandled-exception-on-UI-thread and unobserved-task scenarios; HttpClient AndroidMessageHandler default decision.


## Fix pass B: privacy and UI defects (2026-12-01)

Evidence (scratch): `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/fixb/` : `ios-secure/`, `ios-vh2/`, `ios-smoke2/`, `and-secure/`, build logs. Every device call went through the guards (iOS: simulator 69908B13 only; Android: emulator-5560, Pixel_4 API 29, shut down afterwards; the physical phone was not touched). Each fix was test-first (red then green commits).

1. **BugseeSecure.IsSecure now reaches the native secure-view call (iOS and Android). VERIFIED on both.** Cause: the attached property only marked the managed tree; nothing called `AddSecureView` on either platform (the iOS sample hid this with an `#if IOS` workaround, now removed). Fix: `Bugsee.Maui/Internal/SecureViewBinding` (property-changed hook) registers the native view (`MauiHandles.Read`, container first) on `HandlerChanged`, moves it on handler replacement, removes it when the mark is cleared or the handler disconnects (`HandlerChanging`); the sink is `BugseeSecureViews.AddSecureView/RemoveSecureView` of the platform, a seam in tests (9 host tests). iOS 18.4 simulator, secure scenario, no workaround: the entry is a solid black rectangle in the bundle screenshot (`ios-secure/bundle/screenshot_0.jpg`). Android API 29 emulator, secure scenario: `secure_pixels.py` gives ground truth 98825 magenta pixels, **report 0** (before the fix 19677 on this API level, 14669 on API 33); `and-secure/report-screenshot.png` shows the entry black. Android API 33 was not re-run (the other Pixel_7_Pro emulator was in use); video frames not decoded (NOT VERIFIED).
2. **Android unmasked entry: same cause as 1** (the attached property never reached `Bugsee.AddSecureView`), fixed by the same change.
3. **iOS managed MAUI tree now reaches the capture data. VERIFIED on the iOS 18.4 simulator.** The router was not the problem: the SDK does send `requestData("vh")`, `IosDataRequestRouter` does answer from the slot, `ManagedTreeSource` runs on main with the provider (temporary diagnostics on device). The walk then returned null: `IosGeometryProbe` reported the top-level `UIWindow` as not attached (`UIView.Window` of a window is null), the assembler dropped every window and answered null. Fix: `ProbeAttachment.IsAttached` (a window is attached by being a window). After: a capture part in the app container holds `"framework":"maui"`, `"framework_version"`, a `secure:true` node, no `SECRET-TEXT-123` (`ios-vh2/vh-managed-capture.bgsfile`). Still NOT VERIFIED: that the bug bundle sent to the server carries it (the iOS bundle zip has no view-hierarchy file; the data sits in the capture parts).
4. **iOS AddBreadcrumb returned false: root cause found and fixed. VERIFIED on the simulator.** `IosNativeData.AddBreadcrumb` threw `InvalidCastException` at `(NSObject)crumb`: the factory's crumb is a `BGSBreadcrumbWrapper` protocol proxy, not an NSObject (the P1 retype to `IBGSBreadcrumb` fixed the class-throws bug but left this cast). Fix: `Runtime.GetNSObject(crumb.Handle)` for the KVC `message` set. Smoke on the simulator: the breadcrumb step is true (`AddBreadcrumb` returned true, no exception; `ios-smoke2` events). Delivery of the `smoke-breadcrumb` text into an SDK capture part or bundle is **NOT VERIFIED**: no capture part holding it was saved, and a grep of the simulator containers did not find it. The red test is a source-scan guard (the platform file cannot run on the host); the device run proves only that the call no longer throws. Fixes 1-3 are also pinned by source guards (`IosGeometryProbeSourceTests`, `PlatformSinkSourceTests`, `IosBreadcrumbSourceTests`).

Not done: Android API 33 re-run, video pixel privacy, the full Device.Smoke assertion run over these new directories (the secure result above is from `secure_pixels.py`, the same measurement `secure.pixels-hidden` uses).
## Review follow-up (chain c, 2026-12-01)

Evidence (scratch): `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/scripts-v-fixc/` (`facade/` run on Pixel_7_Pro API 33, `emulator-5556`, through the guard; the physical phone was not touched; the emulator was shut down afterwards; `facade-assert.log`).

- Status before first launch (finding 5): decided as by design, no behaviour change. `docs/facade/p2-lifecycle.md` specifies the one-time native seed, so `Stopped` is what Android reports on a fresh process. The public XML remark on `Bugsee.Status` and `BugseeStatus.NotLaunched` and the harness assertions `status.before-launch` (accepts `NotLaunched` or `Stopped`) and `status.transitions` (first change starts from the observed before-launch value) now state that contract. VERIFIED by re-run: the new `facade` run shows `status-before = Stopped`, changes `Stopped>Launching`, `Launching>Launched`, and both assertions PASS (`facade-assert.log`). The same run still fails `logs.filter-redacts-api`, `logs.trace-once` and `network.dead-port-once` (findings 2 to 4, owners P4/chain a; unchanged and not addressed here).
- P7 crash gate (finding 6): the two P2 calls are wired (`LaunchOptionsTranslator` resolves the gate and uses its mask only when the embedder gave none and the plan is Active; `LifecycleController` calls `AfterLaunch()` right after the native launch; unit tests in `CrashGateLaunchWiringTests`). The gate is still inert in this build: the default strategy is `Default`, `CrashGateEvidence.DeviceVerified` is false and `libbugseecrashgate.so` is not packaged. So the default mask stays ABRT|ILL|TRAP (+FPE on arm) and a real native SEGV is still NOT reported with default options. NOT VERIFIED on a device: "real SEGV reported and caught NRE not reported with the gate active" (needs packaging and the p7-crashgate.md section 9 matrix; not re-run). The Android SDK behaviour with default options was not re-run either, since the mask is unchanged.
- Evidence POSTs in captured bundles: not fixed here, scoping documented. The app's own evidence POSTs to the loopback mock are captured as `http` breadcrumbs/network events on Android (observation 3, finding 4). Capture exclusion of the endpoint host belongs to chain a (capture module). Until then, assertions over network events must be scoped to non-endpoint hosts or counted by URL; no test is added here because the behaviour under test (exclusion) is not implemented. On iOS the bundle content was not inspected for this.
- `next/Bugsee.Next.sln`: the harness commit `f782b28` added the `Bugsee.Device.Smoke` project to the solution. That edit of a shared file was made without prior sign-off; it is recorded here as an owner-approved change (approval given by the owner for this review round), so the solution builds and tests the harness unit tests by default.
- Provenance of the iOS secure-view workaround: see the correction in the iOS 18.4 section (`5cd5153`, not `9c9fd28`).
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

## Round 2: real devices (2026-12-03)

Devices (the only two allowed; every call went through `device_guard`, lock `dotnet-sdk` held for the runs; HONOR phone, iPhone XS, iPad and the Unity agent's apps were not touched):
Samsung SM-T725 (Android 11, arm64-v8a, wireless adb), native SDK 7.6.1 (build 95a968c019); iPhone 16 Pro (iPhone17,1), iOS 27.2.1 (24B156), native SDK 7.1.0, sample signed with the team wildcard development profile, bundle id `com.bugsee.sample.maui` (the sample's own).
Run directories (scratch): `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/dev/android/` (smoke, null) and `/Volumes/External2TB/tmp-claude/claude-501/-Volumes-External2TB-Projects-Bugsee-cross-dotnet/419ebe10-23ce-48f0-a598-cb595477306f/scratchpad/dev/ios/` (smoke, null-default, null, segv-default, segv, abrt, \*-relaunch, secure, vh, facade, crashlogs, build logs). Small durable copies: `docs/facade/evidence/r2-device/`.
Harness added test-first (red then green commits): the lock-aware allowlist in `device_guard.py` (`check_physical_adb_args`, `check_devicectl_args`, `check_lan_endpoint`, `require_allowed_android`; the two ids and the sample's package are one config block; any other serial, UDID, implicit target, a missing or foreign devlock, `reverse --remove-all`, `logcat -c` and any package other than the sample are refused), the `devicectl` launch builder, the mock's one-private-LAN-address bind (opt-in, never a wildcard) and the sample's private-LAN endpoint.
Not test-first (glue): `run_ios_device.py`, the `--physical` branch of `run_android.py`, the sample's iOS scene delegate.

### What stopped the run short (read this first)

1. **Samsung dropped off wireless adb mid-matrix and did not return** (about 40 minutes of polling `adb devices`). Runs done on it: smoke and null (crash-managed-null, CrashSignals All). The null relaunch timed out on `logcat -d` (the link was already dying) and everything after it was refused because the model check got an empty answer. The sample APK and nothing else was left installed, and the reverse rule vanished with the connection; the sample could NOT be uninstalled because the device is unreachable (no `adb connect` is allowed by the guard). Samsung: SEGV, ABRT, default-mask SEGV, relaunch uploads, secure, vh, facade were NOT run.
2. **The iPhone cannot reach the mock ingest.** There is no loopback tunnel to a physical iPhone; the mock was bound to the Mac's LAN address (192.168.31.104:8241, for the run only) and the app got the endpoint through the guard, but the mock received 0 requests in every run (the app was installed fresh, so iOS holds the Local Network permission prompt unanswered; nothing here can tap it). Consequence: no iOS mock-ingest records exist, and no iOS `POST /v2/issues` was observed. The SDK's own on-device store (the app container, copied with `devicectl device copy from`) and the console (`devicectl --console`, the sample echoes every evidence step as `BUGSEE-EVIDENCE`) were used instead.
3. iOS 27 refuses to run an app that does not adopt the UIScene lifecycle (the first launch trapped in `___UIApplicationEvaluateRuntimeIssueForNoSceneLifecycleAdoption`, `ios/crashlogs/`). The sample now declares a scene manifest and a `SceneDelegate : MauiUISceneDelegate` (MAUI 8's own configuration returns no delegate). This is sample scaffolding; it also means a MAUI 8 app built the template way would not start on iOS 27.

### VERIFIED on a device

- **Smoke, Samsung SM-T725 (real run):** `DeviceScenarioTests.Smoke` passes over the real run (all assertions of `SmokeAssertions`: launch, native 7.6.1, event, trace, log, breadcrumb, attribute, user id, label, handled exception carrier, bug bundle content, loopback-only requests). Mock: 1 session, 2 issues, uploads for both.
- **Smoke, iPhone 16 Pro:** the app runs on the device, native SDK 7.1.0, `Bugsee.Status` `NotLaunched` then `Launching` then `Launched`, `LaunchAsync` returns `Launched`, every step the app reports is true (event, trace, log, breadcrumb, attribute, handled exception, report create and upload; `AddBreadcrumb` is now true on a device). The SDK on the device wrote two bundles (`bug` with the nonce, `error` with the handled exception). Crash mask the SDK received: `com.bugsee.option.capture.crash-signals = 57` (= ABRT|ILL|FPE|TRAP, SEGV and BUS left out) with the default options, from the SDK's own internal log. Not the mock's data: the on-device store.
- **Managed NRE and divide-by-zero caught, no crash report, Samsung:** `caught-nre`, `caught-div0`, `survived` all true, the process stays alive, the mock sees only `POST /v2/sessions` (no issue). The relaunch part (no crash issue on the next start) was NOT run on the Samsung.
- **Managed NRE and divide-by-zero caught, no crash report, iPhone 16 Pro:** with the default options (explicit mask ABRT|ILL|TRAP|FPE) AND with `CrashSignals.All` (which adds SEGV and BUS, i.e. the Mach bad-access monitor): both caught, process alive after 30 s, the following relaunch (idle) shows no `crash` bundle in the SDK's store (only the earlier smoke `bug` and `error` bundles), no new `.ips` for the sample. Mach bad-access behaviour under the explicit mask: no crash report for a managed NRE. VERIFIED on the device store, not at the mock.
- **Native SIGSEGV, iPhone 16 Pro, CrashSignals.All:** the process died (`App terminated due to signal 11`), the next launch holds exactly one new `crash` bundle: `SIGSEGV`, `SEGV_MAPERR`, addr 8 (`ios-iphone16pro-segv-crash.json`). **Native SIGABRT:** the same with `SIGABRT` (`ios-iphone16pro-abrt-crash.json`). The relaunch upload (`POST /v2/issues` with the crash type) was NOT observed (item 2); only that the SDK captured and kept the crash on a physical device.
- **P7 default-mask question, iPhone 16 Pro:** with DEFAULT options a real native SEGV (`memset(8)`) is **not reported**: the process died with signal 11, the relaunch holds no crash bundle (`segv-default-relaunch`). That is the expected loss while the gate is inert (`DeviceVerified` false, nothing packaged); the caught managed NRE under the same default is not reported as a crash (above). Android default-mask SEGV: NOT run (Samsung lost).
- **Secure view blackout, iPhone 16 Pro:** the report bundle's screenshot (`ios-iphone16pro-secure-report-screenshot.jpg`) has 0 pixels of the entry's magenta (`secure_pixels` measure, tolerance 12) where the entry is, the entry region is solid black; the native tree node `secure-entry` has `bugsee_protected_view: true`; the string `SECRET-TEXT-123` is in no file of the bundle. Video frames not decoded.
- **View hierarchy, iPhone 16 Pro:** the `vh` bundle holds one `viewtree` event with the native tree and the managed MAUI tree (`framework: maui`, `framework_version`), no `SECRET-TEXT`, not truncated.
- **Startup hold, iPhone 16 Pro (indirect):** the app UI is visible and not black in the bundle screenshot after launch, and the lifecycle order in the facade run is `Launching`, `Launched`; the Android non-black screenshot check was NOT run on the Samsung.
- **Facade run, iPhone 16 Pro (app side):** `StatusChanged` NotLaunched>Launching>Launched, `BlackoutStarted`/`BlackoutEnded` with `IsBlackout` true during and false after, BeforeReportAssembled/AfterReportAssembled/BeforeReportUploaded/ReportUploadFailedWithFutureRetry (the mock is unreachable, so the failure event is real), a `network.json` in the bundle. Note for the owners: on iOS `Bugsee.Status` before launch is `NotLaunched` (Android: `Stopped`).

### Device.Smoke assertions over the real runs

Samsung: `BUGSEE_DEVICE_SMOKE=1 BUGSEE_DEVICE_RUNS=\<android dir\> dotnet test tests/Bugsee.Device.Smoke --filter DeviceScenarioTests.Smoke` passed. The other device tests (null, null-relaunch, segv*, abrt*, secure, vh, facade) were NOT run on the Samsung (runs missing). iPhone: the assertion library reads the mock's uploaded bundles, which an iPhone does not PUT even when reachable (background session, as on the simulator), so no Device.Smoke assertion ran over iOS evidence; the iPhone facts above were read by hand from the SDK container (script snippets in this session, not committed).

### NOT VERIFIED

- Everything that needs the Samsung after the loss: native SIGSEGV/SIGABRT crash and relaunch upload, default-mask SEGV loss, secure blackout, vh, startup hold screenshot, facade, and the Android relaunch for the caught NRE.
- Any iOS mock-ingest record (sessions, issues, `POST /v2/issues` with the crash type, attachment uploads): the Local Network permission blocked the iPhone. A re-run needs the permission accepted once on the phone (or a tunnel), then `run_ios_device.py` as written.
- The P7 gate with `DeviceVerified` true on either device (inert by design). "Real SEGV reported and caught NRE not reported with the gate active" stays NOT VERIFIED.
- iOS `crash` with the default mask for SIGABRT/ILL/TRAP (only SEGV and the All-mask crashes ran), video pixel privacy, network filter and log filter behaviour on iOS.
- The sample's Release/AOT build on a device (Debug only), other iOS versions (27.2.1 only), other Android versions (11 only).
- Leftover: the sample app is still installed on the Samsung (device unreachable). The iPhone has the sample uninstalled.
