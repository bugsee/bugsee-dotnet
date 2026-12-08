# P2 Lifecycle and options: managed core (phase a), native seams (phase b)

Rows A1 to A14 and E1 of the facade plan. Phase (a): everything that runs on the host with fakes. Phase (b) (this branch after merging
`next-gen-facade-p1-bindings`): the Android and iOS implementations of the seam, written, compiled for both targets and unit tested on the host
through their logic, **never run on a device or a simulator** (see "Not verified"). Plain `net8.0` keeps the neutral seam, so there
`LaunchAsync` returns `LaunchResult.Unsupported`.

## Phase (b) at a glance

| Piece | Where | What it is |
|---|---|---|
| Android seam logic | `Internal/Facade/Lifecycle/AndroidLifecycleSeam.cs` | abstract `INativeLifecycle`: subscribe once (before the adapter starts, retried when it threw), status names, option conversion, at-most-once completions, never-throw callbacks. Host tested through `RecordingAndroidSeam`. |
| Android option typing | `Internal/Facade/Lifecycle/AndroidLaunchOptionConverter.cs` | plan option map to typed records (bool/int/float/string/enum with the Android enum class); rejected keys are collected by name in `AndroidOptionConversion.Rejected`; nothing reads that list yet, so `AndroidLifecycleSeam.Launch` drops them silently (they are not logged). |
| Android platform class | `Platforms/Android/Facade/Lifecycle/AndroidLifecycleNative.cs` (+ `AndroidOptionValues.cs`) | derives from the logic and overrides one native call or conversion per member. `IsAvailable => true` and `ReleaseStartupHold() => AndroidPlatformHost.Instance.ReleaseStartupHold()` are in this file because the hold guard reads them. |
| iOS seam logic | `Internal/Facade/Lifecycle/IosLifecycleSeam.cs` | same shape; plus `IosNativeValues` (NSNumber type classification, framework version acceptance). |
| iOS platform class | `Platforms/iOS/Facade/Lifecycle/IosLifecycleNative.cs` | calls `IosPlatformHost` (launch, stop, identity, delete through `IosAdapterCore`), reads the options with `BugseeNative.GetLaunchOptions/GetHostLaunchOptions`, and the framework bundle for the version. |
| Delete forward | `IosAdapterCore.DeleteCollectedData` | the core did not expose the glue delete; added (completion once, never throws, native throw gives `false`). |
| Manifest hold | `src/Bugsee.Android.Bindings/Native/AndroidManifest.xml` | `com.bugsee.wrapper-hold=true` is now declared (P1 file, change delegated to P2 by the plan). |

Both platform classes are registered by `partial void CreateLifecycleNative` in their own file, so the runtime gets the real seam on a device.

## Public API (namespace `BugseePlugin`)

