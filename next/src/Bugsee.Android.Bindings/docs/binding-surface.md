# Android binding surface

Project: `src/Bugsee.Android.Bindings` (net8.0-android). Pins: Android SDK **7.7.0** (core and NDK), read from
`${BugseeAndroidSdkVersion}` in `build/Versions.props`, which `tests/Bugsee.Tests` ties to `versions.json`.

`Transforms/Metadata.xml` removes every package, then keeps only what is listed here. The test project
`tests/Bugsee.Android.Bindings.Tests` compares this document with the generator's trimmed `api.xml.fixed`, so a
type or member added to one and not the other fails the build.

Two rules shaped the list:

1. The wrapper's own exchange with the SDK (logs, network events, breadcrumbs, lifecycle events, `requestData`, secure
   rectangles, report handlers) goes **only** through the object registered with `Bugsee.setWrapper`, never
   through the public `Bugsee.*` methods. The registered object is the Java adapter `DotNetWrapper`.
2. The customer-facing layer forwards to the **public** `Bugsee.*` API. That is the `Bugsee` class below.

## What is built here

| Piece | Where | Why |
|---|---|---|
| Core + NDK artefacts | `Bugsee.Android.Bindings.csproj` item `BugseeMavenAar` (both listed), downloaded from Maven Central to a `.partial` name, verified against the SHA-256 pinned in `maven-pins.json` (independent of the origin; see "Download integrity" below) and Central's own `.sha1` (corruption only), then moved into place | NDK is a separate artefact; core alone builds green and silently loses every native crash (workbook 1.2). No local-repository resolution, no snapshots (1.1.4). The `AndroidMavenLibrary` item is not in the net8 workload (34.0.154), hence the explicit download target. |
| `DotNetWrapper` (Java) | `Java/com/bugsee/dotnet/wrapper/` | The one `BugseeWrapper` registered with the SDK. Java 8 default methods and a callback proxy in generated C# is the generator risk the Android sync report names; a thin Java adapter removes it and lets the SDK's calls be answered natively before a managed runtime exists. |
| `WrapperDelegate` (Java interface) | same | The only thing C# implements: four methods, non-generic. |
| `DotNetWrapperInitProvider` | same + `Native/AndroidManifest.xml` | Registers the wrapper from `onExtensionCreate()` at `android:initOrder="200"` (core provider is 100), before `Application.onCreate` (workbook 2.2). |
| `DotnetManagedException` (Java) | `Java/com/bugsee/library/` | The managed-exception carrier for `Bugsee.logException` (facade F1, P5). Package `com.bugsee.library` and the name are the previous SDK's. Not logged, no cause, a null reason is an empty message. |
| `WrapperIdentity.TYPE` | `WrapperIdentity.java` | The ONE spelling of the wrapper type string (2.4.3). |
| `WrapperVersion.VERSION` | generated at build from `<BugseeWrapperVersion>` in the csproj | Compile-time constant registered natively (2.4.1); the Java source holds no copy. |
| AAR packaging | `_BugseeBuildWrapperAar` target | `javac` against the core classes, then zipped with the manifest and a consumer ProGuard file into `dotnet-wrapper.aar`. The net8 class library writes a stub manifest for its own AAR, so the provider declaration has to travel in an AAR of our own to be merged into the app. Checked by building a scratch app (see Verification). |

### Provider naming

`DotNetWrapperInitProvider` does not match `^.*\.Bugsee[A-Za-z0-9_]+InitProvider$` (the pattern Gradle plugin releases
up to 4.0.6 strip) and is not one of the nine exact names the plugin's `ExtensionSpec.KNOWN` strips from 4.0.7 on
(read from plugin tag v4.1.1). The workbook says the regex applies to every plugin version; the Android sync report
shows it was removed in 4.0.7. Both rules are tested.

### Download integrity

