# P3 requests to other modules

P3 touched only its own files. Anything below needs a change in a file another module owns (plan section 4.2); nothing was edited.

## To P1 (bindings)

The complete list of native members phase (b) needs, with iOS and Android names, is the table in `p3-data.md` ("Native mapping and what phase (b) needs from P1"). Summary of the **ADD** items:

- Both: `event`, `trace`, `addBreadcrumb` (+ breadcrumb factory use), `notify` x5, `startTransaction` x2, `startSpan`, the `Span`/`BGSSpan` members (`setName`, `setDescription`,
  `setAttribute`, `setStatus`, `startChildSpan`, `finish`, `finish(status)`), `SpanStatus`/`BGSSpanStatus`, `addSecureView`/`removeSecureView`, `addSecureWebView`.
- iOS only: `+log:level:`, `+startBlackout`, `+endBlackout`, `+isBlackout`.
- Android only: `addSecureActivity(String)` / `removeSecureActivity(Class)`.
- Not needed by P3: native `getActiveSpan` (the facade keeps the active span in an `AsyncLocal`), the public `addSecureRectangle` family.

## To P2 (lifecycle, options, hosts)

1. **C6**: the notification-bar trigger is an option, not an API. Add (or confirm) `AndroidLaunchOptions.NotificationBarTrigger` -> `reporting.triggers.notification-bar` (Android-only, default `false` since 7.6.0). P3 has no code for C6.
2. `INativePerformance.Session`: a value that changes on every SDK stop/relaunch so spans of a dead session are inert. Please expose a monotonic counter (for example on `FacadeRuntime.Core` or the lifecycle dispatcher) that the Android/iOS performance seam can read.
3. iOS: `IosPlatformHost` has no hook that exposes its `SecureRegionRegistry` without starting the adapter. Phase (b) uses `IosPlatformHost.EnsureStarted().SecureRegions` (and `.Lifecycle` for the span session), which starts the adapter as a side effect. Please add a side-effect-free accessor if starting early is a problem.
4. A14 (Android startup hold): `INativePrivacy.PublishSecureRectangles()` will call `AndroidPlatformHost.PublishSecureRectangles()`. The decision where `ReleaseStartupHold()` is called after the first publish following `Launched` stays with P2.

## To P4 (capture, filters, logging)

`BugseeBreadcrumb` and `BreadcrumbLevel` are defined by P3 (`Public/Data`). `SetBreadcrumbFilter(Func<BugseeBreadcrumb, BugseeBreadcrumb?>?)` should use these types, not define its own. The text property is `Text` (not `Message`: the
raw-message scanner forbids a `.Message` access). `BreadcrumbLevelNames` (P3) is pinned to `BreadcrumbLevelTable.ManagedNames` (P4), so changing the channel names fails a P3 test on purpose.

## To P6 (MAUI, appearance)

K3 fallback (rectangles of secure controls when the native `addSecureView` is not usable): use `FacadeRuntime.Current.Privacy.Registry` with your own owner id and your own surface/lane id,
and call `FacadeRuntime.Current.Privacy.PublishSecureRectangles()` after a change. Do not use the owner id `"manual"` or the lane id `"manual"`: they belong to `Bugsee.AddSecureRect`.
For the native-view route use `BugseePlugin.Platforms.BugseeSecureViews` (platform builds) or `PrivacyOperations.AddSecureView(...)`.

## To P1 (bindings): secure-view ordering

`BGSNetBridge.m` `addSecureView:`, `removeSecureView:`, `addSecureWebView:` use `BGSNetRunOnMain`, which runs inline on the main thread. A main-thread call can therefore overtake an earlier call still queued from a background thread (add queued, remove inline: remove runs first). Please make these three always dispatch_async to the main queue (FIFO, never waiting), keeping the other calls as they are. P3 documents the current behavior meanwhile.

## To G0 (foundation)

0. **Resolved by G0 (guard rescoped to exclude `Platforms/iOS/Facade`); kept for history.** Was: blocking for a green full test run. `tests/Bugsee.Tests/Adapters/iOS/IosLaunchAndPinsTests.TheWrapperLayerNeverUsesPublicSdkApisForItsOwnExchange` (a guard P3 must not edit) scans every file under `src/Bugsee/Platforms/iOS/**` and allows only `BugseeNative.GetExchangeFactory`. The phase (b) iOS seams (`Platforms/iOS/Facade/{Data,Privacy,Performance}/*.cs`) are the customer-facing public API forwards that P1's `p1-bindings.md` binds on purpose (`event:params:`, `trace:value:`, `notify...`, `log:level:`, `addBreadcrumb:`, blackout, spans, attributes, user identifier), so the guard fails with `IosNativePrivacy.cs calls BugseeNative.StartBlackout`. Please scope the guard to exclude `Platforms/iOS/Facade/**` (the rule it protects is about the wrapper's own exchange, not the customer API), P3 already asserts that `Platforms/iOS/Facade/**` never touches `BGSWrapperChannel` in its own `FacadeSeamsChannelGuardTests`. Still open: P3 did not and will not edit the G0 file. P3 did not rename or alias the calls to slip past the regex. The Android counterpart has no such scan.

1. README decisions table, proposed lines (G0 owns the file):
   - "Manual secure rectangles are dp (Android) / points (iOS), converted by the registry; the old SDK's Android pixels are a documented behavior change."
   - "The active span is an `AsyncLocal`; native thread-local active spans are never used."
2. `dotnet test tests/Bugsee.ApiSurface.Tests` in the default Debug configuration fails here (the Android binding Debug build has no `<package>` elements in this checkout: `BG8601`, then `CS0246 'Com'`); with `-c Release` it passes. The design-rules doc says plain `dotnet test`; consider noting `-c Release`.