| Member | Notes |
|---|---|
| `Task<LaunchResult> LaunchAsync(string appToken, BugseeLaunchOptions? options = null)` | Native call inline on the caller's thread; completes on an SDK thread. Never faults. |
| `void Launch(string, BugseeLaunchOptions? = null)`, `[Obsolete] Launch(Func<object>, string, IBugseeLaunchOptions? = null)` | Fire and forget; the provider is never called. A non-`BugseeLaunchOptions` implementation is ignored with a warning. |
| `enum LaunchResult { Launched, AlreadyRunning, Deferred, StopInProgress, InvalidToken, Refused, Unsupported }` | Order of checks: platform, seam started, token, option plan (invalid endpoint or crash mask gives `Refused`), in-flight launch, stop in progress, status (Launching/Launched give `AlreadyRunning`). The native answer "accepted" is `Launched` when the status is Launching or Launched, else `Deferred`; a native "no", a throw or the 30 s deadline is `Refused`. |
| `Task Stop()` | Completes at once when not running; concurrent stops share one native call; 10 s deadline. After the native completion the status is settled to `Stopped` (a late `Stopping` event is ignored until the next `Launching`/`Launched`). |
| `RelaunchAsync(BugseeLaunchOptions? = null)`, `Relaunch(BugseeLaunchOptions?)` | Managed `Stop` then `LaunchAsync` with the token of the last accepted launch, on both platforms (plan open question 5 decided: one behaviour, no second glue launch path). `null` options reuse the previous options object. No accepted launch before: `InvalidToken`. |
| `BugseeStatus Status`, `bool IsLaunched`, `event StatusChanged` | From native lifecycle events plus a one-time native seed (no change event for the seed). Raised on SDK threads. **Before the first launch the status is the seed, not necessarily `NotLaunched`**: Android reports `Stopped` on a fresh process (device-verified on API 33 and 29), iOS has no seed source so `NotLaunched`; a `NotLaunched` seed is ignored. Decision (2026-12-01, V finding `status.before-launch`/`status.transitions`): this is by design and behaviour is not changed; the public XML remark on `Bugsee.Status`/`BugseeStatus.NotLaunched` and the harness assertions were corrected to this contract (before-launch is `NotLaunched` or `Stopped`; the first `StatusChanged` starts from that same value). Use `IsLaunched`, not `Status == NotLaunched`, to ask whether Bugsee runs. |
| `Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout = null, CancellationToken = default)` | False on timeout, cancellation (the task is never canceled) and without a native SDK; zero or negative timeout is a status check. |
| `event LifecycleEvent` (`BugseeLifecycleEventArgs`: `Name`, `Type`, `ReportId?`), `SetLifecycleEventHandler(Action<BugseeLifecycleEventType>?)` | Unknown names are forwarded with `Type = Unknown` and their name. Mapping by explicit table, so the obsolete `Started/Resumed/Paused` are never produced. A throwing handler never stops the others and never puts its message anywhere. |
| `DeleteCollectedDataOnDevice()` (= `(true, false)`), `DeleteCollectedDataOnDevice(bool includingIntermediate, bool includingBundles = false)` | False at once with no native call while the SDK runs (Launching, Launched, Stopping, launch or stop in flight); 1.5 s cap. |
| `GetLaunchOptions()`, `GetHostLaunchOptions()` | Read-only copies, hidden keys (`$$ENDPOINT`, `$$WRAPPER`, `$$DEBUG`, `wrapper_info`) removed, null values dropped. |
| `BugseeVersionInfo Version` | Wrapper version from the assembly (build metadata dropped), native version/build from the seam; "unknown" where unavailable. |
| `IsSupported`, `GetInstance()` | Already G0. `IBugsee` mirrors every member above (reflection test). |

Options: `BugseeLaunchOptions` (internal constructor), `AndroidLaunchOptions`, `IOSLaunchOptions`, `IBugseeLaunchOptions` keep the previous
property names. Only what the embedder sets is stored and sent (the native default applies otherwise and differs per platform; the
getters read the documented old default until set, which is a view, not a claim about the native default). Added: `Endpoint`,
`CrashSignals`, `CrashHandlerStrategy`, `CaptureBreadcrumbs`, `MaxPendingReports`, `MaxPendingReportAge`, `DetectHang`, `DetectExit` (alias
`DetectAppExit`), `PerformanceEnabled`, `PerformanceSampleRate`, `StartupHoldRelease` (Android), plus the iOS keys `MonitorDiskSpace`,
`MonitorBluetoothStatus`, `CaptureOSLogs` and the Android `ReportHandlerCallbackTimeout`, `ReportingTriggerByBroadcast`,
`ReportingDefaultErrorPriority`. Setting an invalid number (negative, sample rate outside 0 to 1) is ignored with a warning that names the
property, never the value. Removed 7.x options that have no key (`VideoMode`, `ServiceMode`, `NetworkResponseReadAhead`, `ScreenshotToReport`,
`KillDetection`, `Style`) stay as `[Obsolete]` store-only properties that are reported by name and never sent. Unreleased 7.0 properties of the
working copy of the old SDK that have no released name (`HangFairLevelMs` and similar, `DetectEarlyCrash`, ...) were not carried over; reach any
SDK key with `SetCustomOption` (gated per platform: unknown and other-platform keys are dropped and listed by name in one warning).
`Reset()` is virtual as before; RS0022 is suppressed on the two platform classes because only they can be created.

The table property to key is `LaunchOptionMap` (checked by reflection and against the pinned option manifests). Enum-valued options cross as the
native integer value; **phase (b) must convert** (Android `FrameRate.fromIntValue`, `VideoQuality`, `IssueSeverity`, `LogLevel.fromRawValue`; iOS NSNumber).
Whether iOS accepts an integer for an enum key is unverified.

