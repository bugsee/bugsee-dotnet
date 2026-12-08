# Playground app: design (.NET)

Status: proposed. Adapted from the React Native playground design (`examples/playground`, react-native commit 124f51e). Only the pure core library
(`samples/Bugsee.Playground.Core`) and its tests (`tests/Bugsee.Playground.Tests`) exist, plus the MAUI app foundation (shell, shared controls, Setup, QR scan, Home;
see `building-pages.md`). The tab pages and the demo shop are still to be built.

## 1. Purpose

`samples/Bugsee.Playground.Maui` launches Bugsee and gives a person one screen per capability the facade exposes: logging, network, privacy, errors,
reports and feedback, data, performance. It serves two audiences with one app:

- **Users.** A published sample. Add a token (typed or scanned) and explore Bugsee in under ten minutes; each action shows the exact call it makes.
- **Our team.** The tool for manual validation sessions. Every manual checklist item maps to a screen, a button and an expected result.

Success criteria:

1. Every public API of the Bugsee facade (and of `Bugsee.Maui`, `Bugsee.Feedback`, `Bugsee.Extensions.Logging`) is reachable from a screen (section 8).
   For the `Bugsee` assembly a test enforces it.
2. Every action shows its call text and an **Expect:** line.
3. The pure logic (token, QR, endpoint, config, launch options, result log, coverage) is unit tested with the plain SDK, no device.

Out of scope: store builds, localisation, tablet and landscape layouts, device e2e automation. `samples/Bugsee.Sample.Maui` stays the automated verification
harness (see `docs/facade/verification.md`); the Playground does not replace or modify it and shares no code with it.

## 2. Decisions

| Topic | Decision |
|---|---|
| App | .NET MAUI, `net8.0-android;net8.0-ios`, `ApplicationId` `com.bugsee.playground.maui`, at `next/samples/Bugsee.Playground.Maui` |
| Core logic | `samples/Bugsee.Playground.Core` (plain `net8.0`, references `Bugsee`, no MAUI). The app is a thin UI over it |
| Tests | `tests/Bugsee.Playground.Tests` (xunit, plain SDK), in `Bugsee.Next.sln` with Build enabled. The MAUI app is listed in the solution **without** a Build step, like `Bugsee.Sample.Maui` (it needs the maui workloads) |
| Token at run time | Setup screen: paste or scan a QR (`BGSAPT:<uuid>`). One token per platform (iOS and Android are separate Bugsee apps) |
| Manual support | Every action shows an Expect line. No test bookkeeping in the app |
| Style | Capability tabs plus a small realistic demo shop |
| Wrapper-layer rule | The app calls only the public `BugseePlugin` API (static `Bugsee` facade). It never touches the native bindings |
| Endpoints | No internal Bugsee host anywhere (code, docs, samples, tests). Examples use `https://bugsee.example.com`; tokens in tests are zero-ish UUIDs such as `00000000-0000-4000-8000-000000000001` |

## 3. Structure

```
samples/Bugsee.Playground.Core/        plain net8.0; namespace Bugsee.Playground.Core
  AppToken.cs  QrPayload.cs  EndpointValidator.cs  TokenMismatch.cs
  SavedConfig.cs                       model + tolerant JSON + IConfigStore + InMemoryConfigStore
  LaunchConfigBuilder.cs               SavedConfig -> AndroidLaunchOptions / IOSLaunchOptions
  ActionDescriptor.cs  ResultLog.cs  KnownIssues.cs  ApiCoverage.cs
samples/Bugsee.Playground.Maui/        (to build)
  MauiProgram.cs                       UseBugsee(), UseBarcodeReader(), DI: IConfigStore, SessionService
  App.xaml(.cs)  AppShell.xaml         Shell: Setup route until launched once, then the tab bar
  Session/                             SessionService (saved config, status, lifecycle log), PreferencesConfigStore, ReportHandlerPresets
  Ui/                                  ActionButton, Section, ResultLogView, KnownIssueBadge, Banner (ContentViews)
  Pages/                               SetupPage, ScanPage, HomePage, CapturePage, PrivacyPage, ErrorsPage, ReportsPage, DataPage, PerfPage
  Shop/                                SignInPage, ProductsPage, ProductPage, CheckoutPage (+ "Report a problem" toolbar item)
  Native/                              platform partials: crash triggers (segv, abort, managed), main-thread hang, native log lines
  Platforms/Android  Platforms/iOS     manifest and Info.plist (camera permission strings, section 5)
tests/Bugsee.Playground.Tests/
```

