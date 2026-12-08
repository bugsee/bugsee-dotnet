# P1 Bindings: what the platform bindings add for the public facade

Module P1 of `facade-plan.md` (sections 2 and 4.2). This is the document P2-P6 **phase (b)** (the Android/iOS seam implementations) reads to
know which native members they may call. Everything here is `internal` to the binding assemblies (`InternalsVisibleTo Bugsee`, and
`Bugsee.Feedback` for the feedback bindings): the customer API is the `Bugsee` assembly. These additions are **customer-facing public-API
forwards**; the wrapper's own traffic (logs, network events, breadcrumbs, `vh`, secure rectangles, report hooks, identity) still goes only
through the object registered with `setWrapper` (the existing wrapper-channel-only rule, unchanged).

Per-project detail (every type and why it is bound or not): `src/Bugsee.Android.Bindings/docs/binding-surface.md`,
`src/Bugsee.iOS.Bindings/docs/binding-surface.md`, `src/Bugsee.Feedback.Android.Bindings/docs/binding-surface.md`,
`src/Bugsee.Feedback.iOS.Bindings/docs/binding-surface.md`. Changes P1 needs from files it does not own: `docs/facade/p1-requests.md`.

## Commit groups

Land as two clearly separated groups (each a red/green pair; red commits carry the failing output line).

| Group | Content | Commits (red / green) |
|---|---|---|
| 1: what P2 (launch/options), P5 (exceptions), P3 (event/trace/notify) need first | Android `event`, `trace`, `notify` x5, `getLaunchOptions` + read-only `OptionsContainer`; the `DotnetManagedException` carrier; the hold-pairing guard in both directions; iOS `event:params:`, `trace:value:`, `notify...` x5, `log:level:`, `addBreadcrumb:`, `logException...`, `logUnhandledException...`, blackout, `getLaunchOptions`, `getHostLaunchOptions`; glue `relaunchWithOptions:crashSignals:started:` | `5486153`/`0a451d6`, `027078e`/`826b853`, `9b1eee8`/`f0768c4`, `5c317ee`/`6ca7bc4` |
| 2: spans, appearance, view hierarchy, secure views, feedback | Android spans/transactions, appearance, `captureViewHierarchy`, native secure views; iOS spans + `BGSSpanStatus`, theme names, glue hops for view hierarchy and secure views, bounded synchronous appearance, `native-surface.json` regeneration; both feedback bindings projects with their pins | `16171da`/`3a717ec`, `2960aa3`/`da6a608`, `597180b`/`6d7701c`, `0d49e5d`/`dc05a05`; this document: the commit after them |

Already bound before P1 (nothing to add): Android `log`, `addBreadcrumb`, `startBlackout`/`endBlackout`/`isBlackout`, `logException` (1 and 3 argument),
`logUnhandledException`, `relaunch`, `getHostLaunchOptions`, the three filter setters, `setReportHandler`, attributes, user identifier, `createReport`, `upload`,
`showReportDialog`; iOS user identifier, attributes, `upload`, `createReport`, the filters, `getExchangeFactory` (see the "Bound members" tables of each binding document).

## How to read the tables

- **Module** is the facade module that consumes the member (P3 owns K1/K2/K4 secure/blackout; P6 owns K3 MAUI secure view and appearance; a member two modules use has a row each).
- **Plan row** is the row in `facade-plan.md` section 2.
- **Android C# access**: the .NET Android generator turns Java getters into properties (`Bugsee.LaunchOptions`, `Bugsee.ActiveSpan`, `Bugsee.Appearance`) and
  interfaces into `I`-prefixed types (`ISpan`, `ITransaction`, `IAppearance`, `IOptionsContainer`). Namespaces are the Java packages (`Com.Bugsee.Library...`). The `Bugsee` class is
  `Com.Bugsee.Library.Bugsee` (static members).
- **iOS C# access**: `BugseeNative` is the bound `Bugsee` class (`BugseePlugin.Bindings.iOS`); protocol types are `IBGS...` interfaces; `BGSNetBridge` and `BGSNetFeedbackBridge` are the hand-written glue.
- **Group** is the commit group above.

## Android

Pins: core 7.6.1 (`com.bugsee:bugsee-android`), feedback 7.6.1 (`com.bugsee:bugsee-android-feedback`, SHA-256 pinned in `maven-pins.json`). A test checks every row against the generator's trimmed `api.xml.fixed`.