The AARs are fetched from Maven Central only. `maven-pins.json` (committed in this project, keyed by the SDK version in
`versions.json`) holds the expected SHA-256 of `bugsee-android` and `bugsee-android-ndk`. Central serves only `.sha1`
(and `.md5`) for these artefacts, no `.sha256`; the SHA-256 values were computed once from a download and the SHA-1 of
the same bytes matched Central's. Central's `.sha1` comes from the same origin as the AAR, so it detects corruption but is
not a pin; the committed SHA-256 is. Each download goes to `<name>.aar.partial`, is verified, and only then moved into place;
a cached file is re-verified on every build. Any mismatch deletes the file (and its `.sha1`) and fails with a hint to run the
build again, so an interrupted or tampered download heals on the next build instead of failing until `obj/` is deleted. A
version with no pin entry fails the build, and tests fail if the pinned version has no entry, if stale versions linger, or if
the cached AARs disagree with the pins. Moving the SDK pin means: download both AARs, compare with Central's `.sha1`, add
the new version's entry.

### Startup hold (`com.bugsee.wrapper-hold` + `onWrapperReady()`): decision

**Decision: the hold is ON by default. Current state: OFF, until the facade lands.** The shipped manifest does not yet
carry `com.bugsee.wrapper-hold=true`, because nothing in `next/src/Bugsee` calls `DotNetWrapper.notifyWrapperReady()`
yet, and with the hold on and no release every recording stays black. `ProviderTests` enforces the pairing mechanically:
it fails if the manifest declares the hold while no managed C# source contains a call to `notifyWrapperReady` (comments and string literals are stripped first, so a TODO mention does not count), and fails if a caller
exists while the hold is absent. So the facade change that adds the call is the one that adds the meta-data. With the hold
on, the SDK blacks out every display (video, touches, view hierarchy, screenshots) from the first frame until
`channel.onWrapperReady()`, which closes the privacy window before the managed side has published its secure rectangles.

- **Pairing (enforced both ways by `ProviderTests.HoldIsNeverOnWithoutAManagedCallerThatReleasesIt`):** the manifest hold and the
  managed `DotNetWrapper.NotifyWrapperReady()` call are one change. Hold without a caller fails (permanently black recordings);
  a caller without the hold also fails (the privacy window stays open). The module that wires the call (P2, plan A14) adds, in the
  same change, inside `<application>` of `Native/AndroidManifest.xml`:
  `<meta-data android:name="com.bugsee.wrapper-hold" android:value="true" />`. The key is the SDK's own (a test finds it in the
  pinned core classes). P1 reviews that manifest line; nothing else in this project changes.
- **Release:** the managed layer will call `DotNetWrapper.notifyWrapperReady()` once its secure rectangles are published
  (not implemented yet). The call is idempotent, sticky if it comes before launch, and a no-op when no hold was requested.
- **When recording would stay black** (the hold is never released): the managed side never reaches the call. For example the
  managed init throws or is trimmed away, the process crashes before it, or the app declares the package but never starts
  the .NET SDK. Another case is a second process (`android:process`) that loads the provider but never runs the .NET SDK: the
  hold applies there too. The SDK logs a warning (tag `Bugsee`) after 15 s.
- **Opting out** (once the hold ships on): an app that does not want the hold overrides the entry in its own `AndroidManifest.xml`:
  `<meta-data android:name="com.bugsee.wrapper-hold" android:value="false" tools:replace="android:value" />`
  (or `tools:node="remove"`), with `xmlns:tools="http://schemas.android.com/tools"` on the manifest element.
  A managed switch (an option that releases the hold early, and an MSBuild property that sets the placeholder at build
  time) belongs to the facade and packaging phase; it is not built yet.
- **Why on:** leaving it off exposes everything the managed side would have marked secure until the first
  `publishSecureRectangles`. The public secure-view methods are deliberately not bound (see below).

### Registration, threads, privacy: how the adapter behaves

Implemented in `DotNetWrapper.java` and exercised on a host JVM by `WrapperBehaviourTests` (see Verification).

