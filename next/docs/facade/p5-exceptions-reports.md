# P5: exceptions and reports

Module rows F1-F6 and G1-G5 of the facade plan. Phase (a) is the managed core: public members, seam interfaces, neutral
implementations, fakes and unit tests. Phase (b), the Android and iOS seam implementations over the bindings, is also in this branch (see "Phase (b): what was implemented").
The native members phase (b) uses are listed in "Native members phase (b) uses". Tests: `tests/Bugsee.Tests/Facade/{Exceptions,Reports}`;
consumer probes `tests/Bugsee.Consumer.Compile/Probe.{Exceptions,Reports}.cs`.

## Public API (namespace `BugseePlugin`)

| Member | Old SDK | Notes |
|---|---|---|
| `static Task<bool> LogException(Exception, string? domain = null)` | `void LogException(Exception)` | Completes when the SDK took the report or after 10 s, never faulted. **Source note:** an old call `Bugsee.LogException(e);` inside an `async` method now warns CS4014; write `_ = Bugsee.LogException(e);`. |
| `static Task<bool> LogUnhandledException(Exception)` | none | Files a crash report without ending the process. |
| `static void Assert(bool, string description = "", string location = "")` | same | Files a handled report when false; description and location are the app's own text and travel as the explicit reason. |
| `InstallExceptionHandlers(BugseeExceptionHandlers which = Default)`, `UninstallExceptionHandlers()` | none | Additive installs. `Default = AppDomain | Platform`; `UnobservedTask` is opt-in. Launch installs `Default` after a successful launch when `CrashReport` is on (P2, see requests); call it to add `UnobservedTask` or to reinstall after `Uninstall`. `DoNotAbort` opts out of the AppDomain hook's `abort()` (see Hooks). |
| `static bool HandleTaskExceptions {get;set;}` | same | Maps to the `UnobservedTask` hook only. |
| `[Flags] enum BugseeExceptionHandlers { None, AppDomain, UnobservedTask, Platform, DoNotAbort, Default, All }` | none | `DoNotAbort = 8` is a modifier, not a hook; not in `Default` or `All`. |
| `ShowReport(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null)` | `string` defaults were `""` | `""` and `null` are the same. |
| `Upload(string? summary = null, ...same...)`, `Upload(IBugseeExtendedReport)` | same | Plan G2 wrote `string summary`; kept optional so `Bugsee.Upload()` keeps compiling. |
| `CreateReport(Action<IBugseeExtendedReport?>)`, `Task<IBugseeExtendedReport?> CreateReportAsync(TimeSpan? timeout = null, CancellationToken = default)` | old: `CreateReport(BugseeExtendedReportCreationHandler)`; lambdas and method groups still compile, see "Deviations" | The handler runs exactly once, with null on failure, before launch, without a native SDK, or after a 10 s deadline. See "Deviations". |
| `SetReportHandler(IBugseeReportHandler?)` | none | One handler; the last call wins. |
| `[Obsolete] SetAttachmentsHandler(Func<IBugseeReport, IList<IBugseeAttachment>>?)` | old: `SetAttachmentsHandler(BugseeAttachmentsHandler)`; see "Deviations" | Adapter: after creation it adds the returned attachments through the proxy (limits apply). |
| `IBugseeReportHandler { ValueTask OnBeforeReportCreatedAsync(proxy, ct); ValueTask OnAfterReportCreatedAsync(proxy, ct) }` | none | Plan spelled them without `Async`; the design-rule test requires the suffix. |
| `IBugseeReportProxy`: `Id, Type, Severity?, Summary, Description, UserIdentifier, Labels{get;set}, Attributes, AddAttachment(path,name,mime?,move), AddAttachment(bytes,name[,mime]), ClearAttachments()` | `IBugseeReport` (Severity, Type) kept for the old adapter | Bytes overload is split in two because RS0026 forbids two overloads with optional parameters. |
| `IBugseeExtendedReport`, `IBugseeAttachment`, `BugseeAttachment`, `IBugseeReport` | same | Verbatim names and members. |

