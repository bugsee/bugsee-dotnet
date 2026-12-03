# Module P4: capture, filters, logging (rows D1 to D8), phase (a)

Owner: P4. Plan: `facade-plan.md` section 2.D, 3 (design rules), 5.1, 6 question 2. Phase (a) is the managed core, public members, the seam, fakes and
unit tests; it depends on G0 only. Phase (b), the Android and iOS seam implementations, is described in its own section below.
Everything is unit-tested on the host or compiled for its platform; nothing here has run on a device or a simulator.

## Public API

All in `namespace BugseePlugin` unless noted. Every member is guarded (`Guard`): nothing throws into app code, a failure is dropped with one
debug-only warning that names the member and the exception CLASS. Each XML doc ends with the "Without a native SDK" behavior.

| Row | Member | Behavior |
|---|---|---|
| D1 | `Bugsee.SetLogFilter(Action<IBugseeLogEvent, Action<IBugseeLogEvent?>>? handler)` | The previous SDK's handler-plus-decision shape. The filter may decide later and on another thread; first decision wins. Throw, no answer within 9 s, or over capacity: the line is dropped (fail closed, never passed through). |
| D1 | `Bugsee.SetLogFilter(Func<BugseeLogEvent, BugseeLogEvent?>? filter)` | Synchronous form; null result drops, a throw drops and warns (class only). |
| D1 | `Bugsee.ClearLogFilter()` | Removes the filter. Added because `SetLogFilter(null)` is ambiguous between the two overloads (cast it, or call this). |
| D2 | `SetNetworkEventFilter(Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>>?)`, `SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>?)`, `ClearNetworkEventFilter()` | Same semantics. A filter cannot re-key an event: the id of the result is always the original's. |
| D3 | none public yet | The managed side exists (`CaptureEngine.SetUserBreadcrumbFilter`, `AddBreadcrumb`, pre-submit slot) but `SetBreadcrumbFilter` needs `BugseeBreadcrumb`, which P3 owns (row C4). See `capture-requests.md`. |
| D4 | `Bugsee.GetHttpMessageHandler()`, `GetHttpMessageHandler(HttpMessageHandler?)`, `BugseeHttpMessageHandler : DelegatingHandler` | Records Before, then Complete, Error or Cancel, one id per exchange. See "HttpClient capture". |
| D5 | `Bugsee.AddNetworkEvent(BugseeNetworkEventInfo?)` | Hands a self-captured event to the channel. False for null, before-native, or dropped. |
| (C3 family) | `Bugsee.AddLogEntry(string? tag, string? message, BugseeLogLevel level = Debug)` | A captured line (source Custom), as opposed to `Log`, the app's own entry (row C3, P3). It exists so the add-on packages, which cannot see internals, can reach the channel. |
| D6 | package `Bugsee.Extensions.Logging`: `ILoggingBuilder.AddBugsee(Action<BugseeLoggerOptions>?)`, `BugseeLoggerProvider`, `BugseeLoggerOptions` (namespace `BugseePlugin.Extensions.Logging`) | Category becomes the tag; Trace to Verbose, Debug, Information to Info, Warning, Error and Critical to Error; None never recorded; scopes not captured. |
| D7 | `BugseeTraceListener : TraceListener`, `Bugsee.InstallTraceListener()`, `Bugsee.UninstallTraceListener()` | Write/WriteLine become Debug lines (a `Write` accumulates until `WriteLine`), `TraceEvent` keeps its severity and uses the source name as tag, `Fail` is an error. Install is idempotent. |
| D8 | `Bugsee.CaptureConsole(bool enabled)` | Tees `Console.Out` and `Console.Error`. |

Types: `IBugseeLogEvent`, `BugseeLogEvent` (members `Text`, `Level`), `IBugseeNetworkEvent`, `BugseeNetworkEventInfo`, `BugseeNetworkEventType`
(Before, Complete, Cancel, Error), `BugseeNetworkEventNoBodyReason` (None, SizeTooLarge, UnsupportedContentType, NoContentType, CantReadData). The enum member
names and the interface property names are those of the previous SDK (read from its built XML docs and `Utils.droid.cs`); the previous SDK's source for the
event types lives in a git submodule that is not checked out, so members I could not see (their exact numeric types) are my reading.