| Workbook | Behaviour |
|---|---|
| 3.2 / 3.3 | `getContext()` keeps only String to String entries and drops the rest; type, version and build are never empty (`"unknown"`). The build is `"unknown"` until the runtime refines it. |
| 4.2 / 4.3 | The lifecycle prefix is removed once, natively; it is derived from the SDK's own `LifecycleEvents` constant, not typed. A name without the prefix, or one the wrapper has never heard of, is forwarded unchanged. |
| 5.1.1 | `onWrapperChannelAvailable` stores the channel in a static volatile field and returns. The managed side reads `DotNetWrapper.getChannel()` on every use, so a superseded channel is never kept. |
| 7.1 | `requestData` answers `null` natively for any type but the view hierarchy (`DataRequestTypes.VIEW_HIERARCHY`), and with no delegate. A second reply is dropped. A throw answers `null`. A native watchdog answers `null` after 400 ms if the delegate has not replied (the SDK itself answers `null` 500 ms after `requestData` returns, `ViewHierarchyBuilder.requestAdditionalData`, so this is a backstop independent of the main looper that trades about 100 ms of managed budget for that independence). It is armed before the delegate call, holds no lock, and a later managed reply is a no-op because the reply is once-guarded. |
| 8.1.1 / 8.1.2 | Report handler hooks never call into .NET when `isTerminating` is true, no delegate is attached, or the call is on the SDK's bounded early-crash-recovery path (thread `bugsee-report-handler-bounded` or the main looper; the SDK caps it at 3 s, does not await the completion, and may run it inline in `Application.onCreate`, where an in-code launch has already attached a delegate). The thread name is SDK-internal and is read from the pinned classes.jar by a test. The completion is run exactly once whatever happens: a throw completes it, and so does a native watchdog (thread `bugsee-dotnet-watchdog`, never main) 20 s after a hook was handed to managed code that has not completed. 20 s is chosen from the documented live-path budgets (`ReportHandlerCallbackTimeout` default 30 s per handler, 60 s for the wrapper-plus-application chain; `ReportHandler` Javadoc, sync report 8.1): below the per-handler timeout, leaving the application handler 40 s of the chain. If the embedder lowers the option, the SDK's timer simply fires first. The 30 s/60 s figures are documented, not measured on a device. A late managed completion is a no-op. |
| 6.4 | Secure rectangles are held Java-side as immutable per-display snapshots; `getSecureRectangles` is a map read with no managed call (it runs on the capture thread). C# publishes with `publishSecureRectangles(display, int[])`; the array is copied. |
| 1.6 | The only log line is `"<operation> failed: <exception class name>"`. No exception message, no value. A test throws an exception with a marker message and checks it never appears in the log. |

## Bound types (one line each)

Every type here appears in the trimmed API. `Bugsee` is further trimmed to the members in the next section.

