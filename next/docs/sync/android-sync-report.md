# Android sync report: wrapper workbook (written against 7.3.0) vs Android SDK 7.6.1

Read-only audit. Nothing was committed, pushed or commented. Evidence labels: **[src]** read from source at the tag, **[pom]/[aar]** read from the published Maven artefact, **[plugin]** read from the Gradle plugin repo/jar, **[inferred]** my reading, not measured. No device runs were done, so every runtime-behaviour claim is "source-read", never "measured".

Clones used (all under `.../scratchpad/android/`): `src` (bugsee-android, checked out at `v7.6.1`), `plugin` (bugsee-android-gradle-plugin, at `v4.1.1`), `dl/` (Maven Central AARs/jars/POMs). Paths below are relative to `src/` unless stated; `L/` = `library/src/main/java/com/bugsee/library/`.

---

## 1. Versions

| Item | Value | Evidence |
|---|---|---|
| Tag for 7.6.1 | `v7.6.1` = `95a968c01` (2026-11-26); `version.txt` = `7.6.1` | [src] `git show v7.6.1:version.txt` |
| Workbook baseline | `v7.3.0` = `beb390dc0` (2026-09-29); `version.txt` = `7.3.0` | [src] |
| Intermediate tags | 7.3.1, 7.4.0, 7.4.1, 7.4.2, 7.5.0, 7.5.1, 7.6.0, 7.6.1 (115 commits between 7.3.0 and 7.6.1) | [src] |
| Maven Central | `com.bugsee:bugsee-android` latest/release = 7.6.1; 7.3.0 to 7.6.1 all present | [pom] maven-metadata.xml |
| Gradle plugin on Central | `com.bugsee:bugsee-android-gradle-plugin` 4.1.1 latest; 4.0.5, 4.0.6, 4.0.7, 4.0.8, 4.1.0, 4.1.1 present. The plugin repo also has a tag `4.1.2` that is NOT on Central | [pom] [plugin] |
| minSdk / targetSdk / compileSdk | 21 / 35 / 36 (unchanged floor). Core AAR manifest `<uses-sdk minSdkVersion=21>` | [src] `build.gradle.kts:92-94`, [aar] manifest |
| Plugin minimums | AGP 8.6.0, Gradle 8.7 (README). Plugin `sdk-min-version.txt` = 7.5.0 at 4.1.1 (was 7.2.0 at 4.0.7) = floor for the plugin's core auto-add | [plugin] `README.md:7`, `sdk-min-version.txt` |
| main vs 7.6.1 | `origin/main` is 110 commits ahead. Contract-level differences on main only: new option `com.bugsee.option.detect.exit.memory_limit` (`DetectAndReportExitMemoryLimit`), doc changes to `Report.setScreenshotAsync` (upload from the completion callback) and `ReportHandler` (throwing handler semantics), `createReport`/`upload(Report)` refused unless launched (#850). PR #867 (attachments: 5 per report, 3 MB each) is OPEN, not merged | [src] `git diff v7.6.1 origin/main -- .../contracts`; `gh pr view 867` |

### sdk-version spec: is it shipped?

**Yes, from 7.5.1, not 7.5.0.** `Bugsee.getSdkVersion()` and `Bugsee.getSdkBuild()` are absent at v7.5.0 and present at v7.5.1, v7.6.0, v7.6.1 (`L/Bugsee.java:78,93`; `library/api/library.api` lines for both). The spec's statement "unreleased at 7.5.0" is correct but now stale: replace with "7.5.1". Values: `BuildConfig.VERSION_NAME` (first line of `version.txt`, `-SNAPSHOT` suffix unless `RELEASE=true`) and `BuildConfig.BUILD_CHECKSUM` (short git hash). Signature `()Ljava/lang/String;`, static, on `com.bugsee.library.Bugsee` [src]. A wrapper must probe (older SDKs lack them): any binding for <=7.5.0 would need `getMethod`-style probing (rule 7 of the spec).

---

## 2. Public API delta (7.3.0 to 7.6.1)

Method-level diff of `Bugsee.java` and `library/api/library.api` filtered to the public surface [src]:

**New public methods on `Bugsee`**
- `static String getSdkVersion()`, `static String getSdkBuild()` (7.5.1).
- `static void addBreadcrumb(Breadcrumb, boolean requiresFiltering)` (7.5.0). `false` records as given: no app breadcrumb filter, and no default URL redaction of `http` breadcrumbs. Caller must redact. (`L/Bugsee.java:1448`)
- `static void deleteCollectedDataOnDevice(boolean includingIntermediate, boolean includingBundles, Callback1<Boolean>)` (7.4.0). Old 2-arg overload kept, now means "keep finished bundles". Matches workbook 12.7 ("expose both flags").
- `static void logException(Throwable, String domain, int skipFrames)` (7.4.0).

**Deprecated**
- `Bugsee.logException(Throwable, Map<String,Object>)` is `@Deprecated` (7.4.0). Only keys `domain` and `skipFrames` are read; `labels` and `includeVideo` were never applied and are ignored (`L/Bugsee.java:~800-830`). Workbook Part 11 "`includeVideo` is a dead option" is confirmed and now documented upstream.
- Already deprecated in 7.x vs 6.x (migration doc): `addSecureViews(int, Activity)` returns `false`.

**New public types**
- `contracts/lifecycle/LaunchResult`, `RelaunchResult`, `StopResult` enums (in `library.api`, `@Keep`). **They are NOT reachable from any public `Bugsee.launch/relaunch/stop` overload.** `BugseeInternal` takes `Callback2<Boolean, LaunchResult>` but the public `Bugsee` overloads still take `Callback1<Boolean>` / `Runnable` (`grep LaunchResult L/Bugsee.java` returns nothing; used only in `L/BugseeInternal.java:45-48,172-227`). So: no new public result-reporting API for a binding to expose; the behaviours (below) still apply to the `Boolean`.
- `contracts/capture/BugseeCaptureStopResult`, `contracts/detection/CrashHandlingState` (`@RestrictTo(LIBRARY)`, internal), `NetworkEvent.isOverride()/setOverride(boolean)` (default methods), `Callback.runGuarded(...)` statics.
- NDK module: `com.bugsee.library.contracts.options.CrashSignals` (int bitmask constants `NONE, SEGV, ABRT, BUS, FPE, ILL, TRAP, ALL, DEFAULT`, `resolve(int)`) and option key `NdkOptions.CrashSignals = "com.bugsee.option.capture.crash-signals"` (7.5.0) [src] `ndk/api/ndk.api`.

**Behaviour changes in public API (design-relevant)**
- `Options.ReportingTriggerByShake` and `ReportingTriggerByNotification` default flipped **true -> false** (`L/options/OptionsDescriptors.java:135,137` at v7.3.0 vs v7.6.1; first seen at 7.6.0). A wrapper that relied on shake-to-report by default now gets none. Screenshot and broadcast triggers were already false.
- `Options.DetectAndReportCrash = false` now also disables NDK crash detection (7.3.1, #227), regardless of `detect.crash-ndk`.
- `Options.CaptureLogs = false` now turns off only automatic capture (logcat, stdout/err, WebView console, wrapper-captured runtime output); `Bugsee.log()` is always recorded and `CaptureLogsLevel` does not apply to it (7.4.0, #253). The Javadoc explicitly includes "the output a cross-platform wrapper captures from its own runtime" in what the option governs.
- `Options.Duration <= 0` is ignored; default 60 s used.
- `startBlackout()` / `endBlackout()` / `isBlackout()` may be called **before** `launch`; the blackout is applied at launch, `BlackoutStarted` fires right after `Launched`; `stop()` ends a blackout (`BlackoutEnded` right before `Stopped`); `relaunch` keeps it (7.4.0, #248).
- `stop()` is async; a `launch` made before it completes is refused (callback `false`). `stop(Runnable)` callbacks run exactly once, join an in-progress stop (7.3.1/7.4.0), and may run on the calling thread. `relaunch(..)` always calls back exactly once; a `stop` cancels a pending relaunch; relaunch while another is in progress joins it and ignores the new options (7.4.2).
- `launch(...)` with options when SDK already launched/auto-initialised: options are dropped; callback still receives `true` (compat), the internal result is `ALREADY_LAUNCHED_OPTIONS_IGNORED` (`L/contracts/lifecycle/LaunchResult.java`).
- Network: one request can reach the network filter as several events; supplements carry `isOverride() == true` and may be answered out of order (7.3.1, #234). Filter answers must be keyed by event id, not assumed in order.
- Every `set*Filter`/`setWrapper`/`setLifecycleEventsListener`/`setReportHandler` Javadoc now says the SDK holds the object **strongly**; do not capture an Activity/Fragment/View in it (matters for a .NET callback proxy: a Java-side proxy holding a managed peer via GC bridge must not pin an Activity).
- `Report.setScreenshot*`, `clearAttachments()` are no-ops after the report is submitted; `Attachment.openStream()` returns `null` after submit and the stream is unbuffered (7.3.1, #371). `Report.addAttachment(path)` content must be written before submit.
- Core manifest: `ScreenCaptureRequestPermissionsActivity` gained a long `android:configChanges` list; `POST_NOTIFICATIONS`, `INTERNET`, `ACCESS_NETWORK_STATE`, signature permission `${applicationId}.permission.BUGSEE_TRIGGER_REPORT` are declared [aar] manifest.

**Removed**: the `remoting` and `ai` modules were removed from `settings.gradle.kts` ("unpublished, unused remoting module", #365). `bugsee-android-remoting` returns 404 on Central. The Gradle plugin still lists a `Remoting` ExtensionSpec (harmless).

**Observation (not in workbook):** `docs/migration-6.x-to-7.x.md:285-287` says `IssueSeverity.Critical` is removed in 7.x. Source at v7.6.1 still has `Critical(4)` in `contracts/options/IssueSeverity.java` (`VeryLow=1, Medium=2, High=3, Critical=4`; I did not print `Blocker`). The workbook 8.5.2 says `Blocker=5`. Re-extract the enum from the pinned AAR rather than trusting either doc [inferred, partial read].

---

## 3. Wrapper integration API delta (internal contracts)

`BugseeWrapper.java` (interface: `getWrapperVersion/Build/Type`, `getContext`, `onLifecycleEvent`, `onWrapperChannelAvailable`, `getSecureRectangles(int display)`, plus inherited `DataRequestProvider.requestData` and `ReportHandler`) is **byte-identical** between 7.3.0 and 7.6.1 [src] `git diff v7.3.0 v7.6.1 -- .../BugseeWrapper.java` is empty; `DataRequestProvider`, `DataRequestTypes` (`"vh"`, `VIEW_HIERARCHY_TIMEOUT_MS = 500`) and `LogSource` are unchanged too. Both `BugseeWrapper` and `BugseeWrapperChannel` are in `library/api/library.api` and the packaged `classes.jar` [aar].

`BugseeWrapperChannel` additions (all `default` methods, so they are additive and source/binary compatible):

| Member | Since | Detail |
|---|---|---|
| `long TIMESTAMP_NOW = -1L` | 7.5.0 | Any negative = "stamp with SDK now" |
| `void log(tag, message, level, source, long timestampMillis)` | 7.5.0 | Time on the SDK clock. Future -> now; before session start -> session start. Default impl ignores the time and calls the 4-arg `log` |
| `long currentTimeMillis()` | 7.5.0 | Impl returns `TimeUtils.monotonicWallTimeMillis()` (`L/BugseeWrapperChannelImpl.java`), epoch-based but not moved by device-clock changes. Default returns `System.currentTimeMillis()` |
| `void addBreadcrumb(Breadcrumb, boolean requiresFiltering)` | 7.5.0 | Default calls the 1-arg form (cannot honour `false`) |
| `void onWrapperReady()` | 7.5.0 | **New design-relevant hook**, see below |

`BugseeWrapperChannelImpl.log` still collapses `source` through an allow-list: `Custom, WebView, StdOut, StdErr, Unknown` pass; anything else (incl. `null`) becomes `Custom`, with a once-per-process warning for reserved sources (`:~112-135`). `addNetworkEvent(event, requiresFiltering=false)` still skips both the custom filter and the default sanitizer (`L/capture/providers/network/BugseeCaptureDataProviderNetwork.java:316,394`).

Other contract changes a wrapper author may touch:
- `LogEventConsumer.addLogEvent(..., long timestampMillis)` and `BreadcrumbConsumer.addBreadcrumb(..., boolean)` default overloads (consumer side, not implemented by wrappers).
- `ReportingRequest`: recovered requests are no longer persisted by `openForGeneration`/`setRecovered` (persist after payload registered); new `setRecoveredUptimeSeconds(long)`; new `environment.app.uptime_s` (7.4.x/7.5.0). Internal, but it changes when a recovered report appears on disk.
- `Options.java` core: **no new option keys** between 7.3.0 and 7.6.1 (only doc edits and two default flips). `$$ENDPOINT`, `$$WRAPPER`, `$$DEBUG` unchanged (`L/options/OptionsDescriptors.java:166-168`).

### New: the wrapper startup hold (`com.bugsee.wrapper-hold` + `onWrapperReady()`), 7.5.0

- Manifest `<meta-data android:name="com.bugsee.wrapper-hold" android:value="true"/>` makes the SDK black out **every display** (video, touches, view hierarchy, screenshots) from the first frame until the wrapper calls `channel.onWrapperReady()` (`L/BugseeInitProvider.java:68-72,404-409`, `L/BugseeInternal.java:1560-1612`).
- It also applies on a manual `Bugsee.launch` if the meta-data is present (backstop at `L/BugseeInternal.java:298`, `applyWrapperHoldIfRequested(LaunchMetaData.get())`).
- `setWrapper(...)` neither starts nor ends the hold. `onWrapperReady()` before launch is sticky (hold never starts). Idempotent. Dropped if the channel is no longer current. If meta-data is set and `onWrapperReady()` is never called, recording stays black and the SDK warns (tag `Bugsee`) after 15 s (`WRAPPER_HOLD_WARN_DELAY_MS`; I did not print the constant, 15 s is from the Javadoc).
- Independent of `startBlackout()`: `onWrapperReady()` never ends an app-requested blackout (`BugseeSecureViewsManager.setWrapperHold`).
- Design consequence for .NET: decide whether the bindings AAR ships this meta-data. If it does, .NET must call `onWrapperReady()` once its managed side has published secure rectangles; if the managed runtime never starts (e.g. app doesn't call the .NET init), recording is black forever. If it does not, there is a privacy window between `BugseeInitProvider` launch and managed secure-rect publication (workbook 6.6.4 "unpublished window"). The workbook does not mention this at all.

---

## 4. Workbook claims, part by part

Status: **TRUE** = still true at 7.6.1; **CHANGED** = no longer true / needs editing; **NEW** = workbook silent, SDK added something; **UNVERIFIED** = needs device, or not an Android claim.

### Header / Part 0 / Part 1

| Claim | Status | Evidence |
|---|---|---|
| 0.3 Android floor "7.3.0", things "not in 7.2.0" | CHANGED (floor should move) | Several design-relevant items arrive after 7.3.0: unhandled-exception single report (7.3.1), `onWrapperReady`/hold, timestamped `log`, `currentTimeMillis`, breadcrumb `requiresFiltering` (7.5.0), `getSdkVersion` (7.5.1), shake/notification defaults off (7.6.0). A new wrapper should pin >= 7.6.1 and not carry fallbacks for 7.3.0 unless it must support it. |
| 0.3 Android Gradle plugin min "4.0.7" | TRUE but incomplete | 4.0.7 introduced the table-driven strip (see 1.4/2.2 below). 4.1.1 is current on Central. 4.1.0 changed NDK symbol upload default (below). Plugin needs AGP >= 8.6.0, Gradle >= 8.7 [plugin README:7]. |
| 0.3 Android `minSdk` 21 | TRUE | `build.gradle.kts:94`, core + ndk AAR manifests |
| 0.2 `DataRequestProvider` Javadoc vague; only caller asks `"vh"`, String reply, 500 ms | TRUE | `contracts/internal/DataRequestTypes.java` (`VIEW_HIERARCHY="vh"`, 500 ms); `L/capture/providers/vh/BugseeCaptureDataProviderViewHierarchy.java:88,95,200-201` (1000 ms snapshot timeout, 250 ms margin) |
| 1.1.4 mavenLocal pinning trap | UNVERIFIED (not SDK) | n/a |
| 1.2 NDK is a separate artefact; core alone gives no native crash | TRUE | core AAR has only `libbugsee-native.so`; `bugsee-android-ndk` AAR carries `libbugsee-crashcp/-crashpad-handler/-crashpad-trampoline.so` [aar]. 7.3.1 also: `detect.crash=false` disables NDK detection |
| 1.2.3 library-name counts (3 on cold start, 4 across a signal crash) | UNVERIFIED | Inventory consistent (4 names total across the two AARs) but I did not run a device. `libbugsee-native.so` lazily degrades if absent (7.5.0, #360/#366 "degrade gracefully when native libraries are unlinked") |
| 1.3 Optional modules `{ndk,feedback,okhttp,ktor-2,ktor-3,cronet,compose,leak}` | TRUE | All eight present on Central at 7.6.1 (HTTP 200 on each `.pom`). `remoting` does not exist |
| 1.4 Plugin 4.0.6 skips injection for R8-minified classes; fixed in 4.0.7 | TRUE (consistent) | git history: commit `a82e98c` "skip R8-minified classes", release 4.0.7 `dfd2c18` (2026-09-19) [plugin] |
| 1.4.2 `libbugsee*.so` distinct-name count 1 broken / 3 fixed | UNVERIFIED | device-only |
| 1.5, 1.6 bridge null/surrogate, error-leak rules | UNVERIFIED (host-bridge) | Android SDK side: `Bugsee.setAttribute(name, Serializable)` accepts String/Integer/Long/Float/Double/Boolean/`Set<String>`, 1024 chars per value, 25 KB total (`L/Bugsee.java:1544-1556`). The per-value cap and types in 3.5.1/3.5.3 are TRUE. The 2^63 `longValue()` claim and persisted float widening were not re-verified |

### Part 2: Registration before launch

| Claim | Status | Evidence |
|---|---|---|
| 2.1 SDK reads the wrapper during env build and handler dispatch in `launch()`; late registration fails only on post-crash relaunch | TRUE | `BugseeEnvironment` still holds `volatile mWrapper` read on demand; `BugseeLifecycle.dispatchEvent` reads the wrapper at dispatch (`L/BugseeLifecycle.java:43`); capture VH provider resolves it once per pass (`...ViewHierarchy.java:~150-165`) |
| 2.2 `ContentProvider` at `initOrder=200`; core `BugseeInitProvider` is `initOrder=100` | TRUE | core manifest `android:initOrder="100"` [aar]; NDK provider manifest uses 200 with comment that it must run first [aar]. `BugseeExtensionInitProviderBase.java` Javadoc: all extension providers use 200 |
| 2.2.2 Extend `BugseeExtensionInitProviderBase`; it wires `BugseeContextProvider` first | TRUE | `L/BugseeExtensionInitProviderBase.java`: `final onCreate()` calls `BugseeContextProvider.setApplication(ctx)` then `onExtensionCreate()`; all ContentProvider CRUD methods are `final` no-ops. Public in `library.api` (line 129) |
| 2.2.3 Call `Bugsee.setWrapper(...)` from `onExtensionCreate()` | TRUE | `setWrapper` is a synchronized registration under `mWrapperLock`, delivers the channel inside (`L/BugseeEnvironment.java:707-740`) |
| **Naming trap: plugin strips `^.*\.Bugsee[A-Za-z0-9_]+InitProvider$` on every plugin version; do not name the provider `Bugsee<X>InitProvider`** | **CHANGED, stale since plugin 4.0.7** | The regex was removed in release 4.0.7 (`git log -S'A-Za-z0-9_]+InitProvider'` shows `dfd2c18` removing it). From 4.0.7 the strip is a closed table `ExtensionSpec.KNOWN` of nine exact FQNs (Feedback, Remoting, Compose, Ndk, OkHttp, Ktor2, Ktor3, Cronet, Leak) and "an unlisted provider — a wrapper's, a customer's, or an SDK extension newer than this plugin — is left in the manifest" [plugin] `instrumentation/extensions_init/ExtensionSpec.kt:1-60`; `manifest/ManifestModifier.kt:141-165`. Plugin 4.0.5/4.0.6 and earlier DO still match the regex (they are on Central), so keeping the "do not name it Bugsee*InitProvider" rule is a cheap safe default, but "on every plugin version" is false. A test pinning the regex (2.2.5) is now pinning a rule that no longer exists in 4.0.7+; pin the exact FQN table instead, or simply pick a non-`Bugsee`-prefixed name and also test against 4.0.6 if you support it. Also note the exact-FQN match means a provider named exactly `com.bugsee.library.BugseeNdkInitProvider` etc. would still be stripped |
| 2.4 Register type+version natively, refine later | TRUE | `setWrapper` replaces wrapper and channel atomically; old channel retired (`isCurrentWrapperChannel`) |
| 2.5 "Android's methods are thread-safe and are called on the bridge's own thread" | TRUE (source-read) | `launchOnce` is `static synchronized` (`L/BugseeInternal.java:186`); `stop`/`relaunch` synchronized (`:513,:700`). Note: `deleteCollectedDataOnDevice` listener is "called on the main thread" per Javadoc |

### Part 3: Identity

| Claim | Status | Evidence |
|---|---|---|
| 3.1 getWrapperType/Version/Build/getContext | TRUE | `BugseeWrapper.java:73,92,112,133` (unchanged) |
| 3.4 `$$WRAPPER` option read only when no wrapper object is registered; Android stringifies non-string context | TRUE (source-read) | `L/EnvironmentInfoProvider.java:54,388-421`: live wrapper wins (`return live`), else `serializeWrapperOption(options.getOption("com.bugsee.option.$$WRAPPER"))`; shape `{type, version, build?, context?}`. Option is `HashMap.class`, hidden (`OptionsDescriptors.java:168`) |
| 3.5 attributes: types, 1024 cap | TRUE | `L/Bugsee.java:1544-1556` (also 25 KB total, not in workbook) |
| 3.7 empty user identifier | UNVERIFIED | not re-read |

### Part 4: Lifecycle events

| Claim | Status | Evidence |
|---|---|---|
| 4.1 events dispatched by name, prefix `com.bugsee.lifecycle.` | TRUE | `contracts/lifecycle/LifecycleEvents.java` constants; no new event names between 7.3.0 and 7.6.1 (only Javadoc on `BlackoutStarted`). 16 `String` constants |
| 4.4 events arrive off main thread; event before `setWrapper` lost | TRUE | `BugseeLifecycle` posts via `BugseeHandlers.getAux()` (`L/BugseeLifecycle.java:51-56`), wrapper read at dispatch |
| 4.6 only Launching/Launched/Stopping/Stopped are transitions | TRUE | unchanged |
| 4.7 `RelaunchedAfterCrash` is from ApplicationExitInfo; fires without a report | TRUE | `L/BugseeLifecycle.java:27-34` process-lifetime latch `dispatchRelaunchedAfterCrashOnce` fired by two detectors |
| 4.5 `BugReportingActivity.java:142,421` line refs | UNVERIFIED | line numbers not re-checked; file changed in 7.x |
| NEW | `BlackoutStarted` is now also fired after `Launched` when blackout was requested pre-launch; `BlackoutEnded` fires right before `Stopped` on stop | `LifecycleEvents.java` Javadoc [src] |

### Part 5: Wrapper channel

| Claim | Status | Evidence |
|---|---|---|
| 5.1 channel delivered synchronously inside `setWrapper`, under the registration lock; same wrapper re-register is a no-op; new instance retires old channel silently | TRUE | `L/BugseeEnvironment.java:707-747` (`mWrapper == wrapper` early return; reentrant lock; deadlock warning) |
| 5.1.4 calls dropped when not launched | TRUE | `BugseeWrapperChannelImpl.isLive()` only checks registration; launched-state decided by `BugseeInternal` (comment `:~160`) |
| 5.2.1/5.2.2 source allow-list; null -> `Custom` on Android | TRUE | `BugseeWrapperChannelImpl.toWrapperSource` |
| 5.2.3 `tag` reaches Android | TRUE | passed to `BugseeInternal.log(tag, ...)` |
| 5.2.5-5.2.8 timestamped `log` and `currentTimeMillis()` from `v7.5.0`; clock is monotonic-derived wall time; `TIMESTAMP_NOW=-1`; future->now, pre-session->session start | TRUE | `BugseeWrapperChannel.java` diff; `BugseeWrapperChannelImpl.currentTimeMillis()` -> `TimeUtils.monotonicWallTimeMillis()`. Verified first appears in `v7.5.0` (absent in 7.4.2) |
| 5.3.2 `requiresFiltering=false` on `addNetworkEvent` skips filter AND `NetworkDataSanitizer` | TRUE | `BugseeCaptureDataProviderNetwork.java:316,394` |
| 5.3.4 Android instruments OkHttp only with `bugsee-android-okhttp` at same version; plugin adds it only when app directly declares `com.squareup.okhttp3` | PARTLY UNVERIFIED | okhttp module still depends on core `compile`-scope same version [pom]. Plugin auto-add rules were not traced for the OkHttp-transitive case |
| 5.3.5 Android breadcrumb levels `debug=1..fatal=5` | TRUE | `contracts/exchange/Breadcrumb.java:119-124` (`DEBUG 1, INFO 2, WARNING 3, ERROR 4, FATAL 5`) |
| 5.3.6 `addBreadcrumb(crumb, requiresFiltering)` from `v7.5.0`; `false` skips every app filter; Android clamps the timestamp | TRUE for existence and filter semantics; clamp UNVERIFIED | public `Bugsee.addBreadcrumb(Breadcrumb, boolean)` at `L/Bugsee.java:1448`, channel default overload; first in v7.5.0. **NEW detail:** `false` also skips the default URL redaction of `http` breadcrumbs (`Options.CaptureNetworkUseDefaultSanitizer` doc), so the caller must redact URLs itself. Workbook only says "skips every app filter" |
| 5.4 filter decision async via `Callback1` with 10 s timeout that drops the event | TRUE for log and network | `FILTER_CALLBACK_TIMEOUT_MS = 10_000` in `BugseeCaptureDataProviderLog.java:37` and `BugseeCaptureDataProviderNetwork.java:37` |
| 5.5 breadcrumb provider has no 10 s recycle timeout | TRUE | `capture/providers/breadcrumbs/*` contain no `TIMEOUT`/`10_000` constants (grep empty) |
| NEW (3.1) network filter may see a supplement event (`isOverride()==true`) for the same id as separate callback, in any order | NEW | `NetworkEvent.java` (7.3.1, #234); `Bugsee.setNetworkEventFilter` Javadoc. A .NET filter proxy must not assume start-before-supplement ordering; relevant to workbook 5.5 per-request bookkeeping |
| 5.6 (bridge queuing) | UNVERIFIED (host-bridge) | n/a |

### Part 6: Secure rectangles

| Claim | Status | Evidence |
|---|---|---|
| 6.1/6.2 buffer `int[]` `[version,count,l,t,r,b...]`, pulled via `getSecureRectangles(int display)`; version contract | TRUE (interface unchanged) | `BugseeWrapper.java:253` unchanged; consumer `L/shared/security/privacy/BugseeSecureViewsManager.java:1881` |
| 6.3 Android takes physical pixels | TRUE | `L/shared/security/privacy/PrivacyDisplayScope.java:557` "in display-pixel space" |
| 6.6.2 SDK pulls roughly every 100 ms (107 ms measured on 7.3.0) | UNVERIFIED / likely changed | capture/secure-mask code changed materially (`#269/#270/#276` secure-field following, `#292` coalescing, new `ScreenCaptureImplSecureSyncCadenceTest`). Re-measure on 7.6.1 before copying 107 ms |
| **6.8.8 "SDK finding: `hideRects` clamps writes to the buffer but not a rectangle's right edge per row"** | **CHANGED (resolved upstream)** | `ScreenCaptureImpl.clipRectsToFrame(...)` is applied to the final secure-rect buffer (`L/capture/providers/screen/ScreenCaptureImpl.java:1902,1927`; absent at v7.3.0: `grep -c clipSecure\|clipToFrame` = 0). Released in 7.6.0 (`23a717cbb` / #741 is contained in `v7.6.0`). Drop the "raise with Android SDK" item for >= 7.6.0; still clamp in the wrapper as defence in depth |
| NEW | **Wrapper startup hold** | see section 3 |
| 6.8.x modal origin rules, 6.7 display-origin refresh | UNVERIFIED (RN-specific) | n/a |

### Part 7: Data requests

| Claim | Status | Evidence |
|---|---|---|
| 7.1-7.4 `requestData` the one required behavioural method; only `"vh"`; String reply; 500 ms budget | TRUE | `DataRequestProvider.java` (unchanged, the only abstract-ish method), `DataRequestTypes.java` |
| 7.5 called on main thread | TRUE (source-read) | `captureViewTrees(wrapper, barrier)` posted to `BugseeHandlers.getMain()` (`...ViewHierarchy.java:~167-172`) |
| 7.7 Android holds snapshot for async reply: 500 ms budget plus 250 ms cap, from 7.3.0 (#120); snapshot created on main thread does not wait | TRUE | `MANAGED_HIERARCHY_WAIT_MARGIN_MS = 250` (`...ViewHierarchy.java:95`), wait `VIEW_HIERARCHY_TIMEOUT_MS + margin` (`:200-201`); barrier is `null` when `BugseeHandlerWrapper.isMainThread()` (`:~160-163`). Line ref `:164` in the workbook is now near-correct; file content on this path unchanged between 7.3.0 and 7.6.1 |
| 7.6/7.8 bounds in native units | UNVERIFIED | unchanged contract |

### Part 8: Report handlers

| Claim | Status | Evidence |
|---|---|---|
| 8.1 per-path table: live handler thread `BugseeReportHandlerThread`; 30 s/handler, 60 s/chain | TRUE (thread name), UNVERIFIED (30/60 s) | `L/shared/threading/BugseeHandlers.java:34` (`REPORT_HANDLER_THREAD_NAME`); `contracts/reporting/ReportHandler.java:45` Javadoc. 30/60 s not re-grepped |
| 8.1 early-crash recovery: `bugsee-report-handler-bounded` thread, 3 s cap, completion not awaited | TRUE | `L/reporting/BugseeIssueReportingCoordinator.java:956`; Javadoc `ReportHandler.java:~63-70` ("launching thread waits at most 3 s ... `completionCallback` is not awaited") |
| 8.1 dying process `true` only for uncaught Java exception, `onBefore` only, 3 s | TRUE | `ReportHandler.java:~55-62` |
| 8.1 thread-unavailable skip behaviour (`ReportHandler.java:76-92`) | TRUE | Javadoc block present (lines ~77-92), file unchanged 7.3.0..7.6.1 |
| 8.2 onBefore at-most-once; onAfter at-least-once | UNVERIFIED | not re-derived. Test added: "a throwing report handler never drops the report" (main, #835) |
| 8.3.3/8.4.6 attachments "capped at 3 MB per attachment, a report holds 5" | **CHANGED for Android: NOT YET TRUE in 7.6.1** | `L/reporting/IssueReport.java:57` `MAX_ATTACHMENTS = 1000` at both v7.3.0 and v7.6.1; no 3 MB constant anywhere in `library/src/main/java`. The spec (`sdk/report-contract`, Limits section) says Android implements the limits in `bugsee-android#867`; `gh pr view 867` = OPEN (not merged, not in any release). The workbook states it as current fact. Until #867 ships, Android accepts up to 1000 attachments of unbounded size; the wrapper should enforce 5/3 MB itself if it wants parity |
| 8.4.3 screenshot display ids sorted ascending; async completion on caller's Looper (main if none) | TRUE for completion, id sorting UNVERIFIED | `Report.setScreenshotAsync` Javadoc (main diff adds the same wording); 7.6.1 doc: "bitmap fully encoded before callback, not retained or recycled by report" |
| NEW (7.3.1) | After submit: `setScreenshot`/`clearAttachments` are logged no-ops; `Attachment.openStream()` returns `null`; a still-open stream silently drops later writes; submit waits ~1 s for in-flight single write | `Report.java`, `Attachment.java` diff |
| 8.4.1/8.4.5 severity, labels | UNVERIFIED (iOS-heavy) | |
| 8.5 `IssueSeverity` Android values | PARTLY VERIFIED | `contracts/options/IssueSeverity.java`: `VeryLow=1, Medium=2, High=3, Critical=4` (Blocker not printed). Migration doc claims `Critical` removed; source disagrees. Generate from the AAR |

### Part 9: Options

| Claim | Status | Evidence |
|---|---|---|
| 9.1 keys `com.bugsee.option.*` | TRUE | `contracts/options/Options.java` |
| 9.2 `$$ENDPOINT` without API version | TRUE (source-read) | `OptionsDescriptors.java:167`; used in `BugseeCommunicationManager.java:841`, `CommunicationRequests.java:54-58` (comment mentions inclusive vs exclusive version override handling: confirm with a bundle) |
| 9.3 `getHostLaunchOptions()` exists | TRUE | `L/Bugsee.java:436` |
| 9.4 hidden options not in uploaded `sdk.options` (Android half) | UNVERIFIED | `EnvironmentInfoProvider.java:534` comment says hidden `$$` options are "internal" and handled; did not read the whole branch |
| 9.6.2 `max-data-size` shared, Android default 150 MB; plus `bg_low_memory_as_error`, `max-pending-reports`, `max-pending-report-age` | TRUE | `OptionsDescriptors.java:36` (`MaxDataSize ... 150`); `Options.java:78,85,94,128` |
| NEW options/defaults since 7.3.0 | NEW | shake and notification triggers default false (7.6.0); NDK `capture.crash-signals` (7.5.0); `Duration` guard; main-only: `detect.exit.memory_limit` |

### Part 10: Device verification

Mostly procedure; Android items: 10.3.1 `kill -11` recipe, 10.3.3 bundle path `files/bugsee_data/bundles/*.bundle.zip` and 10.3.2 airplane mode are UNVERIFIED (device/layout). The SDK-side change that matters: 7.6.1 opens a server session on every `launch()` (#834, cherry-picked to the release), and `deleteCollectedDataOnDevice` now wipes every capture generation (7.3.1, #222) with the new `includingBundles` flag (7.4.0). 10.8 "Android's OkHttp interceptor does not see the SDK's own requests/Metro websocket" UNVERIFIED but consistent with the OkHttp module being unchanged in structure.

### Part 11: Managed exceptions

| Claim | Status | Evidence |
|---|---|---|
| **"Android 7.3.0 `logUnhandledException` files a crash report and an error report; fix not in 7.3.0; leave both reports in place until an SDK release contains the fix"** | **CHANGED: fixed in 7.3.1** | commit `d390b5203` (2026-09-30) "fix(reporting): an unhandled exception files a crash report only, not also an error (#192)"; `git tag --contains d390b5203` -> first tag `v7.3.1`. The fix covers `Bugsee.onUncaughtException`, `Bugsee.logUnhandledException` and the Flutter/RN/Cordova/Capacitor hooks. With >= 7.3.1 do not expect two reports; a wrapper must not special-case the pair. A wrapper that still supports 7.3.0 must keep the old note |
| 11 "`includeVideo` is dead; Android ignores it" | TRUE and now documented | `Bugsee.logException(Throwable, Map)` Javadoc: only `domain` and `skipFrames` are read; method deprecated. Use `logException(Throwable, String domain, int skipFrames)` (`ExceptionOptions.Domain = "domain"`, `SkipFrames = "skipFrames"`) |
| 11.2 debug id payload / frames | UNVERIFIED | payload is passed through; not re-read |
| NEW | Java crash recovery: crash payload registered before snapshot (7.4.0, #251/#260); crash stub stamped with crash time (#262); a recovered report is persisted only once its payload is in (7.3.1, #194); AppHang suppressed while a crash handler runs (7.5.0, `CrashHandlingState`) | commit log [src] |

### Part 12-15

| Claim | Status | Evidence |
|---|---|---|
| 12.1-12.3 upload / showReportDialog / createReport | TRUE (API unchanged) | `library.api` shows only additions. Main (not 7.6.1): `createReport`/`upload(Report)` refused when not launched; `setScreenshotAsync` then upload from the completion |
| 12.5 Android upload `source.type = code_upload` | UNVERIFIED | |
| 12.7 `deleteCollectedDataOnDevice` flags `includingIntermediate`, `includingBundles` | TRUE (Android gained the 3-arg form in 7.4.0) | `L/Bugsee.java:281-292`. Old 2-arg now keeps bundles. Android requires SDK stopped; listener on main thread |
| 13 spans: `startTransaction/startSpan/getActiveSpan`; `Span.setAttribute` | TRUE; NEW semantics | `Span.setAttribute` Javadoc (7.3.1+): values normalised at set time (strings/booleans/numbers kept; maps/Iterables/object arrays copied; depth > 8 -> `""`; 10,000 element cap; other objects -> `toString()`; primitive arrays stored as given). `getAttributes()` returns normalised values. A .NET wrapper should pass plain data and not rely on identity |
| 14.1 Android uses 7.x appearance constants (`Report::...`), 6.x names not read | TRUE | `contracts/appearance/ReportAppearance.java:4` (`"Report::ActionBarColor"`); 7.3.1 fix #224/#226 makes `Report::ActionBarColor` and feedback colors actually apply |
| 15 feedback via `Bugsee.ext(Feedback.class)`, separate artefact | TRUE | `Bugsee.ext(Class)` at `L/Bugsee.java:1703`; Javadoc now lists "Feedback, Ndk" (Remoting removed). feedback POM: compile dep on core, runtime deps on Compose/Material/appcompat/richeditor/Kotlin stdlib 2.1.0 [pom] |

### Part 16-17: Symbols, build integration

| Claim | Status | Evidence |
|---|---|---|
| 16.1 `plugin.ndk.enabled=true` = capture + upload together; auto-adds NDK artefact | TRUE (4.1.1) | `BugseeNdkExtension.kt` Javadoc: "master gate ... auto-adds `com.bugsee:bugsee-android-ndk` ... AND registers `uploadBugsee{Variant}Native`"; default `false`; skipped if app already declares the artefact. **NEW in 4.1.0 (`ec59e86`, 2026-11-06):** symbol upload is registered only for release-like variants unless `ndk.allBuildTypes=true`; the runtime handler is still added for every variant. Workbook says nothing about this; a debug-build symbol-upload test will find no task |
| 16.1 `sdkAutoLoad` | NEW | `BugseePluginExtension.kt:~255-275`: `sdkAutoLoad=false` stops the plugin adding the core SDK and every extension; `ndk.enabled` then only does symbol upload. Relevant if the .NET build wants to own dependency declaration |
| 16.5 properties file at root project; unprefixed `app_token=`; `plugin.appToken` not read | TRUE | `config/SettingsResolver.kt:420` (`TOKEN_KEY = "app_token"`), README:139,346-366 (also `variant.<name>.app_token`) |
| 16.15 Gradle 9 removed `Project.exec` | UNVERIFIED | |
| 17 build-tool integrations | n/a for Android SDK | |
| Appendix table "Gradle plugin 4.0.6 -> every extension silently unregistered" | TRUE (as history) | see 1.4 |
| Appendix "Second or nested `plugins {}`" | n/a | |

---

## 5. Binding author notes (.NET for Android, no Xamarin)

### 5.1 Maven coordinates (all `com.bugsee`, version 7.6.1, packaging `aar`) [pom]

| Artifact | Required? | POM dependencies | Notes |
|---|---|---|---|
| `bugsee-android` | **Required** | **none declared** (the AAR bundles everything; compile-time `compileOnly` deps such as okhttp/material/webkit/window are not transitive) | Core API + wrapper contracts + `BugseeInitProvider` (initOrder=100) + `libbugsee-native.so` (4 ABIs: armeabi-v7a, arm64-v8a, x86, x86_64) |
| `bugsee-android-ndk` | **Required if native crash capture is wanted (and it should be on by default per workbook 1.2)** | `bugsee-android` at **runtime** scope only | Because the scope is `runtime`, a binding project compiling only against the NDK AAR will not see core classes unless it also references core. Carries crashpad `.so` x3 per ABI and `BugseeNdkInitProvider` (initOrder=200) |
| `bugsee-android-feedback` | Optional | core (compile); runtime: `androidx.compose:compose-bom:2024.02.00` (import), `androidx.core:core-ktx:1.10.1`, `androidx.appcompat:appcompat:1.6.1`, `androidx.lifecycle:lifecycle-runtime-ktx:2.6.2`, `com.google.android.material:material:1.13.0`, `com.mohamedrejeb.richeditor:richeditor-compose:1.0.0-rc13`, `androidx.compose.ui:ui`, `ui-tooling-preview`, `androidx.compose.material3:material3`, `androidx.compose.material:material-icons-extended`, `org.jetbrains.kotlin:kotlin-stdlib:2.1.0` | Heavy (Compose + Kotlin). Unchanged 7.3.0 -> 7.6.1 |
| `bugsee-android-okhttp` | Optional | core (compile) | Instruments OkHttp (note: Xamarin/.NET `HttpClient` on Android goes through `AndroidMessageHandler`/OkHttp only if the app configures it; not verified) |
| `bugsee-android-compose` | Optional | core (compile); runtime `kotlin-stdlib:2.1.0` | |
| `bugsee-android-ktor-2`, `-ktor-3`, `-cronet`, `-leak` | Optional | not read | all exist at 7.6.1 (HTTP 200) |
| Gradle plugin `com.bugsee:bugsee-android-gradle-plugin:4.1.1` | **Build-time, optional for bindings, required for symbol upload / extension consolidation** | AGP >= 8.6.0, Gradle >= 8.7 | A .NET (MSBuild) project does not run Gradle for the app; the plugin only matters if a Gradle host project is generated. For .NET apps the `ndk.enabled` symbol upload and `app_token` properties file therefore do not apply directly: the build step must be reimplemented (workbook Part 16-17 shape) |

Version coupling: extensions depend on core at the **same version** with `compile`/`runtime` scope; keep all `bugsee-android*` at one version.

### 5.2 What a binding must expose

**Public API (`com.bugsee.library.Bugsee`, `library.api`)**, minimum for a 7.6.1 wrapper: `launch(...)` x4 overloads (`Callback1<Boolean>` form), `stop()`, `stop(Runnable)`, `relaunch` x4, `deleteCollectedDataOnDevice` x2, `getLaunched`, `getStatus`, `getLaunchOptions`, `getHostLaunchOptions`, `getAppearance`, `log` x3, `trace`, `event` x2, `notify` x5, `showReportDialog` x4, `upload` x3 + `upload(Report)` x2, `logException` x3 (do not bind the deprecated `Map` overload unless needed), `logUnhandledException`, secure-area methods (`addSecureActivity`..., `addSecureRectangle`, `addSecureView`, `addSecureWebView`), `startBlackout/endBlackout/isBlackout`, `setNetworkEventFilter`, `setLogEventFilter` (+ alias `setLogFilter`), `setBreadcrumbFilter`, `addNetworkEvent`, `addBreadcrumb` x2, `getExchangeFactory`, `setLifecycleEventsListener`, user identifier x3, attributes x5, `createReport`, `setReportHandler`, `ext`, `registerExt`, `startTransaction` x2, `startSpan`, `getActiveSpan`, `getSdkVersion`, `getSdkBuild`, `setWrapper`, `testCrash`, `onUncaughtException`. 6.x APIs removed in 7.x (`LaunchOptions`, `getDeviceId`, `pause/resume/isResumed`, `setEmail/getEmail`, `addNetworkLoggingTo*`, `IssueSeverity` changes, option renames) are listed in `docs/migration-6.x-to-7.x.md` and affect the existing `Bugsee.Android.Bindings` (currently on 6.0.1 per git status).

**Wrapper-integration contracts (internal but in the public API dump and kept by consumer R8 rules, `@Keep`)**: `contracts/internal/BugseeWrapper` (implement), `BugseeWrapperChannel` (receive; call `log`/`log(..ts)`/`currentTimeMillis`/`addNetworkEvent`/`addBreadcrumb(..,bool)`/`onWrapperReady`), `DataRequestProvider` + `DataRequestResultCallback`, `DataRequestTypes`, `LogSource`, `contracts/reporting/ReportHandler`, `Report`, `Attachment`, `contracts/lifecycle/LifecycleEvents`, `contracts/exchange/{Breadcrumb,NetworkEvent,BugseeExchangeFactory}`, `contracts/common/{Callback1,Callback2,EventFilter,...}`.

**Binding-generator risks** [inferred, not tested]: `BugseeWrapper` and `BugseeWrapperChannel` are interfaces with Java 8 `default` methods; `requestData` takes a Java callback; `Callback2<T,T2>` is generic and `@FunctionalInterface`. Implementing these in C# via generated interface bindings depends on default-interface-method support in the binding generator and on every default being callable from the SDK. A thin hand-written Java adapter class (Java side implements `BugseeWrapper`, forwards to a small non-generic callback interface that C# implements) avoids the issue and gives you control of threads (see below).

### 5.3 Hand-written Java required in the bindings AAR

1. A `ContentProvider` at `android:initOrder="200"` extending `com.bugsee.library.BugseeExtensionInitProviderBase`, calling `Bugsee.setWrapper(javaAdapter)` in `onExtensionCreate()`. Can't be done from C# (runs before `Application.onCreate` and before the .NET runtime exists). Name it so it is NOT one of the nine `ExtensionSpec` FQNs (and, to stay safe against plugin <= 4.0.6, not `Bugsee*InitProvider`). authorities must be unique per app (`${applicationId}.<yours>`), `exported="false"`, `directBootAware` optional (NDK/core set it `true`).
2. A Java `BugseeWrapper` implementation that: holds type/version natively (compile-time constants), stores the `BugseeWrapperChannel` in a `volatile` field from `onWrapperChannelAvailable` (called synchronously inside `setWrapper` under a lock: return fast, do not block or re-enter on another thread), implements `requestData` (must answer within 500 ms from the call, on the main thread; answer `null` for unknown types), `getSecureRectangles(int)` returning the versioned `int[]` snapshot (called from SDK capture threads: immutable snapshots, workbook 6.4), `onLifecycleEvent` (off-main thread), and the `ReportHandler` methods (dispatch thread `BugseeReportHandlerThread`; for the bounded early-recovery path complete natively without calling .NET).
3. Optional `<meta-data android:name="com.bugsee.wrapper-hold" android:value="true"/>` in the bindings AAR manifest, plus the C# call to `channel.onWrapperReady()` (section 3).
4. If you want auto-init: the app (or your AAR) must declare `com.bugsee.app-token`/`com.bugsee.auto-init` meta-data; in-code `launch(options)` is silently ignored if auto-init already ran (`LaunchResult.ALREADY_LAUNCHED_OPTIONS_IGNORED`; the Boolean callback still says `true`). Without a Gradle plugin, you must add extension modules to the dependency block yourself and the extension `<provider>`s stay in the manifest (this is fine: they register themselves).

### 5.4 Threads and handlers [src, 7.6.1]

- `launch/stop/relaunch` are `static synchronized` (`L/BugseeInternal.java:186,513,700`); callbacks may run on a background thread, `stop(Runnable)` callback may run on the calling thread: never block the thread that called `stop()` waiting for the callback.
- `setWrapper` takes `mWrapperLock` and calls `onWrapperChannelAvailable` while holding it; a callback that blocks on another thread that is calling `setWrapper` deadlocks.
- Lifecycle events: aux handler thread (`BugseeHandlers.getAux()`).
- Network/log filters: invoked on the thread that called the channel; 10 s drop timeout for log and network; none for breadcrumbs.
- Report handler: dedicated `BugseeReportHandlerThread` (never main) on the live path; `bugsee-report-handler-bounded` on early-crash recovery (may be inline on the main thread inside `Application.onCreate`).
- `requestData("vh")`: main thread; async reply is waited for up to 500 ms + 250 ms unless the snapshot was created on main.
- SDK holds wrapper/filter/handler references strongly: keep them application-scoped.

### 5.5 Deprecated / new since 6.x or 7.3.0 that a new binding should reflect

- Deprecated: `Bugsee.logException(Throwable, Map<String,Object>)` -> use the 3-arg `(Throwable, String domain, int skipFrames)`.
- New: `getSdkVersion/getSdkBuild`, `addBreadcrumb(Breadcrumb, boolean)`, `deleteCollectedDataOnDevice(boolean, boolean, Callback1)`, NDK `CrashSignals`, `NetworkEvent.isOverride`, channel timestamped `log`, `currentTimeMillis`, `onWrapperReady`.
- Do not bind `LaunchResult/RelaunchResult/StopResult` as callback parameters: no public overload takes them (they are enums in `library.api` only; useful for log text).
- Defaults flipped: shake and notification-bar report triggers off by default (7.6.0).
- AAR size note: core 3.4 MB, NDK 3.9 MB (zip sizes) [aar].

---

## 6. Open questions

1. **#867 (5 attachments, 3 MB)**: when does it ship? Until then the workbook's "5 / 3 MB" claim is wrong for Android; decide whether the .NET wrapper enforces it client-side now.
2. **Wrapper hold default**: should the .NET bindings AAR ship `com.bugsee.wrapper-hold=true`? Needs a product decision (privacy window vs. "black forever if the managed side never runs"). I found no Android-side doc beyond the Javadoc; the specs `sdk/wrapper-channel` should be checked to see whether the spec already covers `onWrapperReady()` (I did not diff the specs against the new SDK members).
3. **Plugin regex wording**: confirm with the plugin owners whether anything older than 4.0.7 still matters (4.0.5, 4.0.6 are on Central). If not, the workbook 2.2 trap should be rewritten as "closed table since 4.0.7" and 2.2.5's test should pin the table, not the regex.
4. **Plugin 4.1.2**: the repo has tag `4.1.2` that is not on Central; I did not diff it. Not required for a pin to 4.1.1.
5. **6.6.2 pull cadence** (~107 ms): re-measure on 7.6.1; secure-rect capture code changed in 7.4-7.6.
6. **`IssueSeverity`**: confirm `Blocker=5` and whether `Critical` is really still present (migration doc vs source) by extracting from the 7.6.1 AAR.
7. **Hidden options leaking into `sdk.options`** (workbook 9.4, Android half) and the `$$ENDPOINT` version-inclusive/exclusive comment in `CommunicationRequests.java:54-58`: needs a captured bundle.
8. **Runtime items I could not verify without a device**: `.so` load counts (1.2.3/1.4.2), report-handler 30 s/60 s budgets (8.1), `onAfter` delivery counts (8.2), Android breadcrumb timestamp clamp with `requiresFiltering=false` (5.3.6), attribute `2^63` clamp (3.5.2).
9. **Remoting/ai**: removed upstream; confirm the .NET binding set should not reference `bugsee-android-remoting` (404 on Central).
10. **.NET HTTP capture**: whether .NET for Android's `HttpClient` traffic is visible to `bugsee-android-okhttp` depends on the handler used; not investigated. Workbook 5.3.4's `addNetworkEvent` fallback applies.