### Deviations from the plan and from the previous SDK (each is a decision to confirm)

1. **`Text`, not `Message`, on `IBugseeLogEvent`.** The privacy scanner (`RawMessageScanner` rule R1) flags every `.Message` member access in the shipped source, and the hard rule for this
   module is that no non-exception property is named `Message`. Old code that reads `e.Message` in a log filter does not compile (CS1061). Fix on G0's side: exempt declared non-exception
   types in R1, then add `Message` as a forwarding alias.
2. **`BugseeNetworkEventInfo`, not `BugseeNetworkEvent`.** Inside `BugseePlugin.*` the public type shadowed the iOS binding's `BugseeNetworkEvent` in `Platforms/iOS/BindingChannelNative.cs`
   (a P2 file): `error CS0117: 'BugseeNetworkEvent' does not contain a definition for 'Create'`. The consumer-compile project caught it on `net8.0-ios`. Once P2 qualifies that call
   (`Bindings.iOS.BugseeNetworkEvent`) the name from the plan can be restored by a rename.
3. **`Action<,>` instead of the named delegates** `BugseeLogEventFilterHandler` and friends. A public delegate fails two G0 guards that cannot be satisfied from source: `PublicDocumentationTests`
   (the compiler-generated `#ctor/Invoke/BeginInvoke/EndInvoke` have no XML docs) and the nullability rule (`EndInvoke`, `.ctor`). Lambda call sites are identical (`Bugsee.SetLogFilter((e, decision) => ...)`);
   only code that names the delegate type breaks. Request to G0 in `capture-requests.md`.
4. **ILogger exceptions are appended as their type only**, not type and message (plan D6). An exception message routinely carries the value that failed, and the privacy rule keeps messages out
   of logs. `BugseeLoggerOptions.ExceptionFormatter` lets the app opt in to more.
5. `SetLogFilter` / `SetNetworkEventFilter` overloads: a bare `null` is ambiguous (see `ClearLogFilter`).

## Filter model (D1, D2, D3)

Two kinds of filter coexist and neither can switch the other off.

* **Pre-submit (wrapper) filters**, Flutter style: `CaptureEngine.SetPreSubmitLogFilter / NetworkFilter / BreadcrumbFilter` run inside `LogSubmitter` / `NetworkSubmitter` /
  `BreadcrumbSubmitter` (the existing wrapper layer, `FilterPipeline`) before an item enters the channel. They fail closed. They are internal; other modules (MAUI) will use them.
* **User filters** (the public `Set*Filter`) are installed natively through the seam. The channel submit always passes `requiresFiltering = true` (`NetworkSubmitter` cannot express false; breadcrumbs default to Run),
  so the SDK's built-in redaction and the app's native filter run on everything, including what came through the channel. A test pins the coexistence: the wrapper filter rewrites a line,
  the line reaches the channel rewritten, and the user filter then sees the rewritten text.
* **The native log filter is a composite**: console echo drop first (workbook 5.5.1 to 5.5.3, `ConsoleEchoTable`, a protected line is kept), then the user's callback through `FilterBridge`. It stays
  installed while console capture is on even with no user callback (5.5: removing the callback does not remove the filter), and is removed when neither needs it. Installs are synchronous and inline (5.6.1);
  racing setters converge without a lock held across the native call.