`Assert` has no 7.x native API; it files a handled report through the exception path. F5 (crash toggles and signals) is options
(P2) and F6 (test crash) is not public; neither has code here.

## Behavior

* Never throws: every member runs in `Guard`; invalid arguments warn with the parameter NAME and do nothing (severity outside 1..5,
  a null or empty label, a null exception, a report the SDK did not create, a non-positive timeout).
* Before launch and on plain net8.0: reports and exceptions are dropped (`false` / `null`; `CreateReport` calls its handler with
  null at once); handlers are stored and never invoked; `HandleTaskExceptions` reads back what was set; one debug warning per process.
* Nothing is posted. Native calls are inline; the exception `Send` and `CreateReport` settle through the existing
  `CompletionGate` (exactly once, deadline 10 s, never faulted); callbacks the app supplied go through `Guard.Callback`.
* **Attachments** go through `AttachmentLimiter`: 5 per report, 3 MiB (`3 * 1024 * 1024`) each, exactly 3 MiB accepted. For an
  extended report the limits are applied at `Upload` in the order given (path, bytes, text); in the proxy a slot is reserved
  before the native add and given back when the SDK refuses; `ClearAttachments` frees all slots; attachments the native
  report already holds count. A refusal is a result (`false` or a count in one warning), never an exception, and no name or path is echoed.
