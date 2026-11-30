# Module P4: capture, filters, logging (rows D1 to D8), phase (a)

Owner: P4. Plan: `facade-plan.md` section 2.D, 3 (design rules), 5.1, 6 question 2. Phase (a) is the managed core, public members, the seam, fakes and
unit tests; it depends on G0 only. Phase (b), the Android and iOS seam implementations, waits for the P1 bindings (list at the end of this file).
Everything below is unit-tested on the host; nothing here has run on a device or a simulator.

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

**Still open (measure first, then decide a default, plan 6.2):** iOS `NSUrlSessionHandler` is NSURLSession and may already be captured natively, so a `BugseeHttpMessageHandler` on top could record each request twice;
Android's `AndroidMessageHandler` is not OkHttp and is not captured natively. Needs a device run (V). Until then the handler stays opt-in and its documentation says nothing about native capture.

## Console and Trace capture (D7, D8)

* `ConsoleCapture` tees `Out` and `Error` (`IConsoleSurface`, real or fake). Per completed line the order is **channel submit, echo note, write to the original writer**: the note is recorded synchronously before the line can reach
  the original (and with it the process output a debug build captures natively), and submitting first narrows the window in which the forwarded copy could meet the credit. The real protection is the `fromWrapper` flag: the native filter is told which lines the wrapper itself submitted and never echo-drops those, so the forwarded copy cannot spend the native echo's credit whenever the SDK filters it (a test pins this before and after launch, including a line buffered before launch). This order departs from the channel README (note before forward) on purpose: a forward the pre-submit filter drops must not leave a credit behind that would eat a genuine native line. The echo drop is installed before the tee starts (5.5.4).
  A write made by a user filter during a forward is not forwarded again (re-entrancy guard); a pending line without a newline is cut at 16 KiB; empty lines are written through but not recorded; StdOut is Info, StdErr is Error.
  `CaptureConsole(false)` restores the original writers and removes the echo drop if nothing else needs it.
* `TraceCapture` adds and removes one `BugseeTraceListener` (`ITraceSurface`, real `Trace.Listeners` or fake). `Debug.WriteLine` reaches it in debug builds. No echo credit is recorded for trace output
  (it can also reach logcat through `DefaultTraceListener`; a double line is possible and unmeasured).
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
* `Platforms/*/Facade/Capture/` is intentionally empty: until phase (b) writes `partial void CreateCaptureNative`, an Android or iOS build uses the neutral seam (captures nothing, installs nothing).

## What phase (b) needs from P1 (exact native members)

