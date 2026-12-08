# Playground: runtime verification

Scope: the MAUI app `samples/Bugsee.Playground.Maui` (Debug builds), native SDK Android 7.6.1 / iOS 7.1.0, driven against the loopback mock ingest
(`tools/mock-ingest/mock_ingest.py`). Evidence: `docs/playground/evidence/` (screenshots downscaled, mock request list). Device ids are not recorded.
Tokens used are made-up UUIDs; the endpoint was the mock (`http://10.0.2.2:<port>` from the Android emulator).

Markers: VERIFIED = observed in a run described here. NOT VERIFIED = not run, or run without a conclusive observation.

## Method

```
python3 scripts/device/emulator_boot.py Pixel_7_Pro --port <even console port> --log <dir>     # Android 13 arm64 emulator (a Pixel_4, API 29, was used for the Launch check)
python3 tools/mock-ingest/mock_ingest.py <port> <run dir>                                       # loopback; POST /__mode?upload=200 so uploads complete
dotnet build samples/Bugsee.Playground.Maui -f net8.0-android -c Debug                          # source scripts/env.sh first
python3 scripts/device/adb_safe.py -s emulator-NNNN install -r .../com.bugsee.playground.maui-Signed.apk   # every adb call through the guard
adb_safe.py -s emulator-NNNN exec-out screencap -p > shot.png                                   # screenshots; uiautomator dump to read texts and find buttons
dotnet build ... -f net8.0-ios -c Debug -p:RuntimeIdentifier=iossimulator-arm64                 # then ad hoc codesign of a copy, simctl install/launch via simctl_safe.py
```

The UI was driven with `adb input` (tap, text, swipe) from a script that finds buttons by label in the uiautomator dump. The default upload answer of the
mock is 503 (the SDK retries the same bundle with growing delays); with `upload=200` each report arrives once.

## Android emulator (Pixel_7_Pro, API 33)

| Check | Result |
|---|---|
| App starts and shows Setup first (no saved config) | VERIFIED (`android-setup-first.png`) |
| Invalid token text is rejected (red message, Launch stays disabled); a valid UUID is accepted | VERIFIED (`android-setup-invalid-token.png`) |
| Endpoint field accepts `http://10.0.2.2:<port>` | VERIFIED |
| Launch against the mock; Home shows `Status: Launched  IsLaunched: True`, native 7.6.1; mock got `POST /v2/sessions` | VERIFIED (`android-home-launched.png`, `android-mock-requests.txt`) |
| Home shows Stopped after a process restart (auto-launch is off by default) and Launch with saved config restores Launched | VERIFIED |
| Tab pages render: Capture, Reports, Data, Perf, Privacy, Errors (More menu holds Reports, Data, Perf) | VERIFIED (`android-*-tab.png`) |
| Shared `ActionButton` runs the call and logs `-> value` / `!! Type: message` in the result log; destructive actions ask first (Cancel / Run) | VERIFIED (`android-confirm-dialog.png`) |
| Capture: log levels, tagged log, console, trace, ILogger, secret line, HttpClient scenario burst (`get=200, post-json=200 ...`), synthetic network event, WebSocket echo (`"pg-ws"`), filters set and clear | VERIFIED as results in the app log (no `!!` apart from the next row) |
| Capture, native-stack request: `UnknownHostException` for the offline demo host, logged as `!!` | VERIFIED; matches the Expect line ("the row ends as Error") |
| Content of a report in the mock after Capture actions (log lines, network rows) | NOT VERIFIED: the SDK keeps a rolling 60 s window and the scripted taps take longer than that, so the pg-* log lines were outside the uploaded window |
| Data: user identifier, attributes (valid, empty name, NaN), get attribute, get all, breadcrumbs, event, trace; uploaded report carries `email: pg-user`, attributes `pg_int=42, pg_bool=true, pg_string=hello` in the manifest and the user trace `pg-trace=42` | VERIFIED in the bundle PUT to the mock |
| Reports: Upload report from fields (summary and description typed in the page) arrives as `type: bug` with that summary and description, with video, screenshot, view tree, breadcrumbs, log, performance and input files | VERIFIED |
| Errors: LogException (x2), LogUnhandledException (type `crash`, severity 5), Assert(false) arrive as reports (`error`, `error`, `crash`, `error`); Assert(true) and the caught-null control add none; Notify arrives at `POST /v2/notifications` with title, body, severity Low, user and attributes | VERIFIED |
| Perf: fake checkout logs `Ok after 1214 ms`, failing checkout `Error after 352 ms` | VERIFIED in the app log; NOT VERIFIED that spans reach the mock (performance sample rate is 0.01 by default and no span payload was seen) |
| Privacy: blackout start / query / end, secure rect add (`16,38 379x70` in dp) / list (count 1) / clear, IsSecure toggle on the card entry, secure native entry, secure WebView, capture view hierarchy: all return without error | VERIFIED as call results |
| Privacy: that video frames are actually black or masked | NOT VERIFIED (no video frames decoded in this pass) |
| Crash: unhandled managed crash kills the app; after relaunch and Launch with saved config a `crash` report (severity 5) with `crash.json` containing `pg-managed-crash` / `InvalidOperationException` is PUT to the mock | VERIFIED |
| Crash: native ABRT; the relaunch uploads a `crash` report whose `crash.json` has signal `SIGABRT` | VERIFIED |
| Hang: 6 s main-thread hang produced two `error` reports whose `crash.json` mentions a hang | VERIFIED (type and text only, not inspected further) |
| Crash: SEGV, background-thread crash | NOT VERIFIED (not run; SEGV is outside the default crash mask by design) |
| Scan QR (ZXing, old) | superseded: the ZXing scanner was removed, see "QR scanner and labels/severity" below |
| Paste button reads the clipboard | NOT VERIFIED (no clipboard injection); typing a token by hand is VERIFIED |
| Reports tab: dialog actions, appearance, feedback, handler presets, attachments, CreateReport, view-hierarchy provider actions, Stop and the after-Stop demo | NOT VERIFIED (not exercised one by one; only Upload report from fields) |

