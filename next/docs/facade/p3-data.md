# P3 Data, privacy, spans (phase a)

Module P3 of the facade plan: rows B1-B2, C1-C6, J1, K1, K2, K4. **Phase (a) only**: managed core, public members, internal seam
interfaces, fakes and unit tests. The Android and iOS seam implementations (phase b) wait for the bindings (module P1); until they
land, every build, including `net8.0-android` and `net8.0-ios`, runs on the neutral implementations described below.
Read `design-rules.md` first; this file only adds what is specific to P3.

Files (all new; nothing owned by another module was edited, `PublicAPI.Unshipped.txt` got additions only):

| Area | Public | Internal | Tests |
|---|---|---|---|
| Data | `Public/Bugsee.Data.cs`, `IBugsee.Data.cs`, `Public/Data/{BugseeBreadcrumb,BreadcrumbLevel}.cs` | `Internal/Facade/Data/*`, `Internal/Facade/Core/FacadeRuntime.Data.cs` | `tests/Bugsee.Tests/Facade/Data/*` |
| Privacy | `Public/Bugsee.Privacy.cs`, `IBugsee.Privacy.cs`, `Public/Privacy/*`, `Platforms/{Android,iOS}/Facade/Privacy/BugseeSecureViews.*.cs` | `Internal/Facade/Privacy/*`, `FacadeRuntime.Privacy.cs` | `tests/Bugsee.Tests/Facade/Privacy/*` |
| Spans | `Public/Bugsee.Performance.cs`, `IBugsee.Performance.cs`, `Public/Performance/*` | `Internal/Facade/Performance/*`, `FacadeRuntime.Performance.cs` | `tests/Bugsee.Tests/Facade/Performance/*` (+ `Fixtures/`) |
| Consumer gate | | | `tests/Bugsee.Consumer.Compile/Probe.{Data,Privacy,Performance}.cs` |

## Public API

All in `namespace BugseePlugin` on `Bugsee` (static) and mirrored on `IBugsee`. None throws; none posts work; every member has a
"Without a native SDK" remark.

### B1 user identifier, B2 attributes
| Member | Behavior |
|---|---|
| `void SetUserIdentifier(string? id)`, `string? GetUserIdentifier()`, `void ClearUserIdentifier()` | `""`/`null` clear (`UserIdentifierMapping`); lone surrogates replaced; works before launch |
| `[Obsolete] string? Email {get;set;}` | alias of the identifier (old name kept) |
| `bool SetAttribute(string name, object value)` | validated by `AttributeValidator` (string <= 1024 UTF-16 units, bool, integer, finite double, magnitude < 2^63); invalid -> `false` + one warning naming `'name'` or `'value'`; accepted values are read back (`AttributeReadBack`, Android float widening declared by the seam) and a value the SDK dropped returns `false` |
| `object? GetAttribute(string)`, `bool GetAttribute<T>(string, out T?)`, `IReadOnlyDictionary<string, object> GetAllAttributes()` | typed get converts numbers only when the conversion is exact (no truncation, no overflow); all-attributes is a copy |
| `bool ClearAttribute(string)`, `bool ClearAllAttributes()` | forward; empty name is rejected locally |