Android (`com.bugsee.library.Bugsee`, v7.6.1 sources under `AND/library/src/main/java/com/bugsee/library`):
* `Bugsee.setLogEventFilter(EventFilter<LogEvent>)`, `Bugsee.setNetworkEventFilter(EventFilter<NetworkEvent>)`, `Bugsee.setBreadcrumbFilter(EventFilter<Breadcrumb>)` (all `@Nullable`, Bugsee.java:1322, 1278, 1364). The binding notes say they are bound; confirm the `EventFilter<T>.filter(T, Callback1)` shape lets the seam answer with null.
* `LogEvent`: `getMessage()`, level getter and setter, tag if any, `getLogSource()` (`contracts/exchange/LogEvent.java`); setters for message and level so a filtered result can be written back.
* `NetworkEvent` (contracts/exchange): id, url, method, stage enum `NetworkEventStage` (RequestStarted, RequestCompleted, RequestErrored, RequestAborted), body, headers, response code, size, error short message, `NetworkBodyAbsenceReason`, and their setters (the old `Utils.droid.cs` shows the set).
* `BugseeWrapperChannel.log(tag, message, level, source[, timestamp])`, `addNetworkEvent(event, requiresFiltering)`, `addBreadcrumb(crumb, requiresFiltering)`: already used by `AndroidChannelNative`; no new member.
* `isProtected`: neither SDK exposes a flag by that name (searched `contracts/exchange/*.java`, `BugseeLogEvent.h`). The adapter must decide what "protected" means (candidate: the app's own `Bugsee.log` entries, by `getLogSource()`); until then pass false.
* The process-wide `ChannelHolder`: `AndroidPlatformHost.ChannelHolder` (exists, P2) and `IosAdapterCore.Channel` (exists, P2). Phase (b) reads them; no binding work.
* `MaxNetworkBodySize` launch option read-back: `getLaunchOptions()` (plan A8, an ADD for P1) or the value P2 keeps from launch.

iOS (`Bugsee.h` 7.1.0):
* `+setLogEventFilter:(BugseeLogEventFilterBlock)`, `+setNetworkEventFilter:(BugseeNetworkEventFilterBlock)`, `+setBreadcrumbFilter:(BugseeBreadcrumbFilterBlock)` (Bugsee.h:713, 690, 730), each with nil to remove (the plan lists them as bound; confirm the blocks' decision-block signatures).
* `+defaultNetworkSanitizer` (class property, `BugseeNetworkSanitizer`, Bugsee.h:705): the installed network block must call `sanitize:` before the user's code (iOS sync report 2.4), or the built-in redaction is lost.
* `BugseeLogEvent`: `text`, `level`, `timestamp`, `subsystem`, `category` (BugseeLogEvent.h:18-24). There is no source or protected member visible; same open point as Android.
* `BugseeNetworkEvent`: the public initializer used by `BindingChannelNative` (`eventWithID:...`) for submission; the filter block receives the same type, so its property getters and setters (url, headers, body, ...) must be bound for the write-back.
* `BGSWrapperChannel logWithTag:message:level:source:timestamp:`, `addNetworkEvent:requiresFiltering:`, `addBreadcrumb:requiresFiltering:`: already used by `BindingChannelNative`.

## Test evidence

Counts at the end of this phase: `tests/Bugsee.Tests` 813, `tests/Bugsee.Extensions.Logging.Tests` 25, `tests/Bugsee.ApiSurface.Tests` 139, all green; `dotnet build next/Bugsee.Next.sln -c Release` 0 warnings, 0 errors.
Red and green are separate commits (`git log --oneline` on the branch: `red:` carries the failing summary line, `green:` the passing one).

Mutation check (every guard below was broken in turn, the suite had to fail; 26 mutations, all killed, one of them only after adding a test):
fail-open on a throwing filter, no deadline, no capacity bound, a late reply winning, echo not dropped, protected flag ignored, native filter not removed when cleared, pre-submit filter ignored, exception message leaked
in the network error event, body limit off by one, unknown-length stream read, no Cancel event, console note ordering, no re-entrancy guard (aborts the test host with a stack overflow), original writer swallowed, unbounded console buffer,
non-idempotent trace install, unguarded user callback, `AddLogEntry` accepting null, neutral drop warning missing (the survivor: the shared neutral test already used the once-per-process warning; two single-call tests added), ILogger exception message leak,
ILogger level map, ILogger sink exception, double registration, log level conversion, network id re-keyed by a filter. The script is `scratchpad/p4/mutate.py` (not shipped).

Probe: `tests/Bugsee.Consumer.Compile/Probe.Capture.cs` builds for net8.0, net8.0-android and net8.0-ios (old-style call sites with the new names).

## Not verified (needs a device, a simulator or the bindings)

* Everything native: the seam implementations do not exist yet; the filters, the echo drop and the console tee have never run against a real SDK.
* The console echo guarantee (one line in debug, one in release) rests on an assumption that needs the device scenario "one line, not two, in debug builds; one in release": the adapter must be able to tell the filter that a line came through the wrapper channel (`fromWrapper`), which means the SDK either filters channel lines synchronously with a recognisable origin or exempts them. If the adapter cannot tell, a forwarded line filtered after the echo note can be dropped as the echo, and in a release build (no native echo) the line is lost. The host tests prove the engine's side only; the native side is unverified.
* The HttpClient double-capture question above, and Android's `AndroidMessageHandler` capture.
* The previous SDK's exact numeric types for `IBugseeNetworkEvent` members, the `BugseeNetworkEventNoBodyReason` numeric values, and the Android and iOS network stage names beyond the four used.
* The log filter's behavior of the iOS decision block after a late reply (the bridge sends null at 9 s; workbook 5.5.6 says the iOS decision has no deadline and a late reply still records, so on iOS this can drop a line the SDK would have kept; kept deliberately fail-closed, revisit with the device run).
* The Logging package against a real `LoggerFactory` (only `Microsoft.Extensions.Logging.Abstractions` is restored in this environment); the provider is driven directly and through `ILoggingBuilder.Services`.