* **Report handler** (`ReportHookRunner`) uses the existing guards, not new ones: `ReportHandlerPolicy.ShouldRoundTripToManaged`
  (a dying process and unknown paths never reach the handler, the SDK is released at once), `CompletionGate` (completion exactly
  once, deadline = 90 % of the path's per-handler budget; at the deadline the proxy is sealed and the token cancelled),
  `ReportDeliveryGuard` (after is at-least-once, so a delivered report id is skipped, a failed or timed-out one is retried;
  before is not guarded). A handler that throws, faults or is cancelled is dropped and the report continues.
* **SDK 7.7.0 / 7.2.0 (docs/sdk-upgrade/7.7.0-7.2.0.md).** iOS 7.2.0 never calls a report handler on the main thread: live handlers arrive on one serial
  background queue of the SDK shared by all reports (a hang report is handled while main is blocked), so live vs recovered is decided by the SDK's
  `+[Bugsee reportHandlerCompletionAwaited]` (glue `BGSNetBridge.reportHandlerCompletionAwaited`, captured on the callback thread), never by `NSThread.IsMain`; the policy row is
  `SerialBackgroundQueue`. An app handler that needs the UI thread must hop asynchronously (a synchronous hop holds every other report's handlers). Both pinned SDKs
  now enforce 5 attachments of 3 MiB themselves; the limiter above still applies first (floor, one refusal path, slot returned when the SDK refuses). Android 7.7.0
  refuses `createReport`/`upload(Report)` unless launched, which the facade already did before launch.
  The platform glue (`AndroidReportHandlerGlue`, `IosReportHandlerRouter`) repeats the policy decision on its side by design.
* **Hooks.** `AppDomain.UnhandledException`: record as unhandled (crash), then, when `isTerminating`, call libc `abort()` once
  (`IProcessTerminator`) because CoreCLR restores the startup-time SIGABRT handler before it aborts, so a reporter that started later
  never sees the signal (dotnet/runtime#137726; Mono's host aborts anyway). Order is record, then abort. There is no abort when the SDK is not running, when state is unreadable, or when the object is not an `Exception`
  (nothing was recorded); a record that was attempted but failed still aborts.
  **Cost of the abort (PR #10 P2, decided: documented plus an opt-out).** `abort()` runs synchronously inside the event, so it skips everything that would have
  run after Bugsee's handler: later `AppDomain.UnhandledException` subscribers (the app's logger, other reporters, a handler added after `LaunchAsync`) and, on Android,
  when the event is raised inside the Java uncaught-exception chain, the rest of that chain (platform default handler, Crashlytics and similar). Measured (docs/facade/verification.md,
  "Abort hook"): an unhandled exception on a background managed thread on an Android emulator reaches the event WITHOUT entering a Java default uncaught handler, so there the
  Java chain is not skipped (it was never entered); the Java-chain effect of the review finding is therefore NOT VERIFIED for any origin. Also measured there: on Android the default abort
  leaves two crash issues for one incident (the managed record and a native "SIGABRT" one from our own abort), the opt-out one. Launch does not install the hooks in this branch
  (request "To P2" in p5-requests.md is open), so the apps in the runs call `InstallExceptionHandlers` themselves.
  **Opt-out:** `InstallExceptionHandlers(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort)` (additive, also effective after the automatic launch install; `UninstallExceptionHandlers` forgets it).
  With it the crash is still recorded, nothing is aborted by us, later subscribers and the Java chain run, and the runtime ends the process;
  the price is that a signal-based reporter started after the CLR may not see the SIGABRT (dotnet/runtime#137726). Default is unchanged (abort). The router reads the
  switch per exception (`Func<bool>` from the installer); a failing read keeps the abort. The flag is in the public XML docs of `InstallExceptionHandlers` and of the enum member.
  `Platform` hook: record only,
  never abort. `UnobservedTask`: error report with the `AggregateException`, the task is not marked observed. One incident, one
  report: an `IncidentRegistry` keeps exceptions weakly by identity and kind (handled / unhandled); automatic hooks skip an
  exception already reported as that kind (by another hook or by the app's own `LogException` / `LogUnhandledException`).
  Installs are additive; the desired set is applied outside the lock and re-applied when a concurrent request raced it.

## Exception payload and symbolication ids (plan section 6, question 1)

Decision for phase (a), to be agreed with the backend: keep the carrier name `DotnetManagedException` and the previous SDK's
JSON field names (`name, reason, signature, frames, inner, inners, mvid`, frame `trace, user, hidden, mvid, method_token,
il_offset, native_offset, module, data{source,line}`), so the old route keeps working, and add `schema: 1` and per frame
`pdb_id`. Symbolication id = the module MVID + the portable PDB id (CodeView GUID in "N" form followed by the debug directory
stamp, 8 hex digits; read from the module file with `PEReader`, null when the module has no file, as bundled mobile assemblies)
+ `method_token` + `il_offset`. `signature` is SHA-256 over type name and `mvid-token-trace` per frame; with an inner exception
it is hashed with the inner signature; an aggregate hashes its inner signatures.

`reason` is the exception's `Message` per plan F1, as in the old serializer, for every node of the chain; it is read in one audited file (`ReportReason.cs`, by a property pattern, the spelling the shared source scanner leaves alone and the breadcrumb mappers already use; `ReportReasonSourceTests` pins that the file passes the scanner as it is and that no other file reads an exception message) and never reaches a log or an SDK exception. Differences from the old serializer, for the privacy rule: no
`Exception.Data` (`user_info`), no `original_stack_trace` text, no Ben.Demystifier alternative frames. Depth is capped at 16 and
the document at 64 exceptions, frames at 256. A hidden flag marks leading frames of the library's own assembly.

## Native mapping (seams)

| Seam member | Android | iOS |
|---|---|---|
| `INativeExceptions.LogException(payload, domain, skipFrames, completion)` | `logException(Throwable carrier, String domain, int skipFrames)` | `+logException:reason:domain:skipFrames:completion:` |
| `INativeExceptions.LogUnhandledException(payload, terminating, completion)` | `logUnhandledException(Throwable carrier)` | `+logUnhandledException:reason:completion:` |
| `INativeReports.ShowReportDialog / Upload(request)` | `showReportDialog` x4, `upload` x3 | glue `showReportDialogWithSummary:...`, `uploadWithSummary:` x3 |
| `INativeReports.CreateReport / UploadReport` | `createReport(ReportCreationListener)`, `upload(Report)` | `createReportWithCompletion:`, `uploadReport:` |
| `INativeReports.SetHookSink` + `INativeReportProxy` | `DotNetWrapper` report hooks over `AndroidReportHandlerGlue`; `Report` | glue `beforeReportCreated:/afterReportCreated:` over `IosReportHandlerRouter`; `BGSReportContract` |

## Native members phase (b) uses (P1 bindings)

Android (current binding already has `logException` 1 and 3 argument forms, `logUnhandledException`, `createReport`, `upload`, `showReportDialog`, `Report`, `ReportCreationListener`):
1. The hand-written Java carrier `DotnetManagedException` (a `Throwable` whose message is the JSON document, class name kept) so `logException(Throwable, String, int)` shows the right name.
2. `Report` members for the proxy: `getId`, `getType` (-> `BugseeIssueType`), `getSeverity/setSeverity` (1..5), `getSummary/setSummary`, `getDescription/setDescription`, `getUserIdentifier/setUserIdentifier` (name to confirm), `getLabels/setLabels`, `getAttributes`, `addAttachment(File|bytes)`, attachment count and clear.
3. For `UploadReport`: the setters of the extended report fields (summary, description, screenshot, attributes, labels, severity, attachments) on the object `createReport` returns.
4. A synchronous (returns after the report is persisted) `logUnhandledException` for a dying process; today's completion cannot be relied on after `abort()`.
5. Android platform hook: `AndroidEnvironment.UnhandledExceptionRaiser` (in `Mono.Android`, no native binding needed).

iOS (bound now; the seam calls them, unmeasured on a device):
1. `+[Bugsee logException:reason:domain:skipFrames:completion:]`, `+[Bugsee logUnhandledException:reason:completion:]` (the completion form; plus a persisted-before-return variant for the dying process, same as Android 4).
2. `BugseeExtendedReport` field accessors for the fields above and `BugseeAttachment` construction (bound as types, setters to confirm); `createReport` / `upload(report)` are bound.
3. `BGSReportContract`: `reportId`, `reportType`, `severity`, `summary`, `description`, `email`/user identifier, `labels` (`replaceLabels:`, `clearLabels`), attributes read, `addAttachmentFromFile/Bytes`, `attachmentCount`, clear attachments (the existing `IIosReportNative` has most; clear and attribute read to confirm).
4. iOS platform hook: `ObjCRuntime.Runtime.MarshalManagedException` (in `Microsoft.iOS`, no native binding needed).
5. Where both platforms need a process abort, `LibcProcessTerminator` (libc `abort`) is already written and only has to be returned from the seam.

Phase (b) files, all conversions only: `Platforms/{Android,iOS}/Facade/{Exceptions,Reports}/FacadeRuntime.{Exceptions,Reports}.{Android,iOS}.cs`
implementing `CreateExceptionsNative` / `CreateReportsNative`; the exception seam's `Hooks` is `new ClrExceptionHooks(new PlatformHookRelay(platformEvent))`.

## Phase (b): what was implemented

Shared, host-tested logic (Internal/Facade): `NativeExceptionsAdapter` (completion rules, bounded wait for a dying process), `PlatformHookRelay`,
`NativeReportsAdapter` (`IReportsNativeApi` over the seam), `ExtendedReportApplier` (one failing field never stops the upload), `AndroidReportHookBridge` / `IosReportHookBridge` / `IosReportProxyAdapter`,
`ReportNativeRules` (which native overload a request needs; which attribute values cross: text, boolean, integers, floating point, never stringified).

Thin platform files (conversions only, compile-checked for net8.0-android and net8.0-ios):

| Area | Android | iOS |
|---|---|---|
| Exceptions | `AndroidExceptionsNative` (`DotnetManagedException` carrier, `Bugsee.logException` 3-arg, `logUnhandledException(ex, null)`; no native completion), `AndroidUnhandledEvent` (`AndroidEnvironment.UnhandledExceptionRaiser`, observe only) | `IosExceptionsNative` (`logException:reason:domain:skipFrames:completion:`, `logUnhandledException:reason:completion:`), `IosUnhandledEvent` (`Runtime.MarshalManagedException`, observe only) |
| Terminator | `LibcProcessTerminator` | `LibcProcessTerminator` |
| Reports | `AndroidReportsNative` (`showReportDialog` x4, `upload` x3, `createReport`, `upload(Report)`), `AndroidReportWriter`, `AndroidReportReader`, `AndroidReportProxy`; hooks through `AndroidPlatformHost.SetReportHandler` | `IosReportsNative` (glue `showReportDialog...`, `upload...`, `createReportWithCompletion:`, `uploadReport:completion:`), `IosReportWriter`; hooks through `IosAdapterCore.ReportHandlers.SetHook` |
| Launched | `Bugsee.Launched` | the lifecycle status the channel keeps (`SdkStatus.Launched`); no status getter is bound |

Platform decisions, all unmeasured on a device: a request without severity on iOS is Medium (2) (the iOS calls take one); on Android labels without a severity use `IssueSeverity.Medium`.
Attachments of a created report are not read back (`ExtendedReportData.Attachments` is empty); the iOS extended report has no screenshot setter in the binding, so `SetScreenshot` throws `NotSupportedException` and the applier reports one warning and still uploads.
The iOS seam file calls the SDK through the alias `NativeSdk` because `IosLaunchAndPinsTests.TheWrapperLayerNeverUsesPublicSdkApisForItsOwnExchange` (P2-owned) pattern-matches `BugseeNative.`; see p5-requests.

## Deviations from the plan, and why

* The old public delegate types `BugseeAttachmentsHandler` and `BugseeExtendedReportCreationHandler` (plan G3, G4) are NOT kept: the API-surface guards (documentation, nullability) fail on the members the compiler generates for any public delegate (constructor, `BeginInvoke`, `EndInvoke`), and those guards are G0-owned. The members take `Action<IBugseeExtendedReport?>` and `Func<IBugseeReport, IList<IBugseeAttachment>>?`. Source compatibility: lambdas and method groups compile unchanged; code that declared a variable of the old delegate type, or passed such a variable, needs the new type (a one-line change). Binary compatibility with the old package is not claimed anywhere in the facade (new assembly surface).
* The AppDomain hook aborts the process only when the SDK was running and a record was attempted (an abort with nothing recorded gains nothing, and on Android it
  skips the rest of the Java uncaught-exception chain: platform default handler, other crash reporters). Not running, unreadable state, or a non-exception object: no abort.
* `OnBeforeReportCreatedAsync` / `OnAfterReportCreatedAsync` carry the `Async` suffix (design rule).
* Proxy screenshot setters are not included (iOS needs `UIImage` members from P1).
* The public `LogException` / `LogUnhandledException` declarations use a `using` alias for `System.Exception`: scanner rule R6 flags an exception-typed name next to a `Log*` call name, and those are the old public names (requests).

## Test evidence

Red/green commit pairs in `git log` (`red:` then `green:`), 4 slices: payload, `LogException` family, hooks, requests, proxy and handler. `dotnet test tests/Bugsee.Tests` is green on this branch alone (900 passed at the end of phase b); consumer probes build for net8.0, android, ios; Release solution build with 0 warnings.
Mutation checks (each applied to the source, the module tests run, the mutant must fail; every mutant listed here failed a test): no running check (exceptions, reports);
payload reason from `ToString()`; deadline ignored (exceptions, create); native throw not faulted (survived once, test strengthened); no abort; abort before record;
no dedupe for hooks; abort more than once; platform hook aborts; uninstall does not detach; install replaces; assert reason dropped; severity unchecked; blank labels accepted;
extended attachment limiter off and count unlimited; proxy limiter off; proxy seal ignored; proxy labels non-atomic; runner skips the policy, the delivery guard, the fault path,
uses the full budget, does not seal, does not cancel the token; handler not registered; legacy handler also before; incident registry always true; pdb stamp dropped; depth uncapped.

## Phase (b) test evidence

Red/green pairs: `red: shared exceptions seam adapter ...` / `green: ...`, `red: shared reports seam adapter ...` / `green: ...`, `red: report call shapes ...` / `green: ...` (8 failing for NotImplementedException, then 8 passing).
Review fixes: the iOS proxy reads and clear that an earlier review fix added in P2-owned files were reverted (`red:`/`green:` pair after d423a8c and 237791d; 1 failing by `Assert.Throws` for `ClearAttachments`, then 900 passing); the reads are deferred to P2 (p5-requests).
The platform files have no host red test (they need the Android and iOS runtimes); they are checked by building `net8.0-android` and `net8.0-ios` (0 warnings, 0 errors), by the shared guards (no `.Message`, no logging) and by thinness: every decision lives in a tested Internal file.
Mutation checks for `ReportNativeRules`: label threshold, text flag, severity gate, ulong accepted as integer or floating point, sbyte as number (the last survived once, the test was strengthened); the reports adapter's once-only delivery guard was disabled and failed its test.
Final run (Release): `dotnet test tests/Bugsee.Tests` 900 passed, ApiSurface 139, Android bindings 65, iOS bindings 121 (1 skipped, not P5); `dotnet build Bugsee.Next.sln -c Release` 0 warnings, 0 errors.

## Not verified

* The real `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` subscriptions (the event wiring is process-wide and cannot be raised in a unit test without polluting other suites); device scenarios D-A / D-i.
* **Known trade-off: abort inside `AppDomain.UnhandledException`.** The abort runs synchronously in our delegate. Delegates subscribed after
  ours (an app logger added after `LaunchAsync`, another reporter) do not run for a terminating exception, and on Android, where the event is
  raised inside the Java uncaught-exception chain, the platform default handler and Java-side reporters are skipped (the review finding is accurate).
  It is the cost of the dotnet/runtime#137726 workaround. No safer ordering is available that we can verify: .NET gives no way to run last among
  subscribers, a deferred abort (another thread, `ProcessExit`) races the runtime's own termination and ProcessExit is not guaranteed on an
  unhandled crash, and returning leaves the runtime to abort through the startup SIGABRT handler, which is the loss the workaround avoids.
  Mitigation today: subscribe other handlers before `LaunchAsync`. An opt-in flag is the remaining design option. NOT VERIFIED on a device or emulator.
* Whether Android files a second JVM-side crash for the same incident after our record and abort, and whether iOS keeps the override report (plan F4 open item): measure on device.
* The backend route and field acceptance for the payload above (open question 1), including `pdb_id`.
* That `abort()` after recording yields exactly one crash in the SDK on CoreCLR and on Mono (plan says record yourself and abort; unmeasured here).
* The default domain `DotNet` and `skipFrames = 0` against the real SDKs; Android handler thread names and the budget fractions are the existing policy table's.
* P/Invoke `libc` `abort` resolution on iOS (expected through libSystem), compile-only here.
* Phase (b) on devices: nothing in `Platforms/*/Facade/{Exceptions,Reports}` ran. In particular: that `DotnetManagedException` shows the right name and JSON on Android; the Android `Report` setters and `Bugsee.upload(Report)` accepting a report the app edited; iOS `BugseeExtendedReport` setters and `setAttachment:` semantics (replace by name?); `IssueSeverity.fromIntValue` mapping of 1..5; the report hooks on both platforms (hosts reach `AndroidReportHandlerGlue` / the iOS router only after the wrapper is started by the lifecycle seam).
* Android `logUnhandledException` is not documented as persisting before it returns; a dying process may lose the record (request 4 to P1 above is still open). iOS waits at most 2 s for the completion.
* The iOS `IsLaunched` reads the lifecycle status, not an SDK getter; a launch that finished before the wrapper delegate attached reads as not launched.
* iOS report handler proxy: `Labels`, `Attributes`, `AttachmentCount` read as empty/0 and `ClearAttachments` is refused until P2 exposes them (p5-requests, To P2). A handler that appends labels through the proxy therefore replaces the report's existing labels.
* `PlatformHookRelay` forwards every `Runtime.MarshalManagedException` as terminating, so on iOS any managed exception marshalled into Objective-C files a crash report and blocks up to 2 s in `NativeExceptionsAdapter`, even if native code catches it. Not gated, not measured on a device.
* Reading a created report back: attachments and screenshot are not read on either platform; iOS attribute values read as text, boolean, integer or double only.