### C1-C5 events, traces, app log, breadcrumbs, notify
| Member | Behavior |
|---|---|
| `bool Event(string name, IDictionary<string, object>? parameters = null)` | payload deep-copied and validated by `PayloadCopier`: strings, bools, finite numbers < 2^63, `IDictionary` with string keys, lists/arrays; at most 16 container levels (a cycle therefore fails), 10 000 values, non-empty keys; a bad payload drops the whole event; the bool means only "validated and handed to the SDK without throwing" (see the note below) |
| `void Trace(string name, object value)` | value is string/bool/number (same validator as attributes) |
| `void Log(string message, BugseeLogLevel level = Debug)` | unknown level (incl. `Invalid`) is recorded as `Info`; app log lines bypass the filters by SDK design |
| `bool AddBreadcrumb(BugseeBreadcrumb crumb)` | properties are read once; `Data` copied like event parameters; level crosses by NAME (`debug/info/warning/error/fatal`, pinned to the channel's `BreadcrumbLevelTable.ManagedNames`) |
| `bool Notify(string title, string? body = null, BugseeSeverityLevel? severity = null, IReadOnlyDictionary<string,string>? fields = null, bool urgent = false)` | title required; severity must be a defined value; fields copied, null values/empty keys reject the call |
| C6 | **No code.** The notification-bar trigger is the option `AndroidLaunchOptions.NotificationBarTrigger` (`reporting.triggers.notification-bar`), owned by the options module (see `p3-data-requests.md`). No push API exists in either SDK |

There is **no native answer** for `Event`, `Trace`, `Log`, `AddBreadcrumb` and `Notify`: on both shipped SDKs they return void (Android `library.api` lines 3, 20-21, 52-56 all return `V`; iOS `Bugsee.h` lines 429-471 and 760 are `+ (void)`). So the public bool of `Event`, `AddBreadcrumb` and `Notify` can only mean
"validated and handed to the SDK without throwing". The phase (b) seam implementations return `true` after a non-throwing call (and let a throw reach the guard), so the docs make no claim the SDK cannot verify (criterion 8). Only `SetAttribute` is read back.

### K1 blackout, K2 manual secure rectangles, K4 native secure views
| Member | Behavior |
|---|---|
| `StartBlackout()`, `EndBlackout()`, `bool IsBlackout`, `[Obsolete] Pause()/Resume()` | forward inline; Pause/Resume are aliases |
| `AddSecureRect/RemoveSecureRect(IBugseeSecureRect)`, `IBugseeSecureRect[] GetAllSecureRects()`, `RemoveAllSecureRects()` | see decision Q4 below; set semantics, insertion order, width/height must be > 0, an app-implemented rect that throws is dropped (fail closed) |
| `BugseePlugin.Platforms.BugseeSecureViews` (platform builds only) | Android: `AddSecureView(View)`, `RemoveSecureView(View)`, `AddSecureWebView(WebView)`, `AddSecureActivity(Type)`; iOS: `AddSecureView(UIView)`, `RemoveSecureView(UIView)`, `AddSecureWebView(WKWebView)`. One-line forwarders to `PrivacyOperations` (null checks, neutral note); they return `false` until phase (b) |

### J1 spans
`IBugseeTransaction StartTransaction(name, operation, attributes?)`, `IBugseeSpan StartSpan(operation, description?)`,
`IBugseeSpan? GetActiveSpan()`; `IBugseeSpan` (`Operation`, `Description`, `Name`, `IsFinished`, `SetName/SetDescription/SetAttribute/SetStatus` returning `this`,
`StartChild`, `Finish(status?)`, `IDisposable`), `IBugseeTransaction : IBugseeSpan`, `enum BugseeSpanStatus { Ok=0, Error, Timeout, Cancelled, DeadlineExceeded, Unknown=5 }`.
Starting never returns `null` and never throws: invalid arguments give a no-op span (`IsFinished == true`); a native start that fails or declines
leaves a managed-only span that still tracks its own state.

## Decisions

**Q8, active span and `await` (plan section 6).** The active span is an `AsyncLocal<ManagedSpan?>` (`SpanContext`), not the native per-thread
active span. Android's `getActiveSpan` is thread-local and iOS's is pthread TLS (the iOS header says so and says it does not survive `dispatch_async`),
and a .NET `await` may resume on another thread. So: `StartTransaction`/`StartSpan` set the active span of the *calling async flow* (a synchronous call, so the caller's
own continuation sees it; a child flow inherits it; a change in a child flow does not leak back); `GetActiveSpan` returns the stored span or, when it is finished,
its nearest unfinished ancestor (so finishing from another flow needs no reset); the native "get active" call is never made; the parent is passed to native
explicitly (`StartChild`) whenever the managed active span has a native handle. `IBugseeSpan.StartChild` never changes the active span. Tests: `SpanTests.TheActiveSpan*`,
`ParallelFlowsKeepTheirOwnActiveSpan`, mutation `ThreadLocal` instead of `AsyncLocal` fails them. Residual risk (device check): when the managed flow has no active span
the native `startSpan` is used, and a native thread-local active span left by an earlier transaction on that thread may parent it.

**Q4, manual secure-rectangle units.** The old SDK passed the integers straight to native: points on iOS (`CGRect`) and **physical pixels on Android** (`Rect`).
The new API is device-independent: dp on Android, points on iOS, origin = top-left of the app window, display 0. They are one owner (`"manual"`) on one lane (`"manual"`) of the
seam's `SecureRegionRegistry`, which the SDK pulls from through the wrapper (the public native `addSecureRectangle` is never used), converted by `SecureRectConverter`
(Android multiplies by the density, iOS does not apply the scale; outward rounding; clamping), so a density change needs no re-adding. The only old usage found in
the repository (`samples/BugseeSampleApp/MainActivity.cs`: `new BugseeSecureRect(10, 20, 100, 50)`) is consistent with dp. **This is a behavior change on Android**
(documented in the XML doc of `AddSecureRect`); [I] it needs the pixel assertion of workbook 10.7 at density != 1 on a device. If another party claims the surface `"manual"`, the
whole set is written again on the next change (test `ARectangleIsReAddedWhenSomeoneElseSupersededTheManualLane`).

**Property named `Text`, not `Message`, on `BugseeBreadcrumb`.** Plan C4 listed `Message`; the existing `RawMessageScannerTests` (rule R1: no `.Message` member access in the library) flagged it,
and the hard rule is "non-exception property not named Message". The public property is `Text`.

**Return types.** `Event`, `AddBreadcrumb`, `Notify` return `bool` (plan); `Trace` and `Log` keep the old `void` signature (plan: "same"). `Start/EndBlackout`, the secure-rectangle members and
`SetUserIdentifier` keep `void`.

**Neutral platform (plain net8.0, also what Android and iOS builds use until phase b).** User identifier, attributes, blackout flag and manual rectangles live in memory
(per `FacadeRuntime`, so tests that override the runtime do not share state); events, traces, logs, breadcrumbs, notify, native-view calls are dropped (`false`) with the one-per-process
neutral warning (`FacadeRuntime.NoteDropped`); spans are managed-only objects that record nothing.

## Native mapping and what phase (b) needs from P1

The seams are `INativeData`, `INativePrivacy`, `INativePerformance` (each file carries a `PHASE (b) SEAM` summary). Phase (b) adds, per platform, one factory file
`Platforms/{Android,iOS}/Facade/{Data,Privacy,Performance}/FacadeRuntime.<Area>.<P>.cs` implementing `partial void Create<Area>Native(...)` (already declared) and a thin class
(conversions only). Names below come from the shipped files: Android `library/api/library.api` 7.6.1 and iOS 7.1.0 headers (`Bugsee.h`, `BGSSpan.h`, `BugseeExchange.h`). *bound* = the facade plan says it is in the
current binding (not re-verified here); **ADD** = P1 must bind it.

| Seam member | Android (`com.bugsee.library.Bugsee` unless noted) | iOS (`Bugsee`) |
|---|---|---|
| `Set/Get/ClearUserIdentifier` | `setUserIdentifier(String)`, `getUserIdentifier()`, `clearUserIdentifier()` - bound | `+setUserIdentifier:`, `+getUserIdentifier`, `+clearUserIdentifier` - bound |
| `SetAttribute/GetAttribute/GetAllAttributes/ClearAttribute/ClearAllAttributes` | `setAttribute(String, Serializable)` (returns `void`: the seam returns `true`, the facade reads back), `getAttribute(String)`, `getAllAttributes()` (`Map`), `clearAttribute(String)`, `clearAllAttributes()` (all `void`) - bound | `+setAttribute:withValue:` (BOOL), `+getAttribute:`, `+getAllAttributes` (nullable `NSDictionary`), `+clearAttribute:` (BOOL), `+clearAllAttributes` (BOOL) - bound |
| `Event` | `event(String, HashMap)` and `event(String)` - **ADD** (seam gives a validated dictionary tree; the binding converts to `HashMap`, null leaves allowed) | `+event:params:` - **ADD** (null leaf -> `NSNull`, or drop; to verify) |
| `Trace` | `trace(String, Object)` - **ADD** | `+trace:value:` - **ADD** |
| `Log` | `log(String, LogLevel)` - bound; cross the level by name (`Error/Warning/Info/Debug/Verbose`) | `+log:level:` - **ADD** (iOS `BugseeLogLevel`: `Error=1` .. `Verbose=5`) |
| `AddBreadcrumb` | `addBreadcrumb(Breadcrumb)`; build it with `getExchangeFactory().createBreadcrumb(long ts, String category, String type, Breadcrumb.Level, String message, Map data)` (factory signature to confirm) - **ADD** `addBreadcrumb`, factory bound; level `Breadcrumb.Level` by constant name `DEBUG/INFO/WARNING/ERROR/FATAL` | `+addBreadcrumb:` - **ADD**; `BGSBreadcrumb` from `createBreadcrumbWithTimestamp:category:level:message:type:data:` (level is an `NSInteger` `BugseeLogLevel`: use the channel's `BreadcrumbLevelTable`; fatal -> error) |
| `Notify` | `notify(String)`, `(String,String)`, `(..., IssueSeverity)`, `(..., Map)`, `(..., Map, boolean)` - **ADD** (pick the overload; `IssueSeverity`: managed `Low` is Android `VeryLow` at 1, see `NativeEnumTable`) | `+notifyWithTitle:` x5 (`body:`, `severity:`, `fields:`, `urgent:`) - **ADD** |
| `StartBlackout/EndBlackout/IsBlackout` | `startBlackout()`, `endBlackout()`, `isBlackout()` - bound | `+startBlackout`, `+endBlackout`, `+isBlackout` - **ADD** |
| `Registry` + `PublishSecureRectangles` | `AndroidPlatformHost.Instance.SecureRegions` and `.PublishSecureRectangles()` (exist, owned by P2) | `IosSecureRectanglesBridge` over the registry the iOS host builds; the SDK pulls `secureRectanglesForDisplay:` through the glue, so `PublishSecureRectangles` may be a no-op there [to verify]. The iOS host must expose its `SecureRegionRegistry` (a getter hook on `IosPlatformHost`, P2 file) |
| `AddSecureView/RemoveSecureView` | `addSecureView(View)`, `removeSecureView(View)` (and `(Object)` overloads) - **ADD** | `+addSecureView:`, `+removeSecureView:` - **ADD** |
| `AddSecureWebView` | `addSecureWebView(WebView)` - **ADD** | `+addSecureWebView:` - **ADD** |
| `AddSecureActivity` | `addSecureActivity(String)` (class name) / `removeSecureActivity(Class)` - **ADD**; a .NET Activity has a generated Java class: use `Java.Lang.Class.FromType(type).Name`, to verify on device | not available: return `false` |
| `Session` | none native; implement as a counter the facade bumps on SDK stop/launch (P2's lifecycle). Until P2 offers it, a per-process constant is acceptable but spans then survive a stop (documented) | same |
| `StartTransaction` | `startTransaction(String name, String operation)` and `(.., Map)` - **ADD** | `+startTransactionWithName:operation:` and `...attributes:` - **ADD** |
| `StartSpan` (no explicit parent) | `startSpan(String operation, String description)` - **ADD** | `+startSpanWithOperation:description:` (child of the native thread-local active span; no-op singleton when none) - **ADD** |
| `StartChild` | `Span.startChildSpan(String op[, String desc])` - **ADD** | `-startChildSpanWithOperation:description:` on the `id<BGSSpan>` / `id<BGSTransaction>` receiver, returning `id<BGSSpan>` - **ADD** |
| `SetName/SetDescription/SetAttribute/SetStatus` | `Span.setName/setDescription/setAttribute(String,Object)/setStatus(SpanStatus)` - **ADD** | `setName:/setSpanDescription:/setAttribute:value:/setStatus:` (BGSSpan.h line 48: `- (id<BGSSpan>)setSpanDescription:(nullable NSString *)description NS_SWIFT_NAME(setDescription(_:))`; the selector is NOT `setDescription:`) on `id<BGSSpan>` - **ADD** |
| `Finish` | `Span.finish()` / `finish(SpanStatus)`; status by constant name from `SpanStatusTable.AndroidName` - **ADD** | `-finish` / `-finishWithStatus:`; status `NSInteger` from `SpanStatusTable.IosValue` - **ADD** |

Span handle: the binding object as the opaque `object`. Android `Span` / `Transaction` are interfaces. On iOS `BGSSpan` is a protocol (`@protocol BGSSpan`) and so is `BGSTransaction`; the start methods return `id<BGSSpan>` / `id<BGSTransaction>`, so P1 must bind them as `[Protocol]` interfaces with an opaque `id<...>` return, not as classes; the facade releases its reference on finish. The native `getActiveSpan` is deliberately **not** needed.
Both span status tables are pinned against files shipped with the SDKs (`SpanStatusTableTests`, fixtures under `tests/Bugsee.Tests/Facade/Performance/Fixtures`).

## Test evidence

Strict red/green per slice; each red commit's message carries the failing line, each green commit the pass counts. (`git log --oneline` on this branch.)

| Slice | Red (failing against stubs) | Green |
|---|---|---|
| B1-B2 | 41 of 47 new tests failed | 715 of 715 `Bugsee.Tests` |
| C1-C3 | 29 failed | 751 of 751 |
| C4-C5 | 17 failed | 772 of 772 |
| K1, K2, K4 | 23 failed | 796 of 796 |
| J1 | 30 failed | 830 of 830 |
| guard tests, probes | red by mutation (below) | 849 (final count in the last commit) |

Mutation testing (scripted, one mutation at a time on the implementation, run against the P3 test namespaces; the runner and logs are outside the repo): about 120 hand-written mutations of
validations, sanitisers, dedupe, publish calls, lane handling, handle release, session check, AsyncLocal, status tables, plus every `Guard.Run`/`Guard.Callback` of the three public files,
`ManagedSpan` and `SpanOperations` removed one at a time, plus every `IBugsee` forwarder replaced by a default. First pass left 19 hand-written and 15 guard mutants alive (and showed that the
nulls-only generic sweep misses most guards, because members reject nulls before the seam); the tests added in the "guard tests" commit killed all but the equivalent mutants listed here:

- `Guard.Run` removed from the public `StartTransaction`, `StartSpan`, `GetActiveSpan`: equivalent, `SpanOperations`/`ManagedSpan` already guard every native call (defense in depth; no seam can make them throw).
- Removing only the `CompareExchange` of `ManagedSpan.Finish`: equivalent, the atomic handle swap that follows is the real once-only gate (removing both is killed by `FinishForwardsTheStatusOnceAndDisposeFinishes`).
- `NeutralPerformance` shared instead of per-runtime: equivalent (stateless).
- Removing the `crumb == null` check of `AddBreadcrumb`: equivalent, the following `Text == null` check rejects the same call with the same warning.
- A removed list-depth check in `PayloadCopier` crashes the test host (stack overflow on the cyclic-list test): detected.

Other gates run: `Bugsee.Tests`, `Bugsee.ApiSurface.Tests -c Release` (139 tests: namespaces, public docs, nullability, IBugsee mirror, TFM parity, S1-S5 source rules, raw-message scanner),
`Bugsee.Consumer.Compile` for all three TFMs (0 warnings, old-style call sites in `Probe.*.cs`), `dotnet build next/Bugsee.Next.sln -c Release`.

## Not verified (no device, no bindings)

- Every native behavior in the table above. In particular: Android float widening and the iOS ~800-character string limit are taken from the sync reports; whether iOS accepts `NSNull` leaves in event params;
  `addSecureActivity` argument form for .NET activities; iOS `PublishSecureRectangles` pull model; the manual-rectangle pixel assertion at density != 1 (Q4).
- The residual native-thread-local parenting of a root `startSpan` (Q8 above).
- That `Platforms/*/Facade/Privacy/BugseeSecureViews.*.cs` behave on a device: they compile for both TFMs (Release, 0 warnings) and forward to the shared core, which is unit-tested; the native call is phase (b).
- Old-SDK usages of manual secure rectangles beyond the one sample (Q4).