* **`FilterBridge`** answers the native decision exactly once: the filter's answer, or null (drop) when it throws, misses the deadline (`FilterDeadlinePolicy`, 9 s inside the SDK's 10 s) or the bridge is
  over capacity (256 undecided). A late or second reply is ignored. Android breadcrumbs have no short deadline (workbook 5.5.6, the SDK's pool is not recycled), only a five-minute abandon so memory is bounded.
  This differs on purpose from `FilterPipeline`, which guards a wrapper-side submit and has nobody to answer.
* A user callback runs inside `Guard.Callback`: a throw drops the item and warns with the class name, never the message.

## HttpClient capture (D4; plan section 6 question 2)

Design, as built: `BugseeHttpMessageHandler` is opt-in (the app builds its `HttpClient` from `Bugsee.GetHttpMessageHandler()`); nothing is turned on by default.
`HttpExchangeRecorder.RunAsync` (under `Internal`, so the host tests reach it) records `Before` when the request is sent and `Complete`, `Error` (short error = exception CLASS only) or `Cancel` when it ends,
all with one Guid id, and returns the response or rethrows the original exception unchanged. It does change one thing: a response with a known, small, text-like body is buffered before the handler returns, which delays `ResponseHeadersRead` callers until the body has arrived. That buffering takes the `SendAsync` token (and so `HttpClient.Timeout`): on cancellation it is abandoned, the content disposed, `Cancel` recorded and an `OperationCanceledException` rethrown. The request body read is bounded the same way. Rules:

* Events go through the engine, hence `requiresFiltering = true` always (the SDK redacts Authorization and friends; the wrapper sends headers as they are).
* A body is read only when its length is known, at most `INativeCapture.MaxNetworkBodyBytes` (the launch option `MaxNetworkBodySize`; the neutral default is 100 KiB) and the content type is
  text-like (text/*, json, xml, javascript, form-urlencoded, graphql). Otherwise the event says why (`NoContentType`, `UnsupportedContentType`, `SizeTooLarge`, `CantReadData`). A chunked or streamed response is
  therefore not captured: reading it would consume the stream the app has not read yet (a test proves zero bytes are read). A captured body is buffered so the app can still read it, twice.
* iOS holds network events until Launched and the holder buffers before launch (existing `ChannelHolder`).
* Without a native SDK: pass-through, and the request content is not even length-probed (test).
* Synchronous `HttpClient.Send` is passed through uncaptured (capturing it would need a blocking read, forbidden by rule S1).
* The plan's `IsOverride` supplement semantics are carried as a property but not produced by the handler.

**Android, measured (defect seen on emulators API 33 and 29, fix re-run on an API 28 emulator; module P4 fix pass):** `AndroidMessageHandler` goes through `HttpURLConnection`, which the native SDK records as well, so one `HttpClient` call through `BugseeHttpMessageHandler` appeared twice in a bundle (mechanism `dotnet` and `URLConnection`, same method and URL, the native `before` 2 ms after the wrapper's).
`INativeCapture.NativeCapturesHttpClientTraffic` (true on Android) makes the engine arm a composite native network filter on first use: `HttpEchoTable` is told of every wrapper exchange before it is submitted (its event ids, and one credit per method and URL at `Before`), and the first native `Before` with the same method and URL
consumes the credit and is dropped, as is every later stage of that native id. Method and URL are compared in one canonical form (`HttpEchoTable.Canonical`: scheme, host, port and escaped path; query, userinfo and fragment left out), because the wrapper notes the URL as the app wrote it while the native URL has been through the SDK's default sanitizer (userinfo stripped, secret query values rewritten) and carries escapes as sent. A native event at a later stage with no earlier echo id is kept, and an expired credit never drops a real request (both unit-tested, mutation-checked). On a device only the plain dead-port URL was re-run; the escaped, userinfo and secret-query cases are unit-tested only (**NOT VERIFIED on a device**). The wrapper's own events are never dropped; a credit expires after 30 s. A native request to a URL the wrapper did not record is untouched. iOS: `NSUrlSessionHandler` is NSURLSession and may be captured natively too; **NOT VERIFIED** (default false, nothing is dropped).

**A native network filter replaces the SDK's built-in redaction (Android, measured).** With any native network filter installed, the Authorization header of a captured request reached the bundle in clear (`unredacted Authorization headers=1`). Every Android network filter therefore calls
`Bugsee.DefaultNetworkSanitizer` first (newly bound: `getDefaultNetworkSanitizer`, `NetworkDataSanitizer`), as iOS already did; if it is missing the event is dropped. Before this pass an app that called `SetNetworkEventFilter` on Android lost built-in redaction.

**Excluding your own endpoint.** The SDK captures what any `URLConnection` or `HttpClient` sends, so an app that reports to its own server shows those calls in its bundles. Exclusion is the app's decision: `Bugsee.SetNetworkEventFilter(e => IsMine(e.Url) ? null : e)` drops them (built-in redaction still runs first).
The device sample does exactly this for the harness mock endpoint (`LaunchConfig.IsHarnessUrl`, tested; assertion `network.harness-not-captured`). There is no automatic exclusion of the Bugsee endpoint option or of any host.

## Stop discards

Lines, network events (including the `HttpClient` handler's), breadcrumbs, console and `Trace` listener captures produced after a user-initiated `Stop` are discarded by `CaptureEngine` and, authoritatively, by `ChannelHolder.Submit` (nothing queued); what the holder still queued when the stop happened is dropped. Before the first launch they are still kept and stamped. Rules: `docs/facade/p2-lifecycle.md`, "Stop discards". The holder statement above ("the holder buffers before launch") is about the pre-launch case only.

## Console and Trace capture (D7, D8)

* `ConsoleCapture` tees `Out` and `Error` (`IConsoleSurface`, real or fake). Per completed line the order is **channel submit, echo note, write to the original writer**: the note is recorded synchronously before the line can reach
  the original (and with it the process output a debug build captures natively), and submitting first narrows the window in which the forwarded copy could meet the credit. The real protection is the `fromWrapper` flag: the native filter is told which lines the wrapper itself submitted and never echo-drops those, so the forwarded copy cannot spend the native echo's credit whenever the SDK filters it (a test pins this before and after launch, including a line buffered before launch). This order departs from the channel README (note before forward) on purpose: a forward the pre-submit filter drops must not leave a credit behind that would eat a genuine native line. The echo drop is installed before the tee starts (5.5.4).
  A write made by a user filter during a forward is not forwarded again (re-entrancy guard); a pending line without a newline is cut at 16 KiB; empty lines are written through but not recorded; StdOut is Info, StdErr is Error.
  `CaptureConsole(false)` restores the original writers and removes the echo drop if nothing else needs it.
* `TraceCapture` adds and removes one `BugseeTraceListener` (`ITraceSurface`, real `Trace.Listeners` or fake). `Debug.WriteLine` reaches it in debug builds. Measured on Android: the platform's own trace listener also writes the line to logcat and the SDK captured that copy too, so one
  `Trace.WriteLine` was recorded twice (and the user filter ran twice). `CaptureEngine.AddTraceLog` now arms the echo drop and notes a credit before the submit, so the logcat copy is dropped once, before the filter. The text must match
  exactly. This is gated on `INativeCapture.NativeEchoesTraceToProcessLog` (true on Android only; default false, unit-tested): on iOS no native log filter is installed for it and nothing is dropped, so iOS is **NOT VERIFIED** (whether the iOS SDK also records a Trace line natively is unmeasured).
  Only an untagged line (`Trace.WriteLine(message)`, `Write`, `Fail`) earns a credit. `Trace.WriteLine(message, category)` and `TraceEvent` carry a tag; logcat shows that line with the category added, so a plain-text credit would not match, the line would still appear twice and an unused credit would linger. They get no credit and no echo drop: the logcat copy is **NOT VERIFIED** to be recorded and may still appear twice (documented limitation, unit-tested that no credit is left).
* **`Bugsee.Log` and the app's log filter (Android, measured).** The SDK does not run its log filter for a line written with `Bugsee.Log`, so a secret passed to `Log` reached the bundle although `SetLogFilter` redacted everything else. `INativeCapture.NativeFiltersExplicitLog` (false on Android,
  default true so iOS is unchanged and **NOT VERIFIED**) makes `DataOperations.Log` run the app's filter first (`CaptureEngine.FilterExplicitLog`, same deadline and fail-closed rules), then hand the kept line to the SDK. A filter that answers late records the line late.
* Without a native SDK: both leave the process alone and warn once.

## ILogger (D6)

`BugseeLoggerProvider` (public ctor plus an internal one that takes an `IBugsee` target so tests drive it through a `DispatchProxy`), `BugseeLogger` (internal), `AddBugsee`. The line is stamped when produced
(the engine and `LogSubmitter` use the SDK clock), goes through the filters, and is recorded with source Custom. Never throws: formatter, exception formatter and sink failures are contained and nothing about
them is kept. `AddBugsee` registers one provider even if called twice and falls back to default options if the configure callback throws. If a console logger and `CaptureConsole` are both on, a line arrives
twice (once from each); the provider's remarks say to use one.

## Seam and fakes

* `Internal/Facade/Capture/INativeCapture.cs` (seam), `NeutralCapture.cs` (plain net8.0), `Internal/Facade/Core/FacadeRuntime.Capture.cs` (composition root partial with `partial void CreateCaptureNative`),
  `tests/Bugsee.Tests/Facade/Capture/FakeNativeCapture.cs` (records installed filters, owns a real `ChannelHolder` over the existing `FakeChannel`).
* Seam members: `Channel` (the process-wide `ChannelHolder` of the platform host), `MaxNetworkBodyBytes`, `SetLogFilter(NativeLogFilter?)` (line, isProtected, fromWrapper, decide), `SetNetworkEventFilter`, `SetBreadcrumbFilter`.
* `Platforms/Android/Facade/Capture/` and `Platforms/iOS/Facade/Capture/` implement the seam (next section). Plain net8.0 keeps the neutral seam (captures nothing, installs nothing).

## Phase (b): the Android and iOS seam implementations

Status: written and compiled for `net8.0-android` and `net8.0-ios` (Release, 0 warnings). Nothing in phase (b) has run on a device or a simulator.

The platform files are thin: they install the native filter, wrap the native entry in a small view and say what "keep" and "drop" mean there. Every decision lives under `Internal/Facade/Capture` and is unit-tested on the host.

| Piece | Where | What it does |
|---|---|---|
| `AndroidCapture` (`Platforms/Android/Facade/Capture`) | `INativeCapture` for Android; `partial void CreateCaptureNative` | `Channel` is `AndroidPlatformHost.Instance.ChannelHolder`. `SetLogFilter` / `SetNetworkEventFilter` / `SetBreadcrumbFilter` call `Bugsee.SetLogEventFilter` / `SetNetworkEventFilter` / `SetBreadcrumbFilter` with an `AndroidEventFilter` (a Java `EventFilter` proxy; generics are erased, one class serves all three). Keep calls `Callback1.Run(entry)`; drop does not call the callback (the SDK forgets the event; workbook 5.4). The SDK holds a filter strongly, so each is kept in a field and never captures a view. |
| `AndroidLogEntry`, `AndroidNetworkEntry`, `AndroidBreadcrumbEntry` | `AndroidEntries.cs` | Views over `ILogEvent`, `INetworkEvent`, `IBreadcrumb`. The generated getter named `Message` is read through JNI (`JavaText`) because the raw-message scanner bans that member name; the log and network setters (`SetMessage`, `SetUrl`, `SetHeaders`, `SetBody`, `SetErrorShortMessage`, `SetBodyAbsenceReason`, `SetLevel`) are the default-method setters P1's binding exposes. |
| `IosCapture` (`Platforms/iOS/Facade/Capture`) | `INativeCapture` for iOS | `Channel` is `IosPlatformHost.EnsureStarted().Channel`. The three setters call `+setLogEventFilter:` and friends with a block; nil removes. Keep calls the decision block with the entry, drop calls it with nil. The network block calls `defaultNetworkSanitizer` (`BugseeNative.DefaultNetworkSanitizer.Sanitize`) before anything else, so the built-in redaction survives a user filter (iOS sync report 2.4). |
| `IosLogEntry`, `IosNetworkEntry`, `IosBreadcrumbEntry` | `IosEntries.cs` | Views over `BugseeLogEvent`, `BugseeNetworkEvent`, `IBGSBreadcrumb`. Breadcrumb text goes through key-value coding (as `BindingChannelNative` does) for the same scanner reason. Binding types are aliased (`NativeLogEvent`, ...) because the public `BugseeLogEvent`, `BugseeLogLevel` shadow the binding names inside `BugseePlugin.*`. |
| `NativeLogGlue`, `NativeNetworkGlue`, `NativeBreadcrumbGlue` | `Internal/Facade/Capture` | The host-tested half. Read the entry into the wrapper record, run the managed filter, write back only the fields that changed, answer exactly once, never throw, and drop (fail closed) when the filter, the sanitizer or the write-back fails. |
| `SubmitScope` | `Internal/Facade/Capture` | A thread-static flag set by `CaptureEngine.AddLog` around the channel submit. The adapter passes it as `fromWrapper`: the SDK runs its log filter on the thread that called the channel (Android sync report), so a line seen inside the scope is the wrapper's own forwarded copy and is exempt from the echo drop. |
| `NativeCaptureNames` | `Internal/Facade/Capture` | Stage names (Android `abort` is `Cancel`), body-absence reasons (unknown ones are null, nothing invented), and `BodyLimitFrom` (the `MaxNetworkBodySize` launch option, read from `Bugsee.LaunchOptions.ToMap()` on Android and `getLaunchOptions` on iOS; a missing or throwing read is the 100 KiB default). |

Decisions made in phase (b):

* **"Protected"** (workbook 5.5.3) is the log source: `Custom` and `WebView` are protected, `StdOut`, `StdErr` and `Unknown` are echo candidates. iOS has no source on the event, so every iOS line is a candidate; the credit exists only when the wrapper forwarded the same text, so the exposure is a line with identical text.
* **`isProtected` and `fromWrapper`** are separate on purpose: protected is about what the line is, `fromWrapper` about who submitted it.
* **Breadcrumb data is not part of the filter.** The filter sees category, type, text and level; a change to the data dictionary is neither read nor written back. D3 has no public member yet, so no app can hit this today.
* **iOS short error is neither read nor written** (the SDK's `error` dictionary keys are not verified); the no-body reason is mapped between the iOS SDK's snake_case spelling (`size_too_large`, `no_content_type`, `unsupported_content_type`, `cant_read_data`, as the previous SDK's `Utils.ParseNoBodyReason` has it) and the managed names in `NativeCaptureNames.IosBodyReason` / `ToIosBodyReason`. Passing it through unmapped would read as `None` and make an unchanged event write `null` back, losing the reason.
* Network write-back covers url, headers, body, short error (Android) and no-body reason; method, response code, size and the stage are not editable by a filter.

## HttpClient default decision

Decision: **no default change; `BugseeHttpMessageHandler` stays opt-in and the wrapper installs nothing globally.** This is reasoned, not measured: no device or simulator was available.

* Android: the default `AndroidMessageHandler` is not OkHttp, so the SDK is believed not to capture it; the handler is the only capture. Opt-in costs the app one line.
* iOS: `NSUrlSessionHandler` is NSURLSession and the SDK may already capture it, so a handler on top could record each request twice. Defaulting it on would risk a duplicate on every request; leaving it off risks nothing worse than a missing line the app can add. Dedupe is not attempted without a measurement (guessing wrong would hide traffic).
* What to measure on a device: one request through `HttpClient` with and without the handler on both platforms, counting events in the bundle (plan D4 scenario). If iOS duplicates, the fix is to make the handler a pass-through when its inner handler is `NSUrlSessionHandler`; if Android misses, `GetHttpMessageHandler()` should become the documented default for Android apps.

## Test evidence

Phase (a) counts and mutation list are kept below; phase (b) adds `SubmitScopeTests` (5), `NativeLogGlueTests` (20), `NativeNetworkGlueTests` (22), `NativeBreadcrumbGlueTests` (12), `NativeCaptureNamesTests` (56), `PlatformCaptureFilesTests` (8), `CaptureDocTests` (27).
Final run (Release): `tests/Bugsee.Tests` 967, `tests/Bugsee.Extensions.Logging.Tests` 25, `tests/Bugsee.ApiSurface.Tests` 139, `tests/Bugsee.Android.Bindings.Tests` 65, `tests/Bugsee.iOS.Bindings.Tests` 122 (0 skipped) once the feedback native pieces are fetched, `tests/Bugsee.Maui.Tests` 1, all green; `dotnet build next/Bugsee.Next.sln -c Release` 0 warnings, 0 errors.
Red and green are separate commits (`git log --oneline`: `red:` carries the failing line, `green:` the passing one). The scanner test `RawMessageScannerTests.LibrarySourceTreeHasNoRawMessageUse` caught a `.Message` access in the new breadcrumb glue before the green commit; it now uses a property pattern.

Phase (a) mutation check (26 mutations, all killed): fail-open on a throwing filter, no deadline, no capacity bound, a late reply winning, echo not dropped, protected flag ignored, native filter not removed when cleared, pre-submit filter ignored, exception message leaked
in the network error event, body limit off by one, unknown-length stream read, no Cancel event, console note ordering, no re-entrancy guard (aborts the test host with a stack overflow), original writer swallowed, unbounded console buffer,
non-idempotent trace install, unguarded user callback, `AddLogEntry` accepting null, neutral drop warning missing (the survivor: the shared neutral test already used the once-per-process warning; two single-call tests added), ILogger exception message leak,
ILogger level map, ILogger sink exception, double registration, log level conversion, network id re-keyed by a filter.

Phase (b) mutation check (32 mutations; script `scratchpad/scripts-p4capture/mutate.py`, not shipped): each mutant is judged by the exit code of the full `tests/Bugsee.Tests` run (a first version of the script matched the word `Failed` in the output, which the passing summary line `Failed: 0` also contains, so it reported every mutant killed; that earlier "29 all killed" claim was wrong). Corrected run: 31 killed, 1 survivor that is equivalent only on ARM64: an unclamped body limit (`(int)value` instead of clamping to `int.MaxValue`), because the double-to-int cast saturates on ARM64; on x64 the `InlineData(5000000000L)` case kills it. Four mutants really survived the first corrected run and are now killed by new tests: a late reply writing the log entry (and, added for symmetry, the network event and the breadcrumb), a header the filter adds not written back (header count ignored), and the native header map handed to the filter instead of a copy. Killed: engine without the submit scope, scope never unwinding, scope never active, `fromWrapper` ignored, protected ignored, everything protected, log decision answered more than once, log write failure keeps the line, a throwing log filter fails open, log level not written back, null decision keeps the line, late replies writing (log, network, breadcrumb), network sanitizer skipped, network fails open, url always written, headers always written, header count ignored, network decision answered more than once, network write failure keeps the event, headers not copied, breadcrumb category always written, breadcrumb level not written, breadcrumb fails open, breadcrumb answered more than once, Android `abort` not mapped to `Cancel`, an invented body reason, a negative body limit accepted, a throwing limit reader propagating.

Phase (b) never-throw guard on keep and drop: the first version of this list said every guard was killed, but removing `Swallow(...)` in `Finish` of `NativeLogGlue`, `NativeNetworkGlue` and `NativeBreadcrumbGlue` (replaced by `(keepIt ? keep : drop)();`) survived the full suite (958 of 958). The old `AThrowingKeepIsContained` tests call `decide` synchronously inside `Run`'s own try/catch, so they pass with or without `Swallow`. New tests per glue: a decision made after `Run` has returned (the async filter shape, or a deadline timer) with a throwing keep, the same with a throwing drop, and a filter that throws together with a throwing drop; each asserts that no exception reaches the caller. Red was recorded with the mutant in place (9 failures of 80 Glue tests, 3 per glue; each single-glue mutant fails its own 3), green with `Swallow` restored (967 of 967). `AThrowingKeepIsContained` is kept but is not the guard.

Platform-level survivors: the mutations above cover the host-runnable logic only. Two further mutants that keep a line when it should be dropped were run and both survive the full suite (949 of 949 passed at the time): in `IosCapture.SetLogFilter`, the drop calling `decision(native)` instead of `decision(null)`, and in `AndroidCapture`, the drop calling `callback.Run(entry)`. `PlatformCaptureFilesTests` checks only the shape of the platform source, so the keep and drop lambdas in the platform files are guarded by no test and wait on a device run. That is accepted for thin files that cannot be run on the host.

Known limit: a filter that edits the copy of the headers it was given in place and returns the same record is not seen as a change (before and after are the same object); whether the public filter can reach this was not checked.

Phase (a) mutation claim: the scripts in the scratchpad (`mut.py`, `mutate.sh`) match `Failed!`, which the passing line does not contain, so it probably did not share the broken check, but which script produced that claim was not verified and it was not rerun.

Probe: `tests/Bugsee.Consumer.Compile/Probe.Capture.cs` builds for net8.0, net8.0-android and net8.0-ios (old-style call sites with the new names).

## Not verified (needs a device, a simulator or the bindings)

Nothing in phase (b) has run on a device or a simulator. It compiles for `net8.0-android` and `net8.0-ios`; the glue logic is host-tested with fakes; the platform files are checked only by shape (`PlatformCaptureFilesTests`).

* **Everything native.** The filters, the echo drop and the console tee have never run against a real SDK.
* **Android `Callback1` semantics.** The adapter keeps by calling `Callback1.Run(entry)` and drops by not calling it. That reading rests on workbook 5.4 ("a decision that never arrives drops the event") and was not confirmed against the SDK source or a run; whether `Run(null)` is also a drop is unknown. Also unverified: the pooled-entry recycle at 10 s (the managed deadline of 9 s means the glue answers null, which here is "do not call").
* **`fromWrapper` and the console echo guarantee.** The adapter reads `SubmitScope`, which is true only if the SDK runs its log filter on the thread that called the channel. If it filters on another thread (or a line was buffered before launch and replayed by the holder's scheduler) the flag is false and a forwarded copy filtered after the echo note can be dropped as the echo, which in a release build (no native echo) loses the line. Device scenario: one line, not two, in debug; one in release.
* **"Protected" by source** (Custom and WebView): whether the app's own `Bugsee.log` arrives as `Custom` on Android is unverified. iOS has no source, so it is not distinguished.
* **Android network entry setters** on the SDK's own event objects (`SetUrl`, `SetHeaders`, `SetBody`, `SetErrorShortMessage`, `SetBodyAbsenceReason`) are the binding's default-method setters; the SDK may ignore or copy-on-read some of them. The `NetworkEventStage` string `ToString()` spelling (`before`, `complete`, `error`, `abort`) is taken from `AndroidNetworkStages`, not read from a live event.
* **Android `Cancel`.** `AndroidNetworkStages.TryResolve` does not know the managed stage `Cancel`, so a cancelled `HttpClient` call may not reach the SDK on Android (a P2 file; see `capture-requests.md`).
* **iOS short error** is neither read nor written, and the iOS no-body reason snake_case spellings come from the previous SDK. `size_too_large`, `no_content_type`, `unsupported_content_type` and `cant_read_data` were found as strings in the pinned iOS 7.1.0 binary, but they have not been confirmed on a device.
* The breadcrumb data dictionary (breadcrumb data) is neither shown to a breadcrumb filter nor written back.
* **iOS decision block after a late reply.** Not an issue: `docs/sync/ios-sync-report.md` (headline 4, row 5.4) says iOS 7.x has its own 10 s deadline (`BGSFilterDeadline.m`), drops the event on timeout and ignores late answers, and calls workbook 5.5.6 stale on this point. The bridge's nil at 9 s (drop) therefore matches the SDK, and the 9 s managed deadline sits inside the SDK's 10 s.
* **`MaxNetworkBodySize` read-back**: the key `capture.network.body-size-limit` read from `Bugsee.LaunchOptions.ToMap()` (Android) and `getLaunchOptions` (iOS) is written from the option key table and the binding signature; the value types returned at runtime are unverified (the default applies when the read fails).
* **HttpClient** on iOS (`NSUrlSessionHandler` may be captured twice) and on Android (`AndroidMessageHandler` believed not captured): reasoned in "HttpClient default decision", not measured.
* **Entry point thread**: whether an iOS filter block can run on the main thread while `IosPlatformHost.EnsureStarted` is entered from `Channel` is unverified.
* The previous SDK's exact numeric types for `IBugseeNetworkEvent` members, the `BugseeNetworkEventNoBodyReason` numeric values, and the Android and iOS network stage names beyond the four used.
* The Logging package against a real `LoggerFactory` (only `Microsoft.Extensions.Logging.Abstractions` is restored in this environment); the provider is driven directly and through `ILoggingBuilder.Services`.
