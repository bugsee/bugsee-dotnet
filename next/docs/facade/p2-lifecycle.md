# P2 Lifecycle and options (phase a): managed core, public members, seams, fakes

Rows A1 to A14 and E1 of the facade plan. Phase (a) only: everything that runs on the host with fakes. The native
implementations of the seam (phase b) wait for the P1 bindings; the exact members they need are listed below. Until phase (b)
the seam is the neutral one, so on a device `LaunchAsync` returns `LaunchResult.Unsupported` (documented, honest).

## Public API (namespace `BugseePlugin`)

| Member | Notes |
|---|---|
| `Task<LaunchResult> LaunchAsync(string appToken, BugseeLaunchOptions? options = null)` | Native call inline on the caller's thread; completes on an SDK thread. Never faults. |
| `void Launch(string, BugseeLaunchOptions? = null)`, `[Obsolete] Launch(Func<object>, string, IBugseeLaunchOptions? = null)` | Fire and forget; the provider is never called. A non-`BugseeLaunchOptions` implementation is ignored with a warning. |
| `enum LaunchResult { Launched, AlreadyRunning, Deferred, StopInProgress, InvalidToken, Refused, Unsupported }` | Order of checks: platform, seam started, token, option plan (invalid endpoint or crash mask gives `Refused`), in-flight launch, stop in progress, status (Launching/Launched give `AlreadyRunning`). The native answer "accepted" is `Launched` when the status is Launching or Launched, else `Deferred`; a native "no", a throw or the 30 s deadline is `Refused`. |
| `Task Stop()` | Completes at once when not running; concurrent stops share one native call; 10 s deadline. After the native completion the status is settled to `Stopped` (a late `Stopping` event is ignored until the next `Launching`/`Launched`). |
| `RelaunchAsync(BugseeLaunchOptions? = null)`, `Relaunch(BugseeLaunchOptions?)` | Managed `Stop` then `LaunchAsync` with the token of the last accepted launch, on both platforms (plan open question 5 decided: one behaviour, no second glue launch path). `null` options reuse the previous options object. No accepted launch before: `InvalidToken`. |
| `BugseeStatus Status`, `bool IsLaunched`, `event StatusChanged` | From native lifecycle events plus a one-time native seed (no change event for the seed). Raised on SDK threads. |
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

* The launch plan always carries a crash mask: the embedder's `BugseeCrashSignals`, else a raw `capture.crash-signals` custom value, else the interim
  default `ABRT|ILL|TRAP` plus `FPE` except on x86/x64 (`CrashSignalMask.DefaultForDotNet`, unchanged). On Android it is written as the NDK key (dropped and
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
* The manifest entry is **OFF**. `AndroidWrapperNative.NotifyWrapperReady` really calls `DotNetWrapper.NotifyWrapperReady()` and the controller releases on every path
  (a failing native `Start` included), but no production Android seam exists yet (`CreateLifecycleNative` has no Android implementation, so the runtime gets
  `NeutralLifecycle`, `IsAvailable=false`, release a no-op), so the release is unreachable from an app. Turning the meta-data on now would black out every
  recording forever. `HoldPairingTests.TheHoldIsNeverOnWhileNoAndroidSeamReleasesIt` fails if the meta-data appears without a seam that reports `IsAvailable => true`
  and forwards `ReleaseStartupHold` to `AndroidPlatformHost`; `PhaseB_TheAndroidRuntimeSeamIsAvailableAndForwardsTheRelease` and `TheShippedManifestAsksForTheHold`
  are skipped with a reason and are unskipped together with the meta-data in phase (b).

## Seam (phase b contract)

`Internal/Facade/Lifecycle/INativeLifecycle.cs`, neutral implementation `NeutralLifecycle`, fake `tests/Bugsee.Tests/Facade/Lifecycle/FakeNativeLifecycle.cs`.
The factory hook is `partial void CreateLifecycleNative(ref INativeLifecycle? native)` in `FacadeRuntime.Lifecycle.cs`; phase (b) adds
`Platforms/Android/Facade/Lifecycle/FacadeRuntime.Lifecycle.Android.cs` and the iOS twin (not created now).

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
| `ReadLaunchOptions(host)` | **ADD** `Bugsee.getLaunchOptions()` (OptionsContainer) and bound `getHostLaunchOptions()` | **ADD** `+[Bugsee getLaunchOptions]` and `+[Bugsee getHostLaunchOptions]` |
| `NativeSdkVersion`, `NativeSdkBuild` | `Bugsee.getSdkVersion()`, `getSdkBuild()` (bound, 7.5.1+) | framework `Info.plist` `CFBundleShortVersionString` (no API); build null |

Native members still missing from the bindings that this module needs from P1: Android `getLaunchOptions`; iOS `getLaunchOptions`, `getHostLaunchOptions`; nothing else.
Also needed in phase (b): a status source for iOS if the SDK ever offers one (`NoStatusSource` today), and the NDK-presence probe.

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

## Not verified (needs a device or the bindings)

* The release never happens on a device today: there is no production Android lifecycle seam (phase b), `ReleaseHold` is a no-op under `NeutralLifecycle`, and the manifest
  hold is OFF for that reason. The chain launch -> seam -> `AndroidPlatformHost.ReleaseStartupHold` -> `notifyWrapperReady` is only tested piecewise (controller with a fake, adapter core with fakes).
* Everything native: the seam has no platform implementation yet. Real launch order, the meaning of the launch callback versus the Launched event (`Deferred` versus `Launched`),
  the 30 s/10 s deadlines, and whether stop completion can precede the `Stopping` event (the late-event rule is a guess from the plan).
* Enum option values as integers on iOS; whether Android accepts the plain integer after conversion; defaults per platform of every option.
* `notifyWrapperReady` before launch is documented sticky/idempotent in the binding notes, not run here; recordings black before release (D-A).
* `MauiVersion` probe (assembly scan) and `DebuggableAttribute` on the entry assembly (null on Android where there is none) are unrun on devices.
* The crash handler strategy has no effect by design.

## Proposed README lines (G0 owns the README)

* Crash signals row: "the launch plan now applies the default (or the embedder's `BugseeCrashSignals`); `CrashHandlerStrategy` is reserved and inert."
* Android startup hold row: "OFF in the shipped manifest until phase (b) wires the Android lifecycle seam; the controller already releases on every launch path (fake-tested); option `AndroidLaunchOptions.StartupHoldRelease`; build opt-out requested (`BugseeAndroidStartupHold`). The meta-data is added together with the seam."