| Module | Plan row | Java type | Member | C# access | Group |
|---|---|---|---|---|---|
| P2 | A8 read options | `com.bugsee.library.Bugsee` | `getLaunchOptions` | `Bugsee.LaunchOptions` (property, `IOptionsContainer?`) | 1 |
| P2 | A8 read options | `com.bugsee.library.contracts.options.OptionsContainer` | `toMap` | `IOptionsContainer.ToMap()` (`IDictionary<string, Java.IO.ISerializable>`; the facade removes `$$` keys) | 1 |
| P2 | A8 read options | `com.bugsee.library.contracts.options.OptionsContainer` | `hasOption` | `IOptionsContainer.HasOption(string)` | 1 |
| P2 | A8 read options | `com.bugsee.library.contracts.options.OptionsContainer` | `getDefaults` | `IOptionsContainer.Defaults` (property) | 1 |
| P3 | C1 event | `com.bugsee.library.Bugsee` | `event` | `Bugsee.Event(string)`, `Bugsee.Event(string, IDictionary<string, Java.Lang.Object>)` | 1 |
| P3 | C2 trace | `com.bugsee.library.Bugsee` | `trace` | `Bugsee.Trace(string, Java.Lang.Object)` | 1 |
| P3 | C5 notify | `com.bugsee.library.Bugsee` | `notify` | `Bugsee.Notify(title, message, IssueSeverity?, IDictionary<string,string>?, bool urgent)` and the four shorter forms | 1 |
| P3 | J1 spans | `com.bugsee.library.Bugsee` | `startTransaction` | `Bugsee.StartTransaction(name, operation[, IDictionary<string, Java.Lang.Object>])` (`ITransaction`) | 2 |
| P3 | J1 spans | `com.bugsee.library.Bugsee` | `startSpan` | `Bugsee.StartSpan(operation, description)` (`ISpan`) | 2 |
| P3 | J1 spans | `com.bugsee.library.Bugsee` | `getActiveSpan` | `Bugsee.ActiveSpan` (property, `ISpan?`; thread-local in the SDK) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `setName` | `ISpan.SetName(string)` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `setDescription` | `ISpan.SetDescription(string)` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `setAttribute` | `ISpan.SetAttribute(string, Java.Lang.Object)` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `setStatus` | `ISpan.SetStatus(SpanStatus)` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `startChildSpan` | `ISpan.StartChildSpan(operation[, description])` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getSpanId` | `ISpan.SpanId` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getTraceId` | `ISpan.TraceId` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getStatus` | `ISpan.Status` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getOperation` | `ISpan.Operation` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getDescription` | `ISpan.Description` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `getAttributes` | `ISpan.Attributes` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `isFinished` | `ISpan.IsFinished` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Span` | `finish` | `ISpan.Finish()`, `ISpan.Finish(SpanStatus)` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Transaction` | `getName` | `ITransaction.Name` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.Transaction` | `isSampled` | `ITransaction.IsSampled` | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `CANCELLED` | `SpanStatus.Cancelled` (map by name) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `DEADLINE_EXCEEDED` | `SpanStatus.DeadlineExceeded` (map by name) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `ERROR` | `SpanStatus.Error` (map by name) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `OK` | `SpanStatus.Ok` (map by name) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `TIMEOUT` | `SpanStatus.Timeout` (map by name) | 2 |
| P3 | J1 spans | `com.bugsee.library.contracts.performance.SpanStatus` | `UNKNOWN` | `SpanStatus.Unknown` (map by name) | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `addSecureView` | `Bugsee.AddSecureView(Android.Views.View)` | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `removeSecureView` | `Bugsee.RemoveSecureView(Android.Views.View)` | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `addSecureWebView` | `Bugsee.AddSecureWebView(Android.Webkit.WebView)` | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `addSecureActivity` | `Bugsee.AddSecureActivity(string className)` | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `removeSecureActivity` | `Bugsee.RemoveSecureActivity(string)`, `(Java.Lang.Class)` | 2 |
| P3 | K4 native secure APIs | `com.bugsee.library.Bugsee` | `isSecureActivity` | `Bugsee.IsSecureActivity(string)`, `(Java.Lang.Class)` | 2 |
| P5 | F1 handled exception | `com.bugsee.library.DotnetManagedException` | `<init>` | `new DotnetManagedException(string reasonJson)` (a `Java.Lang.Exception`; pass to `Bugsee.LogException(Throwable)` or the three-argument form; `SetStackTrace` can install managed frames) | 1 |
| P6 | H1 report appearance | `com.bugsee.library.Bugsee` | `getAppearance` | `Bugsee.Appearance` (property, `IAppearance`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.Appearance` | `setColor` | `IAppearance.SetColor(string name, Java.Lang.Integer)` | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.Appearance` | `getColor` | `IAppearance.GetColor(string)` | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.Appearance` | `setString` | `IAppearance.SetString(string, string)` | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.Appearance` | `getString` | `IAppearance.GetString(string)` | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.Appearance` | `toMap` | `IAppearance.ToMap()` | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `ActionBarButtonBackgroundClickedColor` | `IReportAppearance.ActionBarButtonBackgroundClickedColor` (const `"Report::ActionBarButtonBackgroundClickedColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `ActionBarColor` | `IReportAppearance.ActionBarColor` (const `"Report::ActionBarColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `ActionBarTextColor` | `IReportAppearance.ActionBarTextColor` (const `"Report::ActionBarTextColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `BackgroundColor` | `IReportAppearance.BackgroundColor` (const `"Report::BackgroundColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `DescriptionPlaceholder` | `IReportAppearance.DescriptionPlaceholder` (const `"Report::DescriptionPlaceholder"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `EditTextBackgroundColor` | `IReportAppearance.EditTextBackgroundColor` (const `"Report::EditTextBackgroundColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `EmailPlaceholder` | `IReportAppearance.EmailPlaceholder` (const `"Report::EmailPlaceholder"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `HintColor` | `IReportAppearance.HintColor` (const `"Report::HintColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `LabelsPlaceholder` | `IReportAppearance.LabelsPlaceholder` (const `"Report::LabelsPlaceholder"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `SeverityLabelActiveColor` | `IReportAppearance.SeverityLabelActiveColor` (const `"Report::SeverityLabelActiveColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `SummaryPlaceholder` | `IReportAppearance.SummaryPlaceholder` (const `"Report::SummaryPlaceholder"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `TextColor` | `IReportAppearance.TextColor` (const `"Report::TextColor"`) | 2 |
| P6 | H1 report appearance | `com.bugsee.library.contracts.appearance.ReportAppearance` | `VersionColor` | `IReportAppearance.VersionColor` (const `"Report::VersionColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `ActionBarButtonBackgroundClickedColor` | `IFeedbackAppearance.ActionBarButtonBackgroundClickedColor` (const `"Feedback::ActionBarButtonBackgroundClickedColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `ActionBarColor` | `IFeedbackAppearance.ActionBarColor` (const `"Feedback::ActionBarColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `BackgroundColor` | `IFeedbackAppearance.BackgroundColor` (const `"Feedback::BackgroundColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `BottomDelimiterColor` | `IFeedbackAppearance.BottomDelimiterColor` (const `"Feedback::BottomDelimiterColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `DateTextColor` | `IFeedbackAppearance.DateTextColor` (const `"Feedback::DateTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailBackgroundColor` | `IFeedbackAppearance.EmailBackgroundColor` (const `"Feedback::EmailBackgroundColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailContinueActiveColor` | `IFeedbackAppearance.EmailContinueActiveColor` (const `"Feedback::EmailContinueActiveColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailContinueClickedColor` | `IFeedbackAppearance.EmailContinueClickedColor` (const `"Feedback::EmailContinueClickedColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailContinueNotActiveColor` | `IFeedbackAppearance.EmailContinueNotActiveColor` (const `"Feedback::EmailContinueNotActiveColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailSkipBackgroundClickedColor` | `IFeedbackAppearance.EmailSkipBackgroundClickedColor` (const `"Feedback::EmailSkipBackgroundClickedColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `EmailSkipTextColor` | `IFeedbackAppearance.EmailSkipTextColor` (const `"Feedback::EmailSkipTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `ErrorTextColor` | `IFeedbackAppearance.ErrorTextColor` (const `"Feedback::ErrorTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `IncomingBubbleColor` | `IFeedbackAppearance.IncomingBubbleColor` (const `"Feedback::IncomingBubbleColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `IncomingTextColor` | `IFeedbackAppearance.IncomingTextColor` (const `"Feedback::IncomingTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `InputTextColor` | `IFeedbackAppearance.InputTextColor` (const `"Feedback::InputTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `InputTextHintColor` | `IFeedbackAppearance.InputTextHintColor` (const `"Feedback::InputTextHintColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `LoadingBarBackgroundColor` | `IFeedbackAppearance.LoadingBarBackgroundColor` (const `"Feedback::LoadingBarBackgroundColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `LoadingTextColor` | `IFeedbackAppearance.LoadingTextColor` (const `"Feedback::LoadingTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `OutgoingBubbleColor` | `IFeedbackAppearance.OutgoingBubbleColor` (const `"Feedback::OutgoingBubbleColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `OutgoingTextColor` | `IFeedbackAppearance.OutgoingTextColor` (const `"Feedback::OutgoingTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `TitleTextColor` | `IFeedbackAppearance.TitleTextColor` (const `"Feedback::TitleTextColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `VersionChangedBackgroundColor` | `IFeedbackAppearance.VersionChangedBackgroundColor` (const `"Feedback::VersionChangedBackgroundColor"`) | 2 |
| P6 | H2 feedback appearance | `com.bugsee.library.contracts.appearance.FeedbackAppearance` | `VersionChangedTextColor` | `IFeedbackAppearance.VersionChangedTextColor` (const `"Feedback::VersionChangedTextColor"`) | 2 |
| P6 | L1 view hierarchy | `com.bugsee.library.Bugsee` | `captureViewHierarchy` | `Bugsee.CaptureViewHierarchy()` | 2 |
| P6 | K3 MAUI secure view | `com.bugsee.library.Bugsee` | `addSecureView` | `Bugsee.AddSecureView(Android.Views.View)` on the handler's `PlatformView` | 2 |
| P6 | K3 MAUI secure view | `com.bugsee.library.Bugsee` | `removeSecureView` | `Bugsee.RemoveSecureView(Android.Views.View)` | 2 |
| P6 | I1 feedback | `com.bugsee.dotnet.feedback.FeedbackAccess` | `isAvailable` | `FeedbackAccess.IsAvailable()` | 2 |
| P6 | I1 feedback | `com.bugsee.dotnet.feedback.FeedbackAccess` | `show` | `FeedbackAccess.Show()` (false when absent or failed; never throws) | 2 |
| P6 | I1 feedback | `com.bugsee.dotnet.feedback.FeedbackAccess` | `setGreeting` | `FeedbackAccess.SetGreeting(string?)` | 2 |
| P6 | I1 feedback | `com.bugsee.dotnet.feedback.FeedbackAccess` | `setListener` | `FeedbackAccess.SetListener(IFeedbackListener?)` | 2 |
| P6 | I1 feedback | `com.bugsee.library.contracts.feedback.FeedbackListener` | `onNewMessagesReceived` | `IFeedbackListener.OnNewMessagesReceived(IList<string>)` | 2 |
| P6 | I1 feedback | `com.bugsee.library.contracts.feedback.FeedbackListener` | `onNewMessageSent` | `IFeedbackListener.OnNewMessageSent(string)` | 2 |
| P2 | E1 lifecycle events | `com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents` | `AfterFeedbackShown` | `IFeedbackLifecycleEvents.AfterFeedbackShown` (const) | 2 |
| P2 | E1 lifecycle events | `com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents` | `BeforeFeedbackShown` | `IFeedbackLifecycleEvents.BeforeFeedbackShown` (const) | 2 |

Notes for phase (b):

- `LogException(Throwable)` and `LogException(Throwable, string domain, int skipFrames)` and `LogUnhandledException(Throwable, IDictionary)` were bound before P1; the new part is the carrier. There is **no completion** on Android (the plan's "completes when the SDK completion fires" is iOS only): complete the `Task` from the facade.
- `Bugsee.AddSecureView(View)` takes the `PlatformView`; the `(Object)` overloads are SDK-internal and removed. Manual secure rectangles are **not** bound (K2 is served by the wrapper registry).
- Feedback: the add-on is reached only through `FeedbackAccess` (Java helper). Its runtime dependencies (Compose, richeditor, AndroidX) are **not** declared by the binding: see "Not verified".
- Span status values are the SDK's constants (`OK`, `ERROR`, `TIMEOUT`, `CANCELLED`, `DEADLINE_EXCEEDED`, `UNKNOWN`), mapped by name; the facade's `BugseeSpanStatus` is extracted from them, not typed.

## iOS

Pins: core 7.1.0 (SPM binary, SHA-256 pinned in `native.json`), feedback 7.1.0 (Swift source at commit `879875ed3b02...`, archive SHA-256 pinned in `versions.json` and `native.json`). A test checks every row against the `ApiDefinition*.cs` selectors (and `native-surface.json`, which `scripts/extract-surface.py --headers-json` keeps equal to the fetched headers).

| Module | Plan row | ObjC type | Selector | C# access | Group |
|---|---|---|---|---|---|
| P2 | A8 read options | `Bugsee` | `getLaunchOptions` | `BugseeNative.GetLaunchOptions()` (`NSDictionary<NSString, NSObject>`) | 1 |
| P2 | A8 read options | `Bugsee` | `getHostLaunchOptions` | `BugseeNative.GetHostLaunchOptions()` | 1 |
| P2 | A5 relaunch | `BGSNetBridge` | `relaunchWithOptions:crashSignals:started:` | `BGSNetBridge.Relaunch(options, crashSignals, started)` (optional: plan default is managed stop + launch) | 1 |
| P3 | C1 event | `Bugsee` | `event:params:` | `BugseeNative.Event(string, NSDictionary?)` | 1 |
| P3 | C2 trace | `Bugsee` | `trace:value:` | `BugseeNative.Trace(string, NSObject)` | 1 |
| P3 | C5 notify | `Bugsee` | `notifyWithTitle:` | `BugseeNative.Notify(title)` | 1 |
| P3 | C5 notify | `Bugsee` | `notifyWithTitle:body:` | `BugseeNative.Notify(title, body)` | 1 |
| P3 | C5 notify | `Bugsee` | `notifyWithTitle:body:severity:` | `BugseeNative.Notify(title, body, severity)` | 1 |
| P3 | C5 notify | `Bugsee` | `notifyWithTitle:body:severity:fields:` | `BugseeNative.Notify(title, body, severity, fields)` | 1 |
| P3 | C5 notify | `Bugsee` | `notifyWithTitle:body:severity:fields:urgent:` | `BugseeNative.Notify(title, body, severity, fields, urgent)` | 1 |
| P3 | C3 app log | `Bugsee` | `log:level:` | `BugseeNative.Log(string, BugseeLogLevel)` (the app's own line; not `log:level:requiresFiltering:`) | 1 |
| P3 | C4 breadcrumb | `Bugsee` | `addBreadcrumb:` | `BugseeNative.AddBreadcrumb(IBGSBreadcrumb?)` (build with `GetExchangeFactory()` then `CreateBreadcrumb(...)`, both below; the types are the protocol interfaces) | 1 |
| P3 | C4 breadcrumb | `Bugsee` | `getExchangeFactory` | `BugseeNative.GetExchangeFactory()` (`IBGSBugseeExchangeFactory`) | 1 |
| P3 | C4 breadcrumb | `BGSBugseeExchangeFactory` | `createBreadcrumb` | `IBGSBugseeExchangeFactory.CreateBreadcrumb()` (`IBGSBreadcrumb`; the SDK stamps it) | 1 |
| P3 | C4 breadcrumb | `BGSBugseeExchangeFactory` | `createBreadcrumbWithTimestamp:category:level:message:type:data:` | `IBGSBugseeExchangeFactory.CreateBreadcrumb(double, string, nint, string, string, NSDictionary<NSString, NSObject>?)` (`IBGSBreadcrumb`) | 1 |
| P3 | K1 blackout | `Bugsee` | `startBlackout` | `BugseeNative.StartBlackout()` | 1 |
| P3 | K1 blackout | `Bugsee` | `endBlackout` | `BugseeNative.EndBlackout()` | 1 |
| P3 | K1 blackout | `Bugsee` | `isBlackout` | `BugseeNative.IsBlackout()` | 1 |
| P3 | J1 spans | `Bugsee` | `startTransactionWithName:operation:` | `BugseeNative.StartTransaction(name, operation)` (`IBGSTransaction`) | 2 |
| P3 | J1 spans | `Bugsee` | `startTransactionWithName:operation:attributes:` | `BugseeNative.StartTransaction(name, operation, attributes)` (`IBGSTransaction`) | 2 |
| P3 | J1 spans | `Bugsee` | `startSpanWithOperation:description:` | `BugseeNative.StartSpan(operation, description)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `Bugsee` | `getActiveSpan` | `BugseeNative.GetActiveSpan()` (`IBGSSpan?`; thread-local in the SDK) | 2 |
| P3 | J1 spans | `BGSSpan` | `setName:` | `IBGSSpan.SetName(string)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `setSpanDescription:` | `IBGSSpan.SetDescription(string?)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `setAttribute:value:` | `IBGSSpan.SetAttribute(string, NSObject)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `setStatus:` | `IBGSSpan.SetStatus(BGSSpanStatus)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `startChildSpanWithOperation:` | `IBGSSpan.StartChildSpan(operation)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `startChildSpanWithOperation:description:` | `IBGSSpan.StartChildSpan(operation, description)` (`IBGSSpan`) | 2 |
| P3 | J1 spans | `BGSSpan` | `spanId` | `IBGSSpan.SpanId` | 2 |
| P3 | J1 spans | `BGSSpan` | `traceId` | `IBGSSpan.TraceId` | 2 |
| P3 | J1 spans | `BGSSpan` | `status` | `IBGSSpan.Status` | 2 |
| P3 | J1 spans | `BGSSpan` | `operation` | `IBGSSpan.Operation` | 2 |
| P3 | J1 spans | `BGSSpan` | `spanDescription` | `IBGSSpan.SpanDescription` | 2 |
| P3 | J1 spans | `BGSSpan` | `attributes` | `IBGSSpan.Attributes` | 2 |
| P3 | J1 spans | `BGSSpan` | `isFinished` | `IBGSSpan.IsFinished()` | 2 |
| P3 | J1 spans | `BGSSpan` | `finish` | `IBGSSpan.Finish()` | 2 |
| P3 | J1 spans | `BGSSpan` | `finishWithStatus:` | `IBGSSpan.Finish(BGSSpanStatus)` | 2 |
| P3 | J1 spans | `BGSTransaction` | `name` | `IBGSTransaction.Name` | 2 |
| P3 | J1 spans | `BGSTransaction` | `isSampled` | `IBGSTransaction.IsSampled()` | 2 |
| P3 | K4 native secure APIs | `BGSNetBridge` | `addSecureView:` | `BGSNetBridge.AddSecureView(UIView)` (main hop) | 2 |
| P3 | K4 native secure APIs | `BGSNetBridge` | `removeSecureView:` | `BGSNetBridge.RemoveSecureView(UIView)` | 2 |
| P3 | K4 native secure APIs | `BGSNetBridge` | `addSecureWebView:` | `BGSNetBridge.AddSecureWebView(NSObject)` | 2 |
| P5 | F1 handled exception | `Bugsee` | `logException:reason:domain:skipFrames:completion:` | `BugseeNative.LogException("DotnetManagedException", reasonJson, domain, skipFrames, completion)` | 1 |
| P5 | F2 unhandled exception | `Bugsee` | `logUnhandledException:reason:completion:` | `BugseeNative.LogUnhandledException(name, reasonJson, completion)` | 1 |
| P6 | H1 report appearance | `BGSNetBridge` | `setAppearanceValue:forName:` | `BGSNetBridge.SetAppearanceValue(NSObject?, string name)` (bounded synchronous main hop; names below) | 2 |
| P6 | H1 report appearance | `BGSNetBridge` | `appearanceValueForName:` | `BGSNetBridge.GetAppearanceValue(string name)` | 2 |
| P6 | H1 report appearance | `BGSNetBridge` | `mainSyncTimeoutSeconds` | `BGSNetBridge.MainSyncTimeoutSeconds` (default 2 s) | 2 |
| P6 | L1 view hierarchy | `BGSNetBridge` | `captureViewHierarchy` | `BGSNetBridge.CaptureViewHierarchy()` (main hop) | 2 |
| P6 | K3 MAUI secure view | `BGSNetBridge` | `addSecureView:` | `BGSNetBridge.AddSecureView(UIView)` on the handler's `PlatformView` | 2 |
| P6 | K3 MAUI secure view | `BGSNetBridge` | `removeSecureView:` | `BGSNetBridge.RemoveSecureView(UIView)` | 2 |
| P6 | I1 feedback | `BGSNetFeedback` | `ensureRegistered` | `BGSNetFeedbackBridge.EnsureRegistered()` (before launch) | 2 |
| P6 | I1 feedback | `BGSNetFeedback` | `isAvailable` | `BGSNetFeedbackBridge.IsAvailable()` | 2 |
| P6 | I1 feedback | `BGSNetFeedback` | `show` | `BGSNetFeedbackBridge.Show()` | 2 |
| P6 | I1 feedback | `BGSNetFeedback` | `setGreeting:` | `BGSNetFeedbackBridge.SetGreeting(string?)` | 2 |
| P6 | I1 feedback | `BGSNetFeedback` | `setHandlersReceived:sent:` | `BGSNetFeedbackBridge.SetHandlers(received, sent)` (both null removes; callbacks on the main queue) | 2 |

Appearance names (P6): `BGSNetBridge.SetAppearanceValue` accepts only `BugseeTheme` property names starting with `report` or `feedback`, extracted into `native-surface.json` section `theme` (the
single source for the facade's name table; each entry has `type`, `readonly`, `deprecated`). Writable colours (`UIColor`): `feedbackBackgroundColor`, `feedbackBarsColor`, `feedbackCloseButtonColor`, `feedbackEmailBackgroundColor`, `feedbackEmailContinueActiveColor`, `feedbackEmailContinueNotActiveColor`, `feedbackEmailSkipColor`, `feedbackIncomingBubbleColor`, `feedbackIncomingTextColor`, `feedbackInputBackgroundColor`, `feedbackInputTextColor`, `feedbackNavigationBarColor`, `feedbackOutgoingBubbleColor`, `feedbackOutgoingTextColor`, `feedbackTitleTextColor`, `reportBackgroundColor`, `reportCellBackgroundColor`, `reportNavigationBarColor`, `reportPlaceholderColor`, `reportTextColor`, `reportVersionColor`. Writable strings (`NSString`): `reportDescriptionPlaceholder`, `reportEmailPlaceholder`, `reportLabelsPlaceholder`, `reportSummaryPlaceholder`.
`reportSendButtonColor` and `reportCloseButtonColor` are deprecated by the SDK ("Not applied") and flagged in the fixture. Android names are in `ReportAppearance` / `FeedbackAppearance`
(prefix `Report::` / `Feedback::`); the two platforms' name sets differ, which is why the facade keeps a per-platform table and no-ops an absent name (plan 2.H).

Notes for phase (b):

- Everything that touches UIKit is inline on the main thread and an asynchronous hop otherwise (`show`, `captureViewHierarchy`, secure views, `relaunch`). Appearance is the only synchronous hop and it is **bounded** (`MainSyncTimeoutSeconds`, default 2 s): `SetAppearanceValue` returns `false` when the main thread did not run it in time (a queued set still lands later) or when the name is rejected.
- **Use the protocol interfaces, never the classes.** `BGSSpan`, `BGSTransaction`, `BGSBreadcrumb` and `BGSBugseeExchangeFactory` also exist as generated classes whose members all throw `You_Should_Not_Call_base_In_This_Method`; the runtime hands out the working proxy only for a declared `I...` type, so every signature in the binding uses `IBGSSpan`, `IBGSTransaction`, `IBGSBreadcrumb`, `IBGSBugseeExchangeFactory` and so must you (a test rejects a protocol class in any signature). Still typed as the class and therefore **known-broken, pre-existing, outside P1**: `BGSWrapperChannel`, `BGSReportContract`, `BGSAttachmentContract` (listed in `ProtocolTypeUsageTests.KnownBrokenPreExisting`).
- Span handles are protocol proxies (`IBGSSpan`): the SDK returns a shared no-op singleton when APM is off, so every call is safe; the SDK's active span is per thread, so pass parents explicitly (plan J1 design).
- Exceptions: the completion is called on simulators too (nothing is filed there). The carrier is the name `DotnetManagedException` with the JSON document as the reason.
- Feedback: call `EnsureRegistered()` **before** launch; the glue holds the listener (the add-on holds it weakly). The managed callbacks you pass stay alive as long as the glue holds the listener.
- `BGSNetBridge.Relaunch` exists so the native join/cancel semantics are available; the plan's default stays managed stop then launch (open question 5, P2).

## Hold pairing and the manifest (P1 owns the test and the manifest; P2 owns the call)

`ProviderTests.HoldIsNeverOnWithoutAManagedCallerThatReleasesIt` is now enforced in **both** directions (`HoldPairingProblem`): a manifest hold without a managed
`DotNetWrapper.NotifyWrapperReady()` caller fails (recordings stay black forever), and a caller without the hold fails (the privacy window stays open). Today there is no caller and no hold, so it passes.
P2's change that makes `AndroidWrapperNative.NotifyWrapperReady()` call the binding must add, in the same change, inside `<application>` of
`src/Bugsee.Android.Bindings/Native/AndroidManifest.xml`:

```xml
<meta-data android:name="com.bugsee.wrapper-hold" android:value="true" />
```

(`com.bugsee.wrapper-hold` is the SDK's own key; a test finds it in the pinned core classes.) The opt-out for an app is the `tools:replace` override documented in the Android binding document ("Startup hold"). `notifyWrapperReady` is idempotent, sticky if it comes before launch, and a no-op when no hold was requested.

## Not verified

- **No device or emulator run** of any new member. Nothing here proves the SDK accepts a span, an appearance change, a notification, a managed-exception carrier, or the feedback UI at run time.
- **The managed-exception carrier's backend route**: the class keeps the previous SDK's name and package (`com.bugsee.library.DotnetManagedException`), assumed from the old C# namespace `Com.Bugsee.Library`; that the 7.x backend still recognises it is facade plan open question 1 (P5).
- **Android feedback runtime dependencies** (androidx core-ktx 1.10.1, appcompat 1.6.1, lifecycle-runtime-ktx 2.6.2, material 1.13.0, richeditor-compose 1.0.0-rc13, compose-bom 2024.02.00) are not declared and not resolved in a .NET app; the current Xamarin.AndroidX packages target newer Android APIs than the net8.0-android 34 workload.
- **iOS feedback in an app**: the add-on was built into `BugseeFeedbackNet.xcframework` and the glue was tested on the host against a stub; no app linked or ran it (load order of the auto-register shim, static dead-stripping).
- **Appearance on a device**: the glue sets properties by key-value coding on `BugseeTheme`; the host test uses a stub theme. That the real theme applies the value to the report screen is unobserved. Xcode 27.1 was the only Xcode available (CI uses 26.6).
- **The Android carrier's stack trace**: the JVM captures frames at construction; whether the SDK should group on them or on the managed frames is P5's decision.
- The two feedback bindings projects are **not in `Bugsee.Next.sln`** and `src/Bugsee.Feedback` does not reference them yet (files owned by G0 and P6): see `p1-requests.md`.

## Test evidence

- Android: `tests/Bugsee.Android.Bindings.Tests` (65 tests): `FacadeAdditionsTests` (members and types from `api.xml.fixed`), the carrier on a host JVM (7 harness checks) and by source, `ProviderTests` (hold pairing, both directions, with a mutation), `FeedbackBindingTests` (pins, SHA-256, trimmed surface, `FeedbackAccess` on a host JVM, 14 checks), `FacadeConsumptionDocTests` (this document).
- iOS: `tests/Bugsee.iOS.Bindings.Tests` (122 tests): selectors against `native-surface.json`, the docs against the definitions, glue source rules, the glue on the host against a stub SDK (`glue-host-tests/harness.m`: hops, bounded appearance, relaunch options) and against a stub add-on (`Bugsee.Feedback.iOS.Bindings/glue-host-tests/harness.m`), the feedback pins and scripts, and (when built) the exports of `BugseeFeedbackNet.xcframework`.
- Mutations recorded in the green commit messages: relaunch call outside the hop, wait forever in the appearance hop, any property name accepted, listener not retained, `show` without the hop, no try/catch in `FeedbackAccess`, a log line in the carrier, a performance internal bound, an unpaired hold caller.
- Verified with `DOTNET_ROOT` on SDK 8.0.428 after the forward-declaration fix: `dotnet build Bugsee.Next.sln -c Release` 0 warnings, 0 errors; `dotnet test Bugsee.Next.sln -c Release` all pass; `src/Bugsee.iOS.Bindings`, `src/Bugsee.Feedback.iOS.Bindings`, `src/Bugsee.Feedback.Android.Bindings` and `src/Bugsee` built directly, 0 warnings, 0 errors. Correction: commits 738d871 and 803d2ec were reported green on text-only tests while the iOS binding did not compile (18 CS0246: used `I<Protocol>` types lacked forward declarations); `EveryUsedProtocolInterfaceIsForwardDeclared` now guards that.
- Native prerequisites for a fresh checkout: `src/Bugsee.iOS.Bindings/scripts/fetch-native.sh` then `build-glue.sh`; `src/Bugsee.Feedback.iOS.Bindings/scripts/fetch-feedback.sh` then `build-feedback.sh` (needs the core fetched first, Xcode).

## Out-of-scope edit

This is an out-of-scope edit: P1 changed `src/Bugsee/Platforms/iOS/BindingChannelNative.cs` (G0/P2 file) in 738d871: `IBGSBreadcrumb` instead of `BGSBreadcrumb`, and a cast to `NSObject` for `SetValueForKey`. It cannot stay source-compatible, because the old class typing was a real runtime cast bug (see `p1-requests.md` row 0). The owner has not yet agreed; the request is recorded there.