Named delegates: the previous SDK's \`BugseeLifecycleEventHandler\` and \`BugseeLaunchContextProviderHandler\` are NOT public here: the G0 guards (documentation and
nullability of the compiler-generated delegate members) cannot be satisfied by any delegate type, so the members take \`Action<BugseeLifecycleEventType>\` and
\`Func<object>\`. Lambdas and method groups compile unchanged; only code that declares a variable of the old delegate type breaks. See the requests file.

## Crash signals and the reserved crash-handler strategy

* The launch plan always carries a crash mask: the embedder's `BugseeCrashSignals`, else a raw `capture.crash-signals` custom value, else the default
  (source-evidenced, docs/facade/crash-mask-decision.md; not device verified) `ABRT|ILL|TRAP` plus `FPE` except on x86/x64 (`CrashSignalMask.DefaultForDotNet`, unchanged). On Android it is written as the NDK key (dropped and
  reported when the NDK module is absent); on iOS it travels only in `NativeLaunchRequest.Plan.CrashSignals` for the glue argument, never as a key. An invalid
  mask (unknown bits, `SdkDefault` combined) refuses the launch.
* Why SEGV and BUS are out of the default (research `crash-competitors.md`, `crash-dotnet-repos.md`): Mono and CoreCLR turn a managed null dereference into
  SIGSEGV/SIGBUS (SIGFPE on x86/x64) and consume it; a reporter installed after the runtime sees every one first and reports a bogus native crash (dotnet/android#9055).
  Dropping them loses genuine native SEGV; that trade-off is documented on `CrashSignals`. SIGABRT carries unhandled managed exceptions and runtime asserts and stays.
* `BugseeLaunchOptions.CrashHandlerStrategy` (`Default, ChainAtStart, Preload, Auto`, the names Sentry uses) is **reserved and inert**: it is stored and read back,
  never forwarded, and a test proves that no value changes the plan. It reserves the place for the native crash gate: Android Mono forward-first predicate or
  chain-at-start (never for SIGABRT, not below API 26, not on .NET 10.0.0 to 10.0.3 Mono), CoreCLR and iOS constructor preload. Nothing here claims it works.

## Android startup hold control

* The hold is released on every launch path (success, deferred, refused, native throw, invalid token, invalid options, already running, stop in progress, deadline)
  and on the Launched event, by `LifecycleController.ReleaseHold`: once released it is never repeated, a failed release is retried by the next call, a throw is swallowed.
  iOS never touches it. `StartupHoldTests` drive every path; `HoldPairingTests` is the manifest half.
* Public option: `AndroidLaunchOptions.StartupHoldRelease`: `AfterFirstPublish` (default; `ReleaseStartupHold` publishes the secure rectangles, then calls
  `notifyWrapperReady`) or `Early` (before the native launch call, still once).
* Build-time opt-out (MSBuild property path): **not implemented here** (the manifest is P1's file); requested in `p2-lifecycle-requests.md`: property
  `BugseeAndroidStartupHold` (default `true`) feeding the `com.bugsee.wrapper-hold` meta-data; `false` removes the hold. An app can also override the meta-data
  in its own manifest with `tools:replace`.
* The manifest entry is **ON** (decision of P1 "ON by default", flipped in the same change as the seam, test first). `AndroidLifecycleNative` reports
  `IsAvailable => true` and forwards `ReleaseStartupHold` to `AndroidPlatformHost.Instance.ReleaseStartupHold()` (publish the secure rectangles, then
  `notifyWrapperReady`), so the controller's release on every path now reaches native.
* The pairing is guarded in both directions by two independent guards: `HoldPairingTests` (host tests: `TheShippedManifestAsksForTheHold`,
  `TheHoldIsNeverOnWhileNoAndroidSeamReleasesIt`, `PhaseB_TheAndroidRuntimeSeamIsAvailableAndForwardsTheRelease`, `TheManifestDeclaresTheHoldExactlyOnce`,
  each seam-guard assertion proven able to fail by `TheSeamGuardCanFail`) and P1's `ProviderTests.HoldIsNeverOnWithoutAManagedCallerThatReleasesIt`
  (the manifest hold against a managed `NotifyWrapperReady` caller). After the merge the P1 guard was RED (`hold declared on = False, managed caller ... exists = True`),
  because phase (a) had put the caller in without the hold; the flip made it green and the manual mutations below break each half.
* Opt-out: only the app-manifest override (`tools:replace="android:value"` with `false`) exists; the MSBuild property is still a request to P1.

## Stop discards (decision, supersedes "queue what is produced after a Stop")

Product decision: the pre-launch policy stays "keep with the production stamp" (items produced while `NotLaunched`/`Launching`, before the first launch, are queued and stamped), but items produced AFTER a user-initiated stop are DISCARDED. Exact rules (`ProductionGate`, `FacadeRuntime.Recording`):

* **Opens** (`Begin`) when `Stop`/`StopAsync`/`RelaunchAsync` actually stops a running or starting SDK: the call reaches the native stop (status `Launching`, `Launched`, `Stopping`, or a launch in flight). It opens at the moment the stop is requested, before the native call, and stays open when the native stop throws or hits its 10 s deadline. A stop that completes at once because nothing runs (`NotLaunched`, `Stopped`, no native SDK) does NOT open it, so pre-first-launch items are kept. A stop the SDK does on its own (a native `Stopped` event with no user stop) does NOT open it (unchanged: the holder queues, capped).
* **Closes** (`End`) when the next `LaunchAsync`/`RelaunchAsync` is accepted past its argument, option, in-flight and stop-in-progress checks, before the native launch call. So a relaunch starts clean: anything produced between its stop and its launch was discarded, anything after the launch call is kept (and queued until `Launched` as before). If the native SDK definitively refuses that launch (callback `false` or a throw) while the status is still `Stopped`/`NotLaunched`, the window reopens; a refusal by the 30 s deadline does not (the native launch may still arrive).
* Items **queued before the stop are dropped** (not flushed, not kept): the native stop ends the session they belong to. Counted in `ChannelHolder.DiscardedAfterStopCount`, never kept.
* **What is discarded after a stop:** `Event`, `Trace`, `Log`, `AddBreadcrumb`, `Notify`, `SetAttribute`, `SetUserIdentifier` (with a value), `AddLogEntry`, `AddNetworkEvent`, the `HttpClient` handler events, the console and `Trace` listener captures, `StartTransaction`/`StartSpan` (an inert `NoopSpan`), `LogException`, `LogUnhandledException`, `Assert`, `Upload`, `ShowReport`, `CreateReport` (the callback gets `null`). Boolean members answer `false`. Exception hooks and the crash path are not touched.
* **Clears are not discarded:** `ClearAttribute`, `ClearAllAttributes`, `ClearUserIdentifier`, `SetUserIdentifier(null or "")` (a clear too) and every read still reach the SDK after a stop. A clear removes data rather than recording it, and dropping it would leave a value the app asked to erase in place for the next launch.
* **Thread safety:** the flag is volatile and published before the holder is told; the holder checks it and enqueues under its own lock, and its drop takes that lock afterwards. A produce racing a Stop is either discarded or cleared by the drop; none is left queued (Barrier test). A direct-to-native call (`Event`, `SetAttribute`, ...) that read the flag just before `Begin` is linearized before the stop and goes to the ending session.
* NOT VERIFIED on a device: what each native SDK does with calls it receives after its own stop (the wrapper no longer sends them, so this only matters for a native-side queue we cannot see), whether native attributes and the user id survive a stop and a relaunch (they are not cleared by the wrapper), and the exact order of the native `Stopped` event versus the stop completion.

## Seam contract (implemented in phase b)

`Internal/Facade/Lifecycle/INativeLifecycle.cs`, neutral implementation `NeutralLifecycle`, fake `tests/Bugsee.Tests/Facade/Lifecycle/FakeNativeLifecycle.cs`.
The factory hook is `partial void CreateLifecycleNative(ref INativeLifecycle? native)` in `FacadeRuntime.Lifecycle.cs`; phase (b) adds
the platform classes `AndroidLifecycleNative.cs` and `IosLifecycleNative.cs` (under `Platforms/Android/Facade/Lifecycle/` and `Platforms/iOS/Facade/Lifecycle/`), each registering the partial; there are no separate `FacadeRuntime.Lifecycle.<Platform>.cs` files.

| Seam member | Android (phase b) | iOS (phase b) |
|---|---|---|
| `IsAvailable` | true | true |
| `AndroidNdkPresent` | runtime probe of the NDK module (class `com.bugsee.library.BugseeNdk` present) | n/a |
| `Start(events)` | `AndroidPlatformHost.EnsureStarted()`, then `Lifecycle.Subscribe` (the host's `LifecycleDispatcher`) feeding `events` | `IosPlatformHost.EnsureStarted()`, `Lifecycle.Subscribe` |
| `ReadStatus()` | `Bugsee.getStatus()` (bound; `AndroidStatusSeeder`) | null (`status` not bound) |
| `Launch(request, started)` | `Bugsee.launch(Context, token, options, Callback1<Boolean>)` (bound) with `NativeLaunchRequest.Plan.Options` converted (enums by `fromIntValue`) | `BGSNetBridge launchWithToken:options:crashSignals:started:` (bound) via `IosLaunchCoordinator.Launch(new IosLaunchRequest(token, plan.Options, plan.CrashSignals), started)` |
| `Stop(stopped)` | `Bugsee.stop(Runnable)` (bound) | `BGSNetBridge stop:` (bound) via `IosLaunchCoordinator.Stop` |
| `ReleaseStartupHold()` | `AndroidPlatformHost.Instance.ReleaseStartupHold()` | not used |
| `RefineIdentity(version, build, context)` | `AndroidPlatformHost.RefineIdentity` (`DotNetWrapper.refineIdentity`) | `IosAdapterCore.RefineIdentity(build, context)` (the version stays the glue's) |
| `DeleteCollectedData` | `Bugsee.deleteCollectedDataOnDevice(boolean, boolean, Callback1)` (bound, 3-arg form 7.4.0) | glue `deleteCollectedDataIncludingIntermediate:...` (bound) |
| `ReadLaunchOptions(host)` | `Bugsee.HostLaunchOptions` / `Bugsee.LaunchOptions.ToMap()` (P1 added); values converted Java to managed for Boolean, Integer, Long, Float, Double, String and Enum (by name), anything else is null | `BugseeNative.GetHostLaunchOptions()` / `GetLaunchOptions()` (P1 added); NSString, NSNumber classified by `objCType`, anything else null |
| `NativeSdkVersion`, `NativeSdkBuild` | `Bugsee.getSdkVersion()`, `getSdkBuild()` (bound, 7.5.1+) | framework `Info.plist` `CFBundleShortVersionString` (no API); build null |

Native members this module needed from P1 (`getLaunchOptions` on both platforms, `getHostLaunchOptions` on iOS) were added by P1 and are used. One binding gap remains:
the Android enum classes `FrameRate` and `VideoQuality` (needed to build the values of `capture.video.frame-rate` and `capture.video.quality`) are not in the trimmed
binding (`Metadata.xml` whitelist of the options package); phase (b) builds them by Java reflection (`Class.forName(...).getMethod("fromIntValue", int)`) in
`AndroidOptionValues`, and `p2-lifecycle-requests.md` asks P1 to bind them. `IssueSeverity` and `LogLevel` are bound and used directly. iOS still has no status source
(`NoStatusSource`). The NDK probe is `Class.forName("com.bugsee.library.BugseeNdk")` (the class exists in the pinned 7.6.1 NDK artifact; a missing class means absent).

Behaviour decisions of the platform seams: the seam subscribes the managed observer once and starts the adapter on every `Start` (idempotent, retried when the first
attempt threw); a launch whose option conversion rejects a value still launches with the remaining options (the rejected key NAMES are known to the converter, they are not logged
because platform code logs nothing); a native throw on launch is reported as "not started" exactly once; every completion runs at most once and swallows exceptions of the app callback.
iOS passes the option map and the crash mask unconverted to the glue (`IosLaunchCoordinator`), the glue converts; the iOS version of `RefineIdentity` ignores the version (the glue's own).

## Decisions taken here

1. Relaunch is a managed stop plus launch (plan question 5). 2. `Launched` means accepted and running or starting (the callback means acceptance, not capture; ISR 5.7).
3. An invalid endpoint refuses the launch instead of falling back to the cloud. 4. The controller is per `FacadeRuntime` (tests override the runtime per async flow).
5. Timeouts: launch 30 s, stop 10 s, delete 1.5 s (`LifecycleTimings`), not yet backed by device measurements.

## Test evidence

* TDD pairs in the git log: options (red a7227cd, green de2ddc4), lifecycle controller (red f962c86, green b6caa1d), public members, hold pairing. Each red commit carries its
  failing summary line; the red commits include compiling stubs (so the failures are assertions, not compile errors).
* Suites: `tests/Bugsee.Tests/Options/Launch*`, `tests/Bugsee.Tests/Facade/Lifecycle/*`, `tests/Bugsee.Consumer.Compile/Probe.Lifecycle.cs`, and the existing ApiSurface guards
  (mirror, nullability, docs, naming, TFM parity).
* Mutation checks (each applied by hand to the source, tests run, source restored; "Failed N" is the number of failing tests):

    Options slice (tests/Bugsee.Tests/Options, filter FullyQualifiedName~Options; baseline 134 tests green)
    M1 map row MaxRecordingTime -> OptionKeys.MaxDataSize: Failed 3
    M2 iOS keeps raw crash-signals key (remove raw.Remove): first run Passed 133 (gap), test ARawCrashSignalsKey... added, rerun Failed 1
    M3 strategy leaks into options (writes capture.crash-handler-type): Failed 3
    M4 range check on negative ints removed (value < -1000000): Failed 1
    M5 invalid endpoint swallowed (no Failed plan): Failed 5
    M6 SEGV added to the default mask: Failed 10
    Lifecycle slice (tests/Bugsee.Tests/Facade/Lifecycle, filter FullyQualifiedName~Facade.LifecycleArea; 119 tests, green baseline)
    H1 no hold release on an invalid plan (endpoint/mask): Failed 1
    H2 no hold release on launch completion: Failed 7
    H3 early release option ignored: Failed 1
    H4 release success never latched: Failed 7
    H5 no release on a blank token: Failed 1
    H6 no release on AlreadyRunning/StopInProgress: Failed 2
    H7 release attempted on iOS: Failed 9
    H8 no release on the Launched event: Failed 1
    L1 late Stopping event not ignored after a settled stop: Failed 1
    L2 launch allowed while a stop is in flight: Failed 1
    L3 no launch deadline: Failed 1 (the test now asserts IsCompleted instead of hanging)
    L4 late native answer after the deadline wins: Failed 5
    W1 wait ignores the cancellation token: Failed 1
    S1 no stop deadline: Failed 1
    S2 concurrent stops not shared: Failed 1
    S3 stop completion does not settle the status: Failed 6
    D1 delete allowed while the SDK runs: Failed 3
    D2 no delete deadline: Failed 1
    O1 hidden option keys leak through GetLaunchOptions: Failed 1
    E1 a throwing handler stops the others: Failed 1
    R1 relaunch skips the stop: Failed 3
    C1 an accepted launch always Deferred: Failed 7
    A1 status not consulted for AlreadyRunning: Failed 2
    Public layer (filter FullyQualifiedName~PublicLifecycle, 26 tests)
    P1 LaunchAsync not inside Guard: Failed 1
    P2 Status not inside Guard: Failed 1
    P3 DeleteCollectedDataOnDevice() default flags wrong: Failed 2
    (red stub: public layer ignoring the runtime in use: Failed 24)

* Mutation M2 of the options slice was first a gap (the mask key stayed on iOS and nothing noticed): the test `ARawCrashSignalsKey...` was added in the green commit of that slice.

### Phase (b) evidence

* TDD pairs: red `0e990db` (assertion failures against compiling stubs: `Failed: 59, Passed: 913, Total: 972`; also red since the merge: the P1 test
  `ProviderTests.HoldIsNeverOnWithoutAManagedCallerThatReleasesIt`, `hold declared on = False, managed caller of notifyWrapperReady exists = True`), red
  `0e990db` is followed by a green commit with the seam logic, the option converter body and the iOS delete forward (`6b57818`: the 59 failures drop to `Failed: 5, Passed: 967, Total: 972`; the 5 left are the
  ones that need the platform files and the manifest), then red `8a76163` (`AFailedSubscribeIsRetriedByTheNextStart`, `Failed: 2`, `Expected ["subscribe", "ensure"], Actual ["ensure"]`), then the green commit
  with the platform classes, the manifest flip, the converter hardening and these docs. (The seam logic and the red tests of that second group were first one commit; it was split afterwards, the final tree is unchanged.)
* Never-throw guard for the stop completion: `AThrowingStopCompletionNeverReachesTheNativeThread` (Android and iOS). Mutation S1 below had survived all 225 lifecycle tests; the red commit
  carries the mutation itself (`Failed: 2, Passed: 976, Total: 978`, `Expected: null, Actual: System.InvalidOperationException: boom`) and the next commit restores the code (`Passed: 978`).
* Android class-loader change: red `5004572` (`AndroidOptionMapTests`: a throwing or null native option lookup must drop only that option; `error CS0103: The name 'AndroidOptionMap' does not exist in the current context`),
  green `92fe4c0` (`AndroidOptionMap`; the enum and NDK class lookups use the app class loader; `Passed: 980, Total: 980`).
* One guard no longer covers our folder: `IosLaunchAndPinsTests.TheWrapperLayerNeverUsesPublicSdkApisForItsOwnExchange` first got a P2 special case allowing
  `GetLaunchOptions` and `GetHostLaunchOptions` in `IosLifecycleNative.cs`, but merging g0 (`059338b`, from `b304601`) made it skip everything under `Platforms/iOS/Facade/**`,
  so that special case was dead and has been removed. The rule is now owned by `PlatformSeamGuardTests.TheIosLifecycleSeamCallsOnlyTheLaunchOptionReadsOnBugseeNative`
  (any `BugseeNative` call in `Platforms/iOS/Facade/Lifecycle` other than those two reads fails it; its self-test `TheNativeCallGuardCanFail` covers spacing, comments and strings).
  Mutation: a `SetUserIdentifier` call in `IosLifecycleNative.cs` fails it (Failed 1, `IosLifecycleNative.cs calls BugseeNative.SetUserIdentifier`).
* Final run (Release, 0 warnings, 0 errors, `dotnet build -c Release` of `Bugsee.Next.sln` for `net8.0`, `net8.0-android`, `net8.0-ios`): `Bugsee.Tests` 982 passed, 0 skipped (after the guard commits following 5004572 / 92fe4c0);
  `Bugsee.ApiSurface.Tests` 139; `Bugsee.Android.Bindings.Tests` 65; `Bugsee.iOS.Bindings.Tests` 122 passed, 0 skipped; Maui and Logging tests 1 each.
* Mutation checks of phase (b) ("Failed N" = failing tests; each mutation applied to the source, the project tested, the source restored):

    Hold pairing and platform guards
    P1 manifest meta-data removed: Failed 2 (host)
    P2 Android `ReleaseStartupHold` not forwarded (`=> true`): Failed 2
    P3 Android `IsAvailable => false`: Failed 2
    P4 iOS `IsAvailable => false`: Failed 1
    P5 Android platform posts work (`Task.Run`): Failed 1
    P6 iOS platform writes to the console: Failed 2
    P7 managed `NotifyWrapperReady` caller removed with the hold ON: Failed 1 (`Bugsee.Android.Bindings.Tests`, P1's guard)
    Option converter
    C1 LogLevel range unchecked: Failed 1
    C2 long overflow cast instead of rejection: Failed 1
    C3 rejected list carries the value: Failed 3
    C4 frame rate mapped to the quality enum class: Failed 2
    C5 NaN float accepted: first run Passed all (gap), `ANonFiniteFloatIsRejected` added, rerun Failed 2
    Seam logic
    A1 started callback not at-most-once: Failed 2
    A2 launch throw does not report "not started": Failed 1
    A3 Android subscribes on every Start: Failed 2
    A4 status names not mapped: Failed 4
    I1 framework version without the bundle check: Failed 2
    I2 NSNumber bool classified as integer: Failed 2
    I3 iOS release returns false: Failed 1
    I4 iOS crash mask dropped: Failed 1
    I5 iOS subscribes on every Start: Failed 1
    D1 iOS core delete without the throw guard: Failed 1
    D2 iOS core delete completion allowed to throw: Failed 1
    S1 `Once.Of(Action)` (the stop completion wrapper, Android and iOS) without its try/catch: first run Passed all (gap), `AThrowingStopCompletionNeverReachesTheNativeThread` added, rerun Failed 2
    (`Once.Of(Action<bool>)` without its try/catch was already caught: Failed 1)
  (A mutation that only changed a warning into an error was redone in a form that compiles; the incremental build after a restore can use a stale output, so the final run touched the sources first.)

## Ownership of shared files and P1's open request

P2 edited shared adapter and host files beyond the delegated manifest hold line (`IosAdapterCore`, `IosPlatformHost.Current` and `EnsureStarted`, a comment in `AndroidPlatformHost.cs`, the real `DotNetWrapper.NotifyWrapperReady()` call in `AndroidWrapperNative.cs`, a doc comment in `AndroidAdapterCore.cs`, two iOS test files); they are not P2-owned and are listed per file in `p2-lifecycle-requests.md` for their owner to accept. P2 also accepts P1's `BindingChannelNative.cs` edit (see the same file for the decision).

## Not verified (nothing below was run on a device, an emulator or a simulator)


- Android class-loader thread dependency: the NDK probe and the FrameRate/VideoQuality reflection use `Class.ForName(name, false, Application.Context.ClassLoader)` so a thread with no Java frame (a .NET threadpool thread after `ConfigureAwait(false)`) still finds com.bugsee.* classes. Not run off the main thread on a device; a lookup failure drops only that option (host-tested), but a missed NDK probe would drop capture.crash-signals.
* The whole chain launch -> `AndroidLifecycleNative` -> `Bugsee.Launch(Context, token, map, Callback1)` is compiled but never ran. Unverified in particular: that
  `Application.Context` is a usable Context for the SDK at that point; that `Java.Lang.Boolean/Integer/Float/String` values are accepted by the SDK for the keys (the
  option types come from tables extracted from the pinned SDK, not from a run); that the reflective `FrameRate.fromIntValue` and `VideoQuality.fromIntValue` calls return an
  object that `JavaCast<ISerializable>` accepts; that `IssueSeverity.FromIntValue` and `LogLevel.FromRawValue` return the right constants for the integers the options carry; the NDK class probe; that the options map type crosses JNI as `Map<String, Serializable>`.
* The hold is ON in the manifest and the release is wired, but never observed: that `notifyWrapperReady` before launch is sticky and idempotent (documented in the binding notes
  only), that recordings are black before the release and not black after (D-A), that the release on `Launched` really lands before the 15 s SDK warning, and that a bindings-only app
  that never calls the facade stays black (by design: it must release or opt out).
* iOS: `IosLifecycleNative` compiled only. `NSBundle.FromClass(new Class("Bugsee"))` returning the framework bundle (and `com.bugsee.Bugsee.ios` as its id) is read from the pinned
  xcframework `Info.plist`, not from a run; a statically linked build would return null (by the bundle id rule); `NSNumber.ObjCType` classification of values returned by
  `getLaunchOptions`; whether iOS accepts an integer for an enum-valued key (unchanged open point); the glue's main-thread hops for launch, stop and delete.
* Real launch order and meaning of the callback versus the `Launched` event (`Deferred` versus `Launched`), the 30 s/10 s/1.5 s deadlines, whether stop completion can precede the
  `Stopping` event (the late-event rule is a guess from the plan), and the default values of every option per platform.
* `AndroidNdkPresent` decides whether the crash-signals key is sent; a wrong answer silently drops it (the SDK drops unknown keys).
* `MauiVersion` probe (assembly scan) and `DebuggableAttribute` on the entry assembly (null on Android where there is none) are unrun on devices.
* The crash handler strategy has no effect by design.
* No test runs the platform classes themselves (they only compile in the device targets): their thinness is guarded by source scans (`PlatformSeamGuardTests`), not by behaviour.

## Proposed README lines (G0 owns the README)

* Crash signals row: "the launch plan now applies the default (or the embedder's `BugseeCrashSignals`); `CrashHandlerStrategy` is reserved and inert."
* Android startup hold row: "ON in the shipped manifest; the Android lifecycle seam releases it on every launch path and on the Launched event (host-tested with fakes, never run on a device); option `AndroidLaunchOptions.StartupHoldRelease`; app-manifest opt-out with `tools:replace`; MSBuild opt-out (`BugseeAndroidStartupHold`) requested from P1; guarded in both directions by `HoldPairingTests` and `ProviderTests`."