Conventions: each page is one file of roughly 100 to 200 lines with every Bugsee call written inline where a reader can see it; no MVVM framework or UI kit;
state is `SessionService` plus plain page fields. Pages declare their actions as `ActionDescriptor`s and run them through the page's `ResultLog`.

## 4. Setup and session

### 4.1 Setup screen

- **App token**, for the current platform (the screen shows the iOS or the Android field). Input:
  - paste or type: must satisfy `AppToken.IsValid` (a UUID; whitespace trimmed; stored lower-case);
  - **Scan QR**: the payload must be exactly `BGSAPT:<uuid>` (`QrPayload.Parse`): prefix case-sensitive, uuid case-insensitive, whitespace around the whole payload
    trimmed, no inner whitespace, nothing else. Anything else shows **"Not a Bugsee app token"** and keeps the old value. The QR codes come from the dashboard.
- **Endpoint**: optional, empty by default ("Leave empty for Bugsee cloud"). `EndpointValidator`: https only; http only for exactly `localhost`, `127.0.0.1` and `10.0.2.2` (the Android emulator's alias of the host's
  loopback), the hosts the Android network security config permits (a test keeps both lists equal; `[::1]` and other 127.x addresses are rejected); no user info; no query or fragment; no API version segment (`/v2`), because the
  facade takes the endpoint without it. The error text never echoes a password.