| Type | Why it is bound |
|---|---|
| `com.bugsee.dotnet.wrapper.DotNetWrapper` | Managed-facing handle of the adapter: instance, channel getter, delegate setter, identity refinement, secure-rectangle publishing, ready signal. |
| `com.bugsee.dotnet.wrapper.WrapperDelegate` | The four-method interface C# implements for lifecycle, view hierarchy and report handler hooks. |
| `com.bugsee.library.DotnetManagedException` | Hand-written carrier (Java/): the Throwable a managed exception travels in to `logException` (facade F1); message is the managed JSON document, nothing else. Same name and package as the previous SDK. |
| `com.bugsee.library.Bugsee` | Public API the customer-facing layer forwards to (members below). |
| `com.bugsee.library.contracts.appearance.Appearance` | Return of `Bugsee.getAppearance` (facade H1, group 2): `setColor`/`getColor`/`setString`/`getString` by name; `toMap` is bound with it. |
| `com.bugsee.library.contracts.appearance.ReportAppearance` | The SDK's own report appearance names (`Report::TextColor`, ...), constants only, so the facade's name table is extracted from the SDK and not typed (design rule 7). |
| `com.bugsee.library.contracts.common.Callback1` | Completion callback of `launch`, `relaunch`, `upload`, `deleteCollectedDataOnDevice` and the filters' answer. |
| `com.bugsee.library.contracts.common.DataRequestResultCallback` | Reply handle `WrapperDelegate.requestData` receives. |
| `com.bugsee.library.contracts.exchange.Breadcrumb` | The wrapper builds and submits these through the channel; also what the breadcrumb filter sees. |
| `com.bugsee.library.contracts.exchange.Breadcrumb.Level` | Breadcrumb level (the SDK's own values; nothing re-typed). |
| `com.bugsee.library.contracts.exchange.BugseeExchangeFactory` | Only way to construct `Breadcrumb` and `NetworkEvent` values; used to build them, not to submit them. |
| `com.bugsee.library.contracts.exchange.Event` | Base of the event types (timestamp). |
| `com.bugsee.library.contracts.exchange.EventFilter` | What the public filter setters take; C# implements it for the managed filters. |
| `com.bugsee.library.contracts.exchange.LogEvent` | What the log filter sees and edits. |
| `com.bugsee.library.contracts.exchange.NetworkDataSanitizer` | Return type of `getDefaultNetworkSanitizer`: the SDK's built-in redaction, which a native network filter replaces, so the filter calls it first (measured on a device). |
| `com.bugsee.library.contracts.exchange.NetworkEvent` | What the wrapper submits through the channel and the network filter edits. |
| `com.bugsee.library.contracts.exchange.NetworkEvent.NetworkBodyAbsenceReason` | Field of `NetworkEvent`. |
| `com.bugsee.library.contracts.exchange.NetworkEvent.NetworkEventStage` | Field of `NetworkEvent`; request lifecycle stage. |
| `com.bugsee.library.contracts.exchange.NetworkEvent.WebSocketEventType` | Field of `NetworkEvent`. |
| `com.bugsee.library.contracts.internal.BugseeWrapperChannel` | The channel the wrapper submits through: `log` (with timestamp), `currentTimeMillis`, `addNetworkEvent`, `addBreadcrumb`, `onWrapperReady`. |
| `com.bugsee.library.contracts.internal.LogSource` | Source argument of the channel's `log`. |
| `com.bugsee.library.contracts.lifecycle.BugseeStatus` | Return of `Bugsee.getStatus`. |
| `com.bugsee.library.contracts.lifecycle.LifecycleEventListener` | What `setLifecycleEventsListener` takes (the app's own listener, separate from the wrapper hook). |
| `com.bugsee.library.contracts.lifecycle.LifecycleEvents` | The SDK's event-name constants, for the managed layer to compare against instead of typing names. |
| `com.bugsee.library.contracts.options.CrashSignals` | NDK artefact. Crash-signal bitmask constants; the launch options must set the signals explicitly (README decision). |
| `com.bugsee.library.contracts.options.IssueSeverity` | Argument of `notify`-style reporting calls and `Report.setSeverity`. Values come from the SDK. |
| `com.bugsee.library.contracts.options.IssueType` | `Report.getType`. |
| `com.bugsee.library.contracts.options.LogLevel` | Argument of `Bugsee.log` and the channel's `log`. |
| `com.bugsee.library.contracts.options.NdkOptions` | NDK artefact. Holds the `capture.crash-signals` option key, extracted rather than typed. |
| `com.bugsee.library.contracts.options.OptionsContainer` | Return of `Bugsee.getLaunchOptions` (facade A8): read side only (`toMap`, `hasOption`, `getDefaults`); the generic `getOption<T>`, Parcelable and serialisation members are removed. |
| `com.bugsee.library.contracts.options.ReportOptions` | 7.7.0. Keys of the per-call options map (`domain`, `skipFrames`, `videoIncluded`), extracted from the SDK. Replaces the deprecated `reporting.ExceptionOptions` (no new keys). Bound so the keys are never retyped; nothing sends the map yet |
| `com.bugsee.library.contracts.options.Options` | The `com.bugsee.option.*` keys (workbook 9.1), extracted from the SDK. |
| `com.bugsee.library.contracts.performance.Span` | A span handle (facade J1, group 2): fluent setters, child spans, `finish`; the wrapper registry owns the lifetime. |
| `com.bugsee.library.contracts.performance.SpanStatus` | The SDK's span status values (OK, ERROR, TIMEOUT, CANCELLED, DEADLINE_EXCEEDED, UNKNOWN), mapped by name, never retyped. |
| `com.bugsee.library.contracts.performance.Transaction` | Root span returned by `startTransaction` (`getName`, `isSampled`). |
| `com.bugsee.library.contracts.reporting.Attachment` | Return of `Report.addAttachment`. |
| `com.bugsee.library.contracts.reporting.Report` | `createReport`, `upload(Report)` and what report handlers edit. |
| `com.bugsee.library.contracts.reporting.ReportCreationListener` | Argument of `createReport`. |
| `com.bugsee.library.contracts.reporting.ReportHandler` | Argument of `setReportHandler` (the app's own handler; the wrapper's hooks are on the adapter). |

## Bound members of `Bugsee`

`launch` (Context overloads only), `stop`, `relaunch`, `deleteCollectedDataOnDevice`, `getLaunched`, `getStatus`,
`getHostLaunchOptions`, `getSdkVersion`, `getSdkBuild`, `setUserIdentifier`, `getUserIdentifier`,
`clearUserIdentifier`, `setAttribute`, `getAttribute`, `clearAttribute`, `clearAllAttributes`, `getAllAttributes`,
`createReport`, `upload`, `showReportDialog`, `setNetworkEventFilter`, `getDefaultNetworkSanitizer`, `setLogEventFilter`, `setBreadcrumbFilter`,
`setReportHandler`, `setLifecycleEventsListener`, `log`, `logException` (one and three argument forms),
`logUnhandledException`, `addBreadcrumb`, `getExchangeFactory`, `startBlackout`, `endBlackout`, `isBlackout`, `event`, `trace`, `notify`, `getLaunchOptions`, `startTransaction`, `startSpan`, `getActiveSpan`, `getAppearance`, `captureViewHierarchy`, `addSecureView`, `removeSecureView`, `addSecureWebView`, `addSecureActivity`, `removeSecureActivity`, `isSecureActivity`.

Why these: launch/stop/relaunch and the status reads are the lifecycle; identity and attributes are workbook Part 3;
`createReport`, `upload`, `showReportDialog` and the report handler are Parts 8 and 12; the three filter setters are
the user-set filters (the wrapper's own filtering runs in C# before submit and goes through the channel);
`log`/`logException`/`logUnhandledException` are Part 11; `addBreadcrumb` is the customer's breadcrumb;
`getExchangeFactory` only builds values; blackout is a public privacy control a customer will call;
`getSdkVersion`/`getSdkBuild` (7.5.1 and later) feed the wrapper's own diagnostics.
`event`, `trace` and `notify` (all five forms) and `getLaunchOptions` are the public-API forwards of the customer facade
(plan rows C1, C2, C5, A8; module P1, commit group 1). They are customer-facing calls, not wrapper traffic: the wrapper's own
data still goes only through the channel.
Commit group 2 adds `startTransaction` (both forms), `startSpan`, `getActiveSpan` (J1), `getAppearance` (H1), `captureViewHierarchy` (L1) and the
native secure-view family (K3/K4: the `View` forms of `addSecureView`/`removeSecureView`, `addSecureWebView`, and the activity-name forms of
`addSecureActivity`/`removeSecureActivity`/`isSecureActivity`). The `(Object)` overloads of `addSecureView`/`removeSecureView` are removed:
they are SDK-internal. The manual rectangle API (`addSecureRectangle`...) stays unbound: manual rectangles are served by the wrapper registry (K2).

## Deliberately NOT bound

- `BugseeWrapper`, `DataRequestProvider` and `BugseeExtensionInitProviderBase`. Only the Java adapter implements or extends
  them; C# never sees them. This avoids default-method interface implementation in generated C#.
- `Bugsee.setWrapper`. Registration is native only (provider). Managed re-registration is the late-registration trap in workbook 2.1.
- `Bugsee.addNetworkEvent`. A public submit path the wrapper must not use; the wrapper submits through the channel. A customer who
  wants to submit one can be added later.
- `launch(String)` (needs the global context; the Context overloads are kept), and and
  `logException(Throwable, Map)` and `upload(String, String, IssueSeverity, List, Map)` (7.7.0 reads `ReportOptions`: `domain`, `skipFrames`, `videoIncluded`; the former is no longer deprecated). Not bound: the facade has no per-call video option yet (opportunity, docs/sdk-upgrade/7.7.0-7.2.0.md).
- `LaunchResult`, `RelaunchResult`, `StopResult`: no public overload returns them.
- The rectangle half of the secure-area methods (`addSecureRectangle`, `removeSecureRectangle`, `getAllSecureRectangles`, `removeAllSecureRectangles`, `addSecureViews`),
  `getVideoFrameConsumer`, `ext`/`registerExt`, `testCrash`, `onUncaughtException`, `resetVideoCapturePermission`.
  Not needed to forward the workbook's required surface; add each with a line here when the facade needs it.
- `Report.enumerateScreenshots` (needs `Callback2`). `Callback1`'s static helpers and `NOOP`.
- Everything in the NDK artefact except `CrashSignals` and `NdkOptions`: its provider registers itself, and its other classes are internal.
  There are two `NdkOptions` classes; only `contracts.options.NdkOptions` is public API.
- Optional modules (feedback, okhttp, compose, ktor, cronet, leak): out of scope.
- `MultiSerializable` and the `shared.serialization` interfaces: SDK-internal; removed from the types that list them.

## Notes on the generator

- Suppressed codes, in the csproj with reasons: `BG8605`, `BG8606` (class-parse reads every class in the SDK jars and the
  unbound majority reference AndroidX and Kotlin types), `BG8A00` (the metadata file is applied twice; the second pass finds its
  work done). The real matches are asserted against `api.xml.fixed` by the tests.
- No members are renamed: the generator produced usable C# for everything above.
- The build needs a JDK 11 or newer; the net8 Android tooling picked JDK 11 here. Hand-written Java is compiled with `-source 8 -target 8`.

## Verification, and what was not verified

Done here: build of the binding; build of a scratch net8-android app that references it, and inspection of the merged manifest
(our provider at 200, core at 100, NDK provider at 200; the debug APK contains the four NDK libraries and the provider class in dex);
host-JVM run of the adapter's behaviour; the zip- and file-level tests.

Not verified (no device): that the SDK accepts the registration at runtime, that a native crash is reported, that the
provider survives R8 in a release build, what the SDK does with a refined identity after registration (the sync report says
the environment reads the wrapper on demand), and any timing claim.

## Open questions

1. Hold: decided on by default, currently off until the facade calls `notifyWrapperReady()`. Open: the managed early-release option and the MSBuild property (facade and packaging phase).
2. Wrapper type string: decided, lowercase `dotnet` (`WrapperIdentity.TYPE`). iOS `wrapper_info.type` stays upper-case `DOTNET`.
3. `BugseeWrapperVersion` is a placeholder (`0.1.0`) until the package version is defined; it should be fed from there.
4. Attachments: decided 5 per report, 3 MB (3 * 1024 * 1024 bytes, the same constant the unreleased SDK change uses) each. Android 7.7.0 enforces the same limits itself (`addAttachment` returns null past 5 or over 3 MB; a stream is cut off at 3 MB; #867 merged), 7.6.1 enforced neither. The managed layer still enforces them first, so the answer is the same on the 7.5.0 floor and the refusal is reported in one place (a slot reserved for an add the SDK then refuses is given back).