## Android emulator (Pixel_4, API 29): the Launch check

The shop pass reported that Launch disabled itself and returned to Setup without a message, with a mock at `http://10.0.2.2:8196`. Reproduction attempts:

- First launch and a relaunch from Home against `http://10.0.2.2:8197` on API 29 and on API 33: Launch reached the mock (`POST /v2/sessions`) and Home showed Launched. VERIFIED. Cleartext http to 10.0.2.2 works: the manifest sets `usesCleartextTraffic="true"`. That cause is ruled out.
- Relaunch with a raw custom option row (`bad_key_x` = `x`) on API 29: the Launch button stayed disabled for more than a minute, with no mock traffic and no message, and Home showed Launched afterwards. Not repeated on the second try (Home appeared within 3 s). The cause of the long disabled period is NOT isolated.
- Real defect found and fixed: the error banner of Setup sat at the top of a long scrolling page while the Launch button is at the bottom, so any launch error (an exception or a result other than Launched or Deferred) was set but not on screen. The banner is now right above the Launch button and the page scrolls to it; the button reads "Launching..." while the call runs. NOT VERIFIED on a device: no failing launch could be provoked to see the banner (a launch failure needs a native refusal that these runs did not produce). The Setup title was black on the dark bar; fixed (white), seen in the screenshots taken afterwards.

## iOS simulator (iPhone 16 Pro)

| Check | Result |
|---|---|
| Debug simulator build links (0 warnings, 0 errors); the copy is ad hoc signed, installs and launches; the process stays alive; no exception or fatal line in the app's log | VERIFIED |
| Everything on screen (Setup first, token paste, Launch, Home, tabs, actions, mock traffic) | NOT VERIFIED: `simctl io screenshot` is denied in this environment ("Operation not permitted", also into the scratchpad) and simctl has no way to inject taps, so the app could not be driven or seen. Not bypassed. On a simulator without a keychain entitlement the tokens are kept in memory only (`SplitConfigStore`), so seeding the saved config for an automatic launch is not possible either |

## Coverage table tests (unit, no device)

`ActionCoverageTests`: every action id of `ApiCoverage.Entries` and `ApiCoverage.ExtraEntries` (Capture, Privacy, Errors, Reports, Data, Perf) is implemented by an
`ActionDescriptor` in `ActionIndex`; descriptor ids are unique. `NoBugseeHostsTests`: no Playground file (app, core, tests, docs) names a host operated by Bugsee,
`bugsee.example.com` aside. Home, Setup and Shop ids map to controls, not descriptors, and are exempt.

## QR scanner and labels/severity (Android emulator Pixel_7_Pro, API 33, Google Play image, SDK 7.6.1, loopback mock)

| Check | Result |
|---|---|
| Setup shows **Scan QR** (Google Play services present) and tapping it opens the Google code scanner ("Scan code", "Scanned by Google on behalf of Bugsee Playground"), live virtual-scene camera, no camera permission requested by the app | VERIFIED (`android-google-code-scanner.png`) |
| Closing the scanner (X) returns to Setup and the app survives | VERIFIED. An earlier build crashed here (`AsAsync` threw `ArgumentNullException` on a closed scanner); replaced by own task listeners |
| Decoding a QR code: accepted token fills the field; a foreign code shows "Not a Bugsee app token" and reopens | NOT VERIFIED on the emulator. A QR poster was put in the virtual scene (the `poster.png` of the emulator, restored afterwards), but the virtual camera looks at the room, not the poster wall, and moving it needs the emulator window (headless here; `sensor set orientation` only jitters the scene). The decision logic (accept, reject and rescan, cancel, failures) is covered by `QrScanFlowTests` only |
| iOS AVFoundation scanner | NOT VERIFIED: it compiles (`net8.0-ios`, 0 warnings); the simulator has no camera, so it was not run |
| Scan button hidden without Google Play services | NOT VERIFIED (no emulator without Play services was run); by code, `IsAvailable` is `IsGooglePlayServicesAvailable == Success` |
| Errors "Log handled exception" / "Log exception with inner exception": the report received by the mock has labels `pg-errors, handled` + severity 3 (High), and `pg-errors, inner` + severity 1 (Low) | VERIFIED (`android-labels-severity.txt`) |
| Shop checkout, Pay outcome Declined: the report has labels `shop, payment-declined` and severity 3 (High) | VERIFIED (same file) |
| The handler is invoked for LogException reports (Type Error) on Android, with the Reports-tab preset handler chained after the tagger (labels `playground, handler` added on top) | VERIFIED in the app log of the Reports tab |
| Announcement lifetime: with the announcement ending when `LogException` returned, the tags were NOT applied (the handler runs after the call completes); with a 30 s lifetime they are | VERIFIED (first run lost them, second run has them) |
| A handler cannot cancel or drop a report | By API: `IBugseeReportProxy` has no cancel member and the handler methods return `ValueTask`; nothing to run. The "strip" preset (clear attachments and labels) is what exists |
| iOS: labels and severity through the handler | NOT VERIFIED (not run). Known: the iOS proxy reads `Labels` as empty (P5 doc), so on iOS the tagger's labels replace the existing ones |