- **Launch options**:
  - *Common* (typed): video, network, logs, log level (Android), breadcrumbs, crash, hang, duration, max data size, Wi-Fi-only upload. Maps through
    `LaunchConfigBuilder` onto `BugseeLaunchOptions` (`VideoEnabled`, `MonitorNetwork`, `CaptureLogs`, `CaptureBreadcrumbs`, `CrashReport`, `DetectHang`,
    `MaxRecordingTime`, `MaxDataSize`, `WifiOnlyUpload`, `AndroidLaunchOptions.LogLevel`). Unset numbers are not sent: the native default applies.
  - *Advanced*: (a) the remaining typed properties of `BugseeLaunchOptions`, `AndroidLaunchOptions` and `IOSLaunchOptions` (the platform's own section), and
    (b) a raw key/value list applied through `SetCustomOption` (`com.bugsee.option.*`; values typed bool, int, long, double, else string by
    `LaunchConfigBuilder.ParseOptionValue`).
- **Token mismatch warning**: the build may record the first 8 characters of the token symbols were uploaded for (an MSBuild property surfaced as assembly
  metadata; absent means no warning, and an all-zero placeholder never warns). If the run-time token differs, Setup shows `TokenMismatch.Warning`: "Symbols were
  uploaded for app 1a2b3c4d.... You're launching with 9f8e7d6c..., so crashes won't be symbolicated." Only prefixes are ever shown.
- **Launch**: validates, saves, builds options (an invalid endpoint throws instead of silently using the cloud), calls `Bugsee.Launch`/`LaunchAsync`, shows the
  `LaunchResult`, and navigates to the tabs. If Bugsee is already running it is stopped first so a changed token or endpoint takes effect.
- **Auto-launch on next start** (switch): when on, the app launches from the saved config before the first page, which crash-recovery flows need.

### 4.2 Session

`SessionService` holds the `SavedConfig`, the latest `Bugsee.Status` (from `StatusChanged`), and a ring buffer of lifecycle events (`LifecycleEvent`). It
also installs the saved report-handler preset (section 6) before every launch, so it sees the crash a launch recovers.

### 4.3 Saved config

`SavedConfig` (version 1): iOS token, Android token, endpoint, `CommonOptions`, advanced key/values, auto-launch flag, ever-launched flag. It is serialised as
JSON by `SavedConfigJson`, which reads tolerantly: garbage, an unknown version or a wrong field type falls back to defaults field by field, and never throws.

Storage sits behind `IConfigStore` (`LoadAsync`, `SaveAsync`, `ClearAsync`); `InMemoryConfigStore` is the test fake. The MAUI implementation,
`PreferencesConfigStore`, keeps the tokens in `SecureStorage` and the rest in `Preferences`. It must tolerate `SecureStorage` being unavailable (the iOS
simulator without a keychain entitlement, Android after a backup restore): fall back to the in-memory value for the session and show a banner.

### 4.4 Without a token

The app runs and every page shows a "Bugsee not launched" banner. Actions still call the API and print what it returns (most are documented no-ops when not
launched), so a user can see how calls behave before launch.

## 5. QR scanning

No third-party scanning library. Setup talks to `IQrScanner` (`Scanning/`); the one implementation, `QrScanner`, is a partial class with a native part per platform.
What to do with a read value is `QrScanFlow` in Core (unit tested): only an exact `BGSAPT:<uuid>` payload (`QrPayload.Parse`) is accepted; any other code shows
"Not a Bugsee app token" and the scanner reopens; cancel ends with no result; a failure ends with a reason that points at the paste field.

- **Android: Google code scanner** (`Xamarin.GooglePlayServices.Code.Scanner` 116.1.0.8 over `play-services-code-scanner`, `GmsBarcodeScanning`, QR format only).
  Google Play services shows its own full-screen scanner, so the app needs no camera permission and no preview code. It needs Google Play services (emulators with
  Google APIs/Play images have it); without it `IsAvailable` is false, Setup hides **Scan QR** and paste is the way in. The scanner module is downloaded by
  Play services on first use; if that fails the scan ends with "The QR scanner could not be started. Paste the token instead." The binding package forces the
  app's `minSdk` to 23 (the Bugsee SDK itself supports 21) and needs the `*.Ktx` AndroidX pins listed in `Bugsee.Playground.Maui.csproj`. The result tasks use own
  listeners, not `AsAsync` (see verification.md).
- **iOS: AVFoundation** (`AVCaptureSession`, `AVCaptureMetadataOutput` with `AVMetadataObjectType.QRCode`) in a full-screen controller with a Cancel button and a
  message label. Camera permission is requested before the controller opens.

Permissions (a camera is needed only for scanning):

- **iOS** `Platforms/iOS/Info.plist`: `NSCameraUsageDescription` = "Used only to scan the Bugsee app token QR code from the dashboard."
- **Android** `Platforms/Android/AndroidManifest.xml`: no camera permission (the Google scanner has its own UI), and
  `<uses-feature android:name="android.hardware.camera" android:required="false" />` (the app must still install on cameraless devices and emulators).
- On iOS the camera permission is requested at run time before the scanner opens; on denial, or when no camera exists, show the paste field with the
  reason. **Simulators** have no usable camera: the paste field is the supported path there, and the Scan button hides when there is no camera (iOS) or no Google Play services (Android).

## 6. Actions, Expect lines and the result log

- **`ActionButton`** (a `ContentView` over an `ActionDescriptor`): label, the exact call in monospace (`CallText`), and a gray **Expect:** line
  (`ExpectLine`) saying what should appear in the report or on the dashboard. Pressing it runs the call and writes the outcome to the page's `ResultLog`.
- **`ActionDescriptor`**: `Id` (stable, e.g. `data.attr.set`; the coverage table points at it), `Label`, `CallText`, `Expect`, `Destructive` (shown as
  `NeedsConfirm`), optional `KnownIssue`. Blank parts, a doubled "Expect:" prefix and an unknown issue id are rejected at construction, so a malformed action
  fails at startup and in tests.
- **Destructive actions** (crashes, hangs, `DeleteCollectedDataOnDevice`) ask for confirmation first. Crash hints say "reopen the app to send the report".
  Crash functions run 300 ms after the confirmation tap, so the tap's breadcrumb and frame are captured first.
- **`ResultLog`**: a ring buffer (50 lines), newest first. A returned value is `-> value` (strings quoted, `null`, `true`/`false`, enum names, `[a, b]`,
  `{k: v}`, invariant culture), no value is `-> ok`, an exception is `!! TypeName: message` on one line; lines are capped at 500 characters. `Run`, `RunAsync`
  and `RunValueAsync` wrap a call and log whichever happens. The page shows it under the actions.
- **`KnownIssue` badge**: where a call is known to misbehave on a platform the Expect line gets a badge linking the upstream issue. The list is one file,
  `KnownIssues.cs`, reviewed on every SDK pin bump (`versions.json`) and an entry goes when a fixed SDK is pinned. It is seeded from the React Native
  playground's list (native issues in the public `bugsee-cocoa` and `bugsee-android` repositories) and **each entry must be re-verified against the SDK
  pinned here before it is shown**; links may only point at those two public repositories (a test enforces it).

## 7. Screens

| Tab | Content |
|---|---|
| Home | Status and lifecycle log; `GetLaunchOptions` / `GetHostLaunchOptions`; Launch / Relaunch with edited options / Stop / Pause / Resume; `WaitUntilLaunchedAsync`; `DeleteCollectedDataOnDevice(true / false)`; version info; the auto-launch switch; "Try the demo shop" card |
| Capture | Logging: `Log` at each level, `AddLogEntry`, `CaptureConsole`, `Console.WriteLine`, `Trace` via `BugseeTraceListener`, `ILogger` via `AddBugsee` (Bugsee.Extensions.Logging), native log lines, a burst of 500 lines, `SetLogFilter` / `ClearLogFilter` (drop or rewrite). Network: `HttpClient` through `GetHttpMessageHandler()` / `BugseeHttpMessageHandler` (GET and POST with JSON, form, binary, large, no content type; 4xx; 5xx; timeout; failed DNS), `SetNetworkEventFilter` (redact a header, drop a URL), `AddNetworkEvent`. |
| Privacy | `StartBlackout` / `EndBlackout` / `IsBlackout`; `BugseeSecure.IsSecure` around views (Bugsee.Maui); a password `Entry` next to a plain one; `AddSecureRect` with a visible overlay, `RemoveSecureRect`, `RemoveAllSecureRects`, `GetAllSecureRects`; "blackout before launch" |
| Errors | `LogException` (domain; two demos also get labels and severity from the report handler, see below), `LogUnhandledException`, `Assert`; `InstallExceptionHandlers` (AppDomain, UnobservedTask, Platform) / `UninstallExceptionHandlers`, `HandleTaskExceptions`; an unobserved task exception; a managed crash (null dereference); native crashes (segv, abort); a main-thread hang of 6 seconds |
| Reports | `ShowReport` with prefill; `Upload` (summary, description, severity, labels); `CreateReport` / `CreateReportAsync` then `Upload(report)`; `Notify`; `CaptureViewHierarchy` and the MAUI tree provider; `SetReportHandler` presets (add labels, attach a file, strip attachments and labels) on and off (the facade's handler has no way to cancel or drop a report: the proxy has no cancel member and the handler returns `ValueTask`, not a result); `SetAttachmentsHandler`. Feedback: `ShowFeedbackUI`, `SetFeedbackGreetingMessage`, `SetNewFeedbackMessagesHandler`, `BugseeFeedback.Register` / `MessageSent`, `Email`; `Appearance.Report` / `Appearance.Feedback` presets |
| Data | `SetUserIdentifier` / `GetUserIdentifier` / `ClearUserIdentifier`; attributes: set, get, get all, clear one, clear all, every value type and invalid values; `AddBreadcrumb` (every level, category, data); `Event` with and without parameters; `Trace(name, value)` |
| Perf | `StartTransaction` with child spans (a fake checkout of about 1.2 s); `StartSpan`, `GetActiveSpan`, `SetName`, `SetStatus`, `SetAttribute`, `SetDescription`, `Finish`; nested spans around real `HttpClient` calls; a "slow render" action |

**Labels and severity for `LogException`.** `LogException(Exception, string? domain)` has no labels or severity parameter, but the report handler can edit the
report it creates (`IBugseeReportProxy.Labels`, `Severity`). The Playground installs one handler, `ExceptionReportTagger` (Core, tested), through
`ReportHandlers.Install()`. A demo announces its call (`Tagger.LogAsync(tag, () => Bugsee.LogException(...))`); the proxy carries no domain or exception, so the
handler gives the oldest unclaimed announcement (at most 30 s old, and kept until claimed because the handler runs after `LogException` completes) to the first
report of type Error, adds the labels and sets the severity, then forwards to the Reports tab's preset handler. Tags: Errors "Log handled exception" `pg-errors,
handled` + High; "inner exception" `pg-errors, inner` + Low; shop Declined `shop, payment-declined` + High. Limitation: an unrelated Error report arriving in that
window could take the tag. A handler cannot cancel or discard a report in this facade (documented in `docs/facade/p5-exceptions-reports.md`: the interface has no such
member), so the "strip" preset only clears attachments and labels.

Report-handler presets are installed through `SetReportHandler` with an `IBugseeReportHandler` (`OnBeforeReportCreatedAsync` / `OnAfterReportCreatedAsync`, edits on
`IBugseeReportProxy`: labels, `AddAttachment`, `ClearAttachments`); the choice is saved and installed before each launch.

### Demo shop

Reached from Home; no Bugsee API buttons, it shows what Bugsee captures from an ordinary app. Each shop page has a collapsible "What Bugsee captured here"
note (the Expect lines of the shop). The whole flow runs in `StartTransaction("checkout", "shop.flow")` with a span per step.

1. **Sign in**: e-mail plus an `Entry` with `IsPassword`; the video shows it masked. POST to a public echo endpoint with the password in the body; the shop's
   network filter redacts it. "Remember me" calls `SetUserIdentifier(email)`.
2. **Products**: a list from a public demo JSON API with images; pull to refresh adds a breadcrumb; a tap records `Event("product_viewed", ...)`. A "flaky"
   toggle makes one load in three return 500, shown inline and recorded with `LogException`.
3. **Product**: "Add to cart" updates the attribute `cart_items`.
4. **Checkout**: card number, expiry and CVV are `BugseeSecure.IsSecure`; the address is not (comparison). Pay has three outcomes: success (transaction `Ok`),
   declined (402; `LogException`), bug (a deliberate managed crash, recovered at next launch with the whole flow in the report).
5. **Report a problem**: a toolbar item on every shop page calls `ShowReport` with the summary "Problem on <page>".

Demo calls use public test services only, with a bundled offline mock as fallback (failed requests still appear in network capture).

## 8. API coverage

Rule: every public API member of the facade is reachable from a screen, and a build-time test keeps it so. `ApiCoverage.Entries` (a data list in
`Bugsee.Playground.Core`) maps `Type`, `Type.Member` or `Type.*` to a screen and an action id. `ApiCoverageTests` reflects over the net8.0 `Bugsee`
assembly and fails when a public type or declared public member (a type's enum values excepted) has no entry, when an entry names an API that no longer
exists, on duplicate entries, and on malformed action ids. The Playground adds the action ids it implements; a later test will assert each id is implemented.

Rows below are generated from that table (`[I]Bugsee.X` stands for `IBugsee.X` and its static mirror `Bugsee.X`; `Type.*` means every member of the type):

**Setup**

| Action id | API |
|---|---|
| `setup.launch` | `Bugsee.Launch`, `LaunchResult` |
| `setup.options.advanced` | `AndroidLaunchOptions`, `IOSLaunchOptions` |
| `setup.options.common` | `BugseeLaunchOptions`, `IBugseeLaunchOptions` |
| `setup.options.defaults` | `AndroidLaunchOptions.GetDefaultOptions`, `IOSLaunchOptions.GetDefaultOptions` |
| `setup.options.raw` | `BugseeLaunchOptions.SetCustomOption`, `IBugseeLaunchOptions.SetCustomOption` |
| `setup.options.common.*` | launch-option properties (on `BugseeLaunchOptions`, `IBugseeLaunchOptions`, `AndroidLaunchOptions`, `IOSLaunchOptions`, plus their enums): `CaptureBreadcrumbs`, `CaptureLogs`, `CrashReport`, `DetectHang`, `Endpoint`, `LogLevel`, `MaxDataSize`, `MaxRecordingTime`, `MonitorNetwork`, `VideoEnabled`, `WifiOnlyUpload` |
| `setup.options.advanced.*` | launch-option properties (on `BugseeLaunchOptions`, `IBugseeLaunchOptions`, `AndroidLaunchOptions`, `IOSLaunchOptions`, plus their enums): `BugseeAndroidVideoMode`, `BugseeAndroidVideoQuality`, `BugseeCrashHandlerStrategy`, `BugseeCrashSignals`, `BugseeFrameRate`, `BugseeIosVisualStyle`, `BugseeStartupHoldRelease`, `CaptureAVPlayer`, `CaptureDeviceAndNetworkNames`, `CaptureOSLogs`, `CrashHandlerStrategy`, `CrashSignals`, `DefaultBugPriority`, `DefaultCrashPriority`, `DetectAppExit`, `DetectExit`, `FrameRate`, `KillDetection`, `MaxNetworkBodySize`, `MaxPendingReportAge`, `MaxPendingReports`, `MonitorBluetoothStatus`, `MonitorDiskSpace`, `NetworkResponseReadAhead`, `NotificationBarTrigger`, `PerformanceEnabled`, `PerformanceSampleRate`, `ReportDescriptionRequired`, `ReportEmailRequired`, `ReportHandlerCallbackTimeout`, `ReportPrioritySelector`, `ReportSummaryRequired`, `ReportingDefaultErrorPriority`, `ReportingTriggerByBroadcast`, `ScreenshotEnabled`, `ScreenshotToReport`, `ServiceMode`, `ShakeToReport`, `StartupHoldRelease`, `Style`, `VideoMode`, `VideoQuality`, `ViewHierarchyEnabled` |

**Home**

| Action id | API |
|---|---|
| `home.delete-data` | `Bugsee.DeleteCollectedDataOnDevice` |
| `home.get-host-launch-options` | `Bugsee.GetHostLaunchOptions` |
| `home.get-launch-options` | `BugseeLaunchOptions.Reset`, `BugseeLaunchOptions.SerializeOptions`, `Bugsee.GetLaunchOptions`, `IBugseeLaunchOptions.SerializeOptions` |
| `home.instance` | `Bugsee`, `Bugsee.GetInstance`, `IBugsee` |
| `home.is-launched` | `Bugsee.IsLaunched` |
| `home.is-supported` | `Bugsee.IsSupported` |
| `home.launch-async` | `Bugsee.LaunchAsync` |
| `home.lifecycle-event` | `BugseeLifecycleEventArgs.*`, `BugseeLifecycleEventType`, `Bugsee.LifecycleEvent` |
| `home.lifecycle-handler` | `Bugsee.SetLifecycleEventHandler` |
| `home.pause` | `Bugsee.Pause` |
| `home.relaunch` | `Bugsee.Relaunch` |
| `home.relaunch-async` | `Bugsee.RelaunchAsync` |
| `home.resume` | `Bugsee.Resume` |
| `home.status` | `BugseeStatus`, `Bugsee.Status` |
| `home.status-changed` | `BugseeStatusChangedEventArgs.*`, `Bugsee.StatusChanged` |
| `home.stop` | `Bugsee.Stop` |
| `home.version` | `BugseeVersionInfo.*`, `Bugsee.Version` |
| `home.wait-launched` | `Bugsee.WaitUntilLaunchedAsync` |

**Capture**

| Action id | API |
|---|---|
| `capture.console.toggle` | `Bugsee.CaptureConsole` |
| `capture.keyboard.visibility` | `Bugsee.SetKeyboardVisibility` |
| `capture.log.add-entry` | `Bugsee.AddLogEntry` |
| `capture.log.filter-clear` | `Bugsee.ClearLogFilter` |
| `capture.log.filter-set` | `BugseeLogEvent.*`, `Bugsee.SetLogFilter`, `IBugseeLogEvent.*` |
| `capture.log.write` | `BugseeLogLevel`, `Bugsee.Log` |
| `capture.network.add-event` | `BugseeNetworkEventInfo.*`, `BugseeNetworkEventType`, `Bugsee.AddNetworkEvent` |
| `capture.network.filter-clear` | `Bugsee.ClearNetworkEventFilter` |
| `capture.network.filter-set` | `BugseeNetworkEventNoBodyReason`, `Bugsee.SetNetworkEventFilter`, `IBugseeNetworkEvent.*` |
| `capture.network.http-handler` | `BugseeHttpMessageHandler.*`, `Bugsee.GetHttpMessageHandler` |
| `capture.trace-listener.install` | `BugseeTraceListener.*`, `Bugsee.InstallTraceListener` |
| `capture.trace-listener.uninstall` | `Bugsee.UninstallTraceListener` |

**Privacy**

| Action id | API |
|---|---|
| `privacy.blackout.end` | `Bugsee.EndBlackout` |
| `privacy.blackout.is` | `Bugsee.IsBlackout` |
| `privacy.blackout.start` | `Bugsee.StartBlackout` |
| `privacy.rect.add` | `BugseeSecureRect.*`, `Bugsee.AddSecureRect` |
| `privacy.rect.list` | `Bugsee.GetAllSecureRects`, `IBugseeSecureRect.*` |
| `privacy.rect.remove` | `Bugsee.RemoveSecureRect` |
| `privacy.rect.remove-all` | `Bugsee.RemoveAllSecureRects` |

**Errors**

| Action id | API |
|---|---|
| `errors.assert` | `Bugsee.Assert` |
| `errors.handlers.install` | `BugseeExceptionHandlers`, `Bugsee.InstallExceptionHandlers` |
| `errors.handlers.task-exceptions` | `Bugsee.HandleTaskExceptions` |
| `errors.handlers.uninstall` | `Bugsee.UninstallExceptionHandlers` |
| `errors.log-exception` | `Bugsee.LogException` |
| `errors.log-unhandled` | `Bugsee.LogUnhandledException` |

**Reports**

| Action id | API |
|---|---|
| `reports.appearance.colors` | `BugseeColor.*` |
| `reports.appearance.feedback` | `IBugseeFeedbackAppearance.*` |
| `reports.appearance.preset` | `Bugsee.Appearance`, `IBugseeAppearance.*` |
| `reports.appearance.report` | `IBugseeReportAppearance.*` |
| `reports.attachments-handler` | `Bugsee.SetAttachmentsHandler`, `IBugseeAttachment.*`, `IBugseeReport.*` |
| `reports.create` | `Bugsee.CreateReport`, `IBugseeExtendedReport.*` |
| `reports.create-async` | `Bugsee.CreateReportAsync` |
| `reports.email` | `Bugsee.Email` |
| `reports.feedback.greeting` | `Bugsee.SetFeedbackGreetingMessage` |
| `reports.feedback.messages-handler` | `Bugsee.SetNewFeedbackMessagesHandler` |
| `reports.feedback.show` | `Bugsee.ShowFeedbackUI` |
| `reports.handler` | `BugseeIssueType`, `Bugsee.SetReportHandler`, `IBugseeReportHandler`, `IBugseeReportHandler.OnAfterReportCreatedAsync`, `IBugseeReportHandler.OnBeforeReportCreatedAsync`, `IBugseeReportProxy`, `IBugseeReportProxy.Attributes`, `IBugseeReportProxy.Description`, `IBugseeReportProxy.Id`, `IBugseeReportProxy.Labels`, `IBugseeReportProxy.Severity`, `IBugseeReportProxy.Summary`, `IBugseeReportProxy.Type`, `IBugseeReportProxy.UserIdentifier` |
| `reports.handler.attach` | `BugseeAttachment.*`, `IBugseeReportProxy.AddAttachment`, `IBugseeReportProxy.ClearAttachments` |
| `reports.notify` | `Bugsee.Notify` |
| `reports.show` | `Bugsee.ShowReport` |
| `reports.upload` | `BugseeSeverityLevel`, `Bugsee.Upload` |
| `reports.view-hierarchy.capture` | `Bugsee.CaptureViewHierarchy` |
| `reports.view-hierarchy.provider` | `BugseeViewContentKind`, `BugseeViewNodeKind`, `Bugsee.SetViewHierarchyProvider`, `IBugseeViewHierarchyProvider.*`, `IBugseeViewNode.*` |

**Data**

| Action id | API |
|---|---|
| `data.attr.clear` | `Bugsee.ClearAttribute` |
| `data.attr.clear-all` | `Bugsee.ClearAllAttributes` |
| `data.attr.get` | `Bugsee.GetAttribute` |
| `data.attr.get-all` | `Bugsee.GetAllAttributes` |
| `data.attr.set` | `Bugsee.SetAttribute` |
| `data.breadcrumb.add` | `BreadcrumbLevel`, `BugseeBreadcrumb.*`, `Bugsee.AddBreadcrumb` |
| `data.event` | `Bugsee.Event` |
| `data.trace` | `Bugsee.Trace` |
| `data.user.clear` | `Bugsee.ClearUserIdentifier` |
| `data.user.get` | `Bugsee.GetUserIdentifier` |
| `data.user.set` | `Bugsee.SetUserIdentifier` |

**Perf**

| Action id | API |
|---|---|
| `perf.span.active` | `Bugsee.GetActiveSpan` |
| `perf.span.child` | `IBugseeSpan.StartChild` |
| `perf.span.finish` | `IBugseeSpan.Finish` |
| `perf.span.inspect` | `IBugseeSpan.Description`, `IBugseeSpan.IsFinished`, `IBugseeSpan.Name`, `IBugseeSpan.Operation` |
| `perf.span.set-attribute` | `IBugseeSpan.SetAttribute` |
| `perf.span.set-description` | `IBugseeSpan.SetDescription` |
| `perf.span.set-name` | `IBugseeSpan.SetName` |
| `perf.span.set-status` | `BugseeSpanStatus`, `IBugseeSpan.SetStatus` |
| `perf.span.start` | `Bugsee.StartSpan`, `IBugseeSpan` |
| `perf.transaction.start` | `Bugsee.StartTransaction`, `IBugseeTransaction.*` |

### Other packages

| Package | Public API | Screen and action |
|---|---|---|
| `Bugsee.Maui` | `MauiAppBuilderExtensions.UseBugsee(configure)`, `BugseeMauiOptions` (`CaptureManagedViewTree`, `IncludeAutomationIds`, `ExtraRoots`) | `MauiProgram`; Reports `reports.view-hierarchy.capture` (toggle the options and compare the captured tree) |
| `Bugsee.Maui` | `BugseeSecure.IsSecure` (attached property: `GetIsSecure`, `SetIsSecure`, `IsSecureProperty`) | Privacy `privacy.secure.attached`; Shop checkout |
| `Bugsee.Feedback` | `BugseeFeedback.Register()`, `BugseeFeedback.MessageSent` | Reports `reports.feedback.register`, `reports.feedback.messages-handler` |
| `Bugsee.Extensions.Logging` | `AddBugsee(configure)`, `BugseeLoggerProvider` (`CreateLogger`, `Dispose`), `BugseeLoggerOptions` (`MinLevel`, `UseCategoryAsTag`, `ExceptionFormatter`) | Capture `capture.log.ilogger` (level, category-as-tag and exception formatter switches) |

These are not covered by the reflection test (it targets the `Bugsee` assembly); extending it to the other three assemblies needs the maui workload for
`Bugsee.Maui` and is listed under "Not yet".

## 9. Build and CI

- `dotnet test tests/Bugsee.Playground.Tests` runs on the plain SDK in the existing next CI job; the Release build stays at 0 warnings
  (`TreatWarningsAsErrors` from `next/Directory.Build.props`).
- The MAUI app is built explicitly (`source scripts/env.sh; dotnet build samples/Bugsee.Playground.Maui -f net8.0-android`), like `Bugsee.Sample.Maui`.
  It needs the maui workloads; a CI job with them would be a separate decision.
- Internal-host check (planned): a test or CI grep fails if any file under `samples/Bugsee.Playground.*`, `tests/Bugsee.Playground.Tests` or `docs/playground`
  names a Bugsee-operated host. The only Bugsee links allowed are `github.com/bugsee/...` issue URLs.

## 10. Testing the Playground itself

- **Unit (exists):** token, QR payload, endpoint, saved config and its tolerant JSON, config store, launch options, action descriptor, result log, known issues,
  token mismatch, API coverage.
- **Planned:** an action-table test asserting each `ActionDescriptor.CallText` names the API its coverage row claims; a test that every coverage action id has an
  implemented action; render and navigation smoke on an emulator and a simulator (no physical device is required by this plan).
- **Before use in a validation session:** one smoke pass in Release builds with a dead endpoint (launch; each tab renders; the shop completes; one managed and
  one native crash recovered at next launch); scan tested with a generated `BGSAPT:` code.

## 11. Risks

| Risk | Mitigation |
|---|---|
| Public demo APIs disappear or rate-limit | Bundled offline mock; one file wraps every demo call |
| The known-issue list is stale (seeded from another SDK's pins) | One file, reviewed with every pin bump; each entry re-verified against `versions.json` before being shown |
| The Playground drifts from the facade | `ApiCoverageTests` fails on any new public member without a row |
| `SecureStorage` unavailable (simulator, restored backup) | In-memory fallback with a banner; paste path always works |
| A user launches with a placeholder or missing token | The "not launched" banner and the launch result; `TokenMismatch` warns about symbolication |
