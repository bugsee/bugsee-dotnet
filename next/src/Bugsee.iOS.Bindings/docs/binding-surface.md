# What the iOS binding exposes, and why

Pinned SDK: Bugsee iOS 7.1.0 (`native.json`). The rule is "bind only what the new SDK requires".
`tests/Bugsee.iOS.Bindings.Tests/BindingSurfaceTests.cs` parses this file: the **Bound types** and
**Block types** tables must list exactly the interfaces and delegates in `ApiDefinition*.cs`, and
nothing under **Deliberately not bound** may appear there. Every type is `[Internal]`; the customer
API is the `Bugsee` assembly (`InternalsVisibleTo`). Every selector, enum value and option key is
extracted from the SDK by `scripts/extract-surface.py` into `native-surface.json` and compared by
the tests; none is typed from memory.

Two layers (next/README.md): the **wrapper layer** is the wrapper's own exchange with the SDK and
goes only through the object registered with `+[Bugsee setWrapper:]` (in the Objective-C glue,
reached from managed code through `BGSNetBridge` and the channel). The **public layer** is what the
customer-facing API forwards to.

## Bound types

| C# interface | ObjC name | Layer | Why it is needed |
|---|---|---|---|
| `BGSNetBridge` | `BGSNetBridge` | glue | Entry point to the glue: identity constants, delegate, channel accessor, launch / stop / showReportDialog / deleteCollectedData (the four calls that need the main-thread hop), identity refinement |
| `BGSNetWrapperDelegate` | `BGSNetWrapperDelegate` | glue | The small protocol managed code implements to receive lifecycle events, `vh` data requests, secure-rectangle polls and report hooks. Replaces implementing `BGSBugseeWrapper` in managed code |
| `BGSWrapperChannel` | `BGSWrapperChannel` | wrapper (SPI) | How the wrapper submits logs, network events and breadcrumbs (`requiresFiltering = true`). SDK-implemented, managed code only calls it. Only the timestamped `log`, `currentTimeMillis`, `addNetworkEvent:requiresFiltering:` and `addBreadcrumb:requiresFiltering:`: the untimestamped log and the flag-less breadcrumb are subsumed (timestamp -1 = now; flag is explicit) |
| `BGSReportContract` | `BGSReportContract` | wrapper (SPI) | The report a wrapper report handler edits (summary, description, email, severity, attributes, labels incl. atomic `replaceLabels:`, path/bytes attachments). Needed for the report proxy (workbook 8.3, 8.4). Screenshots and `updateFromReport` are left out until the facade needs them |
| `BGSAttachmentContract` | `BGSAttachmentContract` | wrapper (SPI) | Result type of the two `addAttachment...` calls (nil when refused); read-only here |
| `BGSEvent` | `BGSEvent` | public (BugseeExchange.h) | Parent protocol of `BGSBreadcrumb` (`timestamp`, epoch milliseconds) |
| `BGSBreadcrumb` | `BGSBreadcrumb` | public (BugseeExchange.h) | The breadcrumb object the channel and the user breadcrumb filter take |
| `BGSBugseeExchangeFactory` | `BGSBugseeExchangeFactory` | public (BugseeExchange.h) | Only to construct breadcrumbs (`+getExchangeFactory`). Construction is not an exchange with the SDK |
| `BugseeNetworkEvent` | `BugseeNetworkEvent` | public | The only usable network event type in 7.1.0 (the factory's `createNetworkEvent` returns nil); built by the wrapper for the channel, handed to the user network filter |
| `BugseeNetworkSanitizer` | `BugseeNetworkSanitizer` | public | A user network filter turns the built-in redaction off; the facade calls `defaultNetworkSanitizer` inside it to keep it |
| `BugseeLogEvent` | `BugseeLogEvent` | public | Parameter of the user log filter |
| `BugseeAttachment` | `BugseeAttachment` | public | Attachment for the customer's `createReport` / upload flow |
| `BugseeExtendedReport` | `BugseeExtendedReport` | public | What `createReport` returns; the customer edits it and uploads it |
| `BugseeNative` | `Bugsee` | public | The public static API the facade forwards to: user identifier, attributes, `upload`, `createReport`, `upload(report)`, the three filter setters, `defaultNetworkSanitizer`, `getExchangeFactory`. Named `BugseeNative` in C# only, to keep clear of the `Bugsee` namespace |
| `BugseeOptionKeys` | `(constants)` | public | One `[Field]` per exported `BugseeOption*` key, so no option key string is typed in C# (workbook 9.1, 9.6). Generated; value read from the native symbol at run time |

Enums (`StructsAndEnums.cs`): `BugseeSeverityLevel`, `BugseeCrashSignals`, `BugseeLogLevel`,
`BGSLogEventSource`, `BugseeNetworkType`. Generated constants: `LifecycleEvents.g.cs`
(`BugseeLifecycleEvents`, names with the `com.bugsee.lifecycle.` prefix already stripped by the
glue), because the SDK's `BGSLifecycleEvent*` are `static` constants in a header and cannot be
`[Field]`-bound.

## Block types

| C# delegate | Why |
|---|---|
| `BGSNetStartedHandler` | `started` of the launch helper |
| `BGSNetCompletionHandler` | `stop` and `uploadReport` completions |
| `BGSNetDeleteHandler` | `deleteCollectedData` completion |
| `BGSNetDataReplyHandler` | reply of a `vh` data request (the glue guarantees once-only; the request reaches the delegate on the main thread; the glue never answers for a silent delegate, the SDK bounds the request itself (500 ms, 50 ms once a wrapper timed out 3 times in a row)) |
| `BGSNetReportDoneHandler` | completion of a report hook (the glue guarantees once-only) |
| `BugseeLogFilter` | the user log filter |
| `BugseeLogFilterDecision` | its decision block |
| `BugseeNetworkFilter` | the user network filter |
| `BugseeNetworkFilterDecision` | its decision block |
| `BugseeBreadcrumbFilter` | the user breadcrumb filter |
| `BugseeBreadcrumbFilterDecision` | its decision block |
| `BugseeExtendedReportHandler` | `createReport` completion |

## Deliberately not bound

- `BGSBugseeWrapper` / `BugseeWrapper`: implemented in the glue (Objective-C), not in managed code. Managed code sees `BGSNetWrapperDelegate`. Keeping it out of C# also keeps the SPI contract out of the managed API.
- `+[Bugsee setWrapper:]`, `+[Bugsee registerExt:]`: called only by the glue, before launch.
- `BGSExtension`, `BGSDataRequestProvider`, `BGSDataRequestResultCallback`, `BGSReportHandler`: the glue adapts them (the reply is a block, once-guarded).
- `BGSNetworkEventContract`, `createNetworkEventWithTimestamp:...` on the factory: `createNetworkEvent` returns nil in 7.1.0 (iOS report 3.3). Use `BugseeNetworkEvent`. Never call it.
- `+[Bugsee launchWithToken:...]`, `+[Bugsee stop:]`, `+[Bugsee showReportDialog...]`, `+[Bugsee deleteCollectedDataOnDevice:...]`: reachable only through `BGSNetBridge`, so the main-thread hop cannot be bypassed. `relaunch*` likewise (not needed).
- `BugseeOptions`, `BugseeTheme`, `BugseeDelegate`, `+[Bugsee setReportHandler:]`, `BugseeReport`, `BugseeReportHandler`: options travel as an `NSDictionary` (keys from `BugseeOptionKeys`); the customer's report handler is served by the wrapper's own report hook, which runs first; the app delegate would be stolen from the app (workbook 4.6).
- `BugseeCrashHandlerType`: no requirement to pick a handler type yet; the key `BugseeOptionCaptureCrashHandlerType` is bound and takes a number.
- `BugseeOptionConfigDataEncryption`: exported symbol and registered option, but absent from the 7.1.0 public headers and not marked deprecated. Open question (ios-sync-report 6.7); not bound until answered.
- `BugseeLogger`, `BugseeLifecycleEventType`, `BugseeStatus`, `BugseeStyle`, `BugseeFrameRate`, `BugseeVideoQuality`: app-delegate / UI types; status comes from lifecycle events (workbook 4.6).
- Logging (`+log:...`), breadcrumbs, network events through the public API (`+addNetworkEvent:`, `+addBreadcrumb:`, `+log:level:requiresFiltering:`): the wrapper's own data goes through the channel, never through these.
- Blackout, secure views / rectangles (public), spans and transactions (`BGSSpan`, `BGSTransaction`), notifications, exceptions (`logException...`, `logError:`), `trace`/`event`, view hierarchy, appearance, `testCrash`, video preview, `ext:`, `getLaunchOptions`, `getHostLaunchOptions`: not needed by the first facade; add with the feature that needs them (and, for exceptions, after open question 3 of the iOS report is answered).
- Screenshots on `BGSReportContract`, `updateFromReport:`, `exportVideoToPath:`: need `UIImage` marshalling; no consumer yet.
- `BugseeFeedback`: out of scope (Swift source package, separate binding).
- `BugseeSwiftUI`, `BugseeCrashExtension`: Swift source targets, irrelevant to a net-ios binding.
- `BGSOptionsContainer`, `BugseeCommunicationManager`, `BugseeAPIRequest`, `BugseeAPIResponse`: SPI for add-ons.
