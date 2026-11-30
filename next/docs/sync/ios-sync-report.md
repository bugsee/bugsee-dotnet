# iOS sync report: wrapper workbook vs Bugsee iOS SDK 7.1.0

Audit date: 2026-11-30. Read-only. Nothing was committed, pushed or commented anywhere.

Method tags used below:
- **[M]** measured: I downloaded and inspected the shipped artefacts (`Package.swift`, zips, headers, binary, published manifests).
- **[S]** read from source: `bugsee-cocoa` at `b65bdca0` (the 7.1.0 release merge), file:line given. Paths are relative to `BugseeDev/BugseeLib/BugseeLib/` unless they start with `.docs/`.
- **[I]** inferred. Not checked on a device or in a bundle.
- Nothing was run on a device or simulator. Anything about runtime behaviour is [S] or [I], never measured behaviour.

Local material (all under the scratchpad `ios/` directory): `bugsee-cocoa/` (checked out detached at `b65bdca0`), `spm/`, `feedback-spm/`, `dl703/`, `dl7.0.0-beta5/`, `dl7.0.0/`, `dl7.0.1/`, `dl710/` (unzipped distribution zips), `man/` (published options manifests).

## Headline findings (design-relevant)

1. The wrapper contract moved. `BGSContracts.h` is **not shipped** any more. The 7.1.0 framework ships `BugseeSPI.h` (module `Bugsee.SPI`) plus `BugseeExchange.h`. `+setWrapper:` and `+registerExt:` left the public `Bugsee.h`. The 70 unprefixed alias protocols (`Callback`, `Report`, ...) are gone. The workbook's "files you will read most" points at a header that no longer ships.
2. **.NET crash handling is keyed to `wrapper_info`, not `setWrapper:`.** The SDK default `crashSignals` leaves out SIGSEGV and SIGBUS only when the launch option `wrapper_info.type` is `"DOTNET"` (or `"XAMARIN"`). `setWrapper:`'s `wrapperType` is not consulted. A .NET wrapper that registers only via `setWrapper:` gets the Mach+BSD handler on SEGV/BUS, which the .NET runtime needs for `NullReferenceException`. The workbook (3.4) calls `wrapper_info` a fallback. For .NET it is required.
3. `createNetworkEvent` **still returns nil in 7.1.0**. The workbook's beta3 workaround is still needed. The header comment is misleading.
4. iOS now has a **10 s deadline on log, network and breadcrumb filters**. On timeout the event is dropped, and a late answer is ignored. Workbook 5.4 and 5.5 say iOS has no timer, a late reply still records, and a nil decision is wrong. All three are stale.
5. The iOS recovered-report `onAfter` edit race (workbook 8.1, "1 run in 5") is **fixed**, in 7.0.0-beta6.
6. `createReport` second-call attribute reset (workbook 12.4) is **fixed**, in beta7 or earlier (c3c6b9e2).
7. `logException`/`logUnhandledException` on the simulator now **call the completion** (beta7), but still file nothing. Unhandled-exception recovery is fixed in beta4 and crash-recovery intermittency in beta5.
8. The `bugsee` URL filter is **removed** (beta5).
9. The iOS options manifest **is published** for every release, 7.0.0-beta1 to 7.1.0. Workbook 9.5 says beta1 and beta2 only.
10. Option surface changed. Removed: `detect.kill`, `capture.mach-exceptions`. Added: `capture.crash-signals`, `capture.crash-handler-type`, `config.max-pending-reports`, `config.max-pending-report-age`. Default changes: `max-data-size` 50 to 150, `reporting.triggers.shake` true to false.
11. 7.1.0 is a **dynamic xcframework**, distributed via SPM binaryTarget and a direct zip. There is no CocoaPods. `BugseeFeedback` is a **Swift source package**, not a binary, so a .NET binding must build its own binary for it.
12. 7.1.0 does **not** contain the 5-attachment / 3 MB limit (`bugsee-cocoa` main #354, unreleased). Wrapper-added attachments are capped only by count (1000), with no size limit.

## 1. Versions and distribution

### 1.1 What 7.1.0 ships

Source: `bugsee/spm` tag `7.1.0` (commit `465ec10`, 2026-11-17). [M]

| Item | Value | Tag |
|---|---|---|
| swift-tools-version | 5.9 | [M] |
| Platforms | iOS 15, tvOS 15, visionOS 1 | [M] |
| Binary target | `Bugsee`, url `https://download.bugsee.com/sdk/ios/spm/Bugsee-7.1.0.zip` | [M] |
| Checksum | `ab519c2448cace511456bcdef2b5b3ad5abc02d1336b4c9c59d8b404ea1731ff` | [M] I downloaded the zip: SHA-256 matches. 54,169,131 bytes. |
| Products | `Bugsee`, `BugseeSwiftUI` (Swift source target `Sources/BugseeSwiftUI`), `BugseeCrashExtension` (Swift source target, for an iOS 27+ Crash Reporter Extension) | [M] |
| Zip contents | `Bugsee.xcframework`, `Tools/BugseeAgent`, `Tools/BugseeClean` (symbol-upload scripts), `LICENSE`, `README.md` | [M] |
| xcframework slices | `ios-arm64`, `ios-arm64_x86_64-simulator`, `ios-arm64_x86_64-maccatalyst` (binary at `Versions/A/Bugsee`), `tvos-arm64`, `tvos-arm64_x86_64-simulator`, `xros-arm64`, `xros-arm64_x86_64-simulator`; each with a dSYM | [M] |
| Binary kind | Mach-O **dynamic** shared library, install name `@rpath/Bugsee.framework/Bugsee`, `minos 15.0`, built with iOS SDK 18.5. `ios-arm64` binary is 4.9 MB. Framework `CFBundleShortVersionString` is `7.1.0`. | [M] |
| Privacy manifest | `PrivacyInfo.xcprivacy` inside each framework (UserDefaults, DiskSpace, FileTimestamp reasons) | [M] |

Other versions from `bugsee/spm` (all `swift-tools-version:5.9`, same platforms) [M]:

| Tag | Zip checksum (SHA-256) | Note |
|---|---|---|
| 7.0.0-beta3 | `45cc9249...522ce8` | I downloaded it, checksum matches. Framework `CFBundleShortVersionString` is `1.0`. Ships `BGSContracts.h`. |
| 7.0.0-beta5 | `af8f9670...f8123` | Info.plist version `1.0`. Still ships `BGSContracts.h`. |
| 7.0.0-beta7 | `21b8209c...87043b` | Not downloaded. |
| 7.0.0 | `34a03858...60974a` | Ships `BugseeSPI.h`. `BugseeCrashExtension` product first appears here. |
| 7.0.1 | `89e49f35...ee25` | Headers identical to 7.0.0 except `BugseeOptions.h` (see 2.3). |
| 7.1.0 | `ab519c24...1731ff` | |

Only `bugsee/spm` tags exist for 7.x. `bugsee-cocoa` has no 7.x git tags (tags stop at `6.3.2`). [M]

### 1.2 Mapping 7.1.0 to a `bugsee-cocoa` commit

- 7.1.0 corresponds to `origin/release` at `b65bdca0` ("Merge pull request #347 from bugsee/release-7.1.0", 2026-11-17) and `afbddbc5` ("chore(release): 7.1.0"). [S]
- Evidence: `version.txt` is `7.1.0` on that commit [S]. The `spm` commit is dated the same day [M]. The binary mtime is Nov 17 [M]. The framework Info.plist says 7.1.0 [M].
- That the zip was built from exactly `b65bdca0` is [I]. I did not rebuild.
- The headers in the zip (`BugseeSPI.h` byte-identical to the source file) match the source at that commit. [M/S]
- Other release points on the same lineage (for "first shipped in"):

| Release | Commit |
|---|---|
| beta3 | `74af69ee` |
| beta4 | `dc0de889` |
| beta5 | `c015f6ba` |
| beta6 | `5be20368` |
| beta7 | `9854b7e5` |
| 7.0.0 | `478d5165` |
| 7.0.1 | `d1754c34` |
| 7.1.0 | `afbddbc5` |

  Where a fix is attributed to a release below, it is the first of these a commit is an ancestor of. I derived it with `git merge-base --is-ancestor`. [S]
- `origin/main` is **not** a superset of 7.1.0. It is at `7.0.1` plus unreleased fixes (`23b668f0` attachment limit #354, `8232c171` early-crash drain #351). Do not read `main` as "what 7.1.0 does". [S]
- 7.0.0 to 7.1.0 changed only `BugseeOptions.h` among the shipped headers. [M]

### 1.3 What changed between 7.0.1 and 7.1.0 (behavioural) [S]

From the `d1754c34..b65bdca0` log:
- The shake report trigger default is now OFF (8c35e7cf). The triggers coordinator reads the app's options.
- A launch while Bugsee runs is not deferred (23dbd5e7).
- A stop that withdraws a deferred launch turns crash reporting off too (3b96bc0c). No crash is filed from a run that stopped Bugsee (56835d64).
- AVPlayer/camera hooks go inert on stop (cb3b3e0d). `wifiOnlyUpload` honoured again (67512815).
- Performance span URLs are redacted (7910db51, af0a6049, c120a104).
- A recovered crash's window opens where the run's capture began (b384d0da).
- Option key `CaptureVideoAdaptive` alias fix (594898fd).

## 2. Public API delta (beta3 to 7.1.0)

Compared shipped headers: `dl703` (beta3) vs `dl710` (7.1.0). [M]

### 2.1 Headers

- Shipped in beta3 and **not** in 7.1.0: `BGSContracts.h`, `BGSCaptureContracts.h`, `BGSCaptureDataProviderInitContext.h`, `BGSOptionsContracts.h`, `BGSPerformanceProvider.h`, `BGSSpanFactory.h`, `BugseeExceptionLoggingOptions.h`.
- New in 7.1.0: `BugseeSPI.h` (the wrapper/add-on contract, explicit module `Bugsee.SPI`) and `BugseeExchange.h` (event types and the exchange factory, part of the public umbrella).
- The module map declares the SPI as `explicit module SPI { BugseeSPI.h, BGSOptionsContainer.h, BugseeCommunicationManager.h, BugseeAPIRequest.h, BugseeAPIResponse.h }`. `Bugsee.h` does not import it. [M]
- The change is commit `026327bc` "refactor(api)!: move the wrapper and add-on contract to the Bugsee.SPI submodule, trim the public headers" (2026-10-29), first in 7.0.0. [S]
- Facts about the change: `.docs/2026-10-29-ga-api-freeze-round-2.md` records that the audit found 207 of 429 public symbols internal-only, that 171 were in `BGSContracts.h`, and that Unity imported `<Bugsee/BGSContracts.h>` directly. It also lists ".NET binding not checked" for the removal of the unprefixed aliases. [S]
- `BGSContracts.h` still exists in the source tree (191 lines, internal). It is just not shipped.

### 2.2 `Bugsee.h` class methods

| Change | Detail | Since |
|---|---|---|
| Removed from public | `+setWrapper:` and `+registerExt:` (now `Bugsee (SPI)` in `BugseeSPI.h`, lines 534-563) | 7.0.0 |
| Added | `+setReportHandler:` and `@protocol BugseeReportHandler` (receives a `BugseeReport`, not the SPI `BGSReportContract`) | 7.0.0 |
| Added | `+addBreadcrumb:requiresFiltering:` (Bugsee.h:760) | 7.0.0 |
| Added | `+deleteCollectedDataOnDevice:includingBundles:completion:` and `+deleteCollectedDataOnDevice:completion:` | 7.0.0 |
| Added | `class property defaultNetworkSanitizer` (`id<BugseeNetworkSanitizer>`) | 7.0.0 or 7.1.0 (not pinned) |
| Reshaped | `logException`: removed `...options:(BugseeExceptionLoggingOptions*)` forms. Now `logException:completion:`, `logException:domain:skipFrames:completion:`, `logException:reason:completion:`, `logException:reason:domain:skipFrames:completion:`. `BugseeExceptionLoggingOptions` is gone. | 7.0.0 |
| Removed | `+logError:labels:`. `+logError:` remains. | 7.0.0 |
| Unchanged | `launchWithToken:` family, `stop:`, `relaunch*`, `getLaunchOptions`, `getHostLaunchOptions` (already in beta3), `log:level:requiresFiltering:`, `addNetworkEvent:requiresFiltering:`, `getExchangeFactory`, attributes, user identifier, secure rectangles/views, blackout, spans, `ext:` | |

### 2.3 Options and constants

| Change | Detail |
|---|---|
| New | `BugseeCrashSignals` (`NS_OPTIONS`, NSUInteger): None=0, ABRT=1<<0, SEGV=1<<1, BUS=1<<2, ILL=1<<3, FPE=1<<4, TRAP=1<<5, All, `Default`=1<<7. Option `com.bugsee.option.capture.crash-signals`, int, default 128 (Default). Property `crashSignals`. |
| New | `BugseeCrashHandlerType` (BSD=1, Mach=2, MachAndBSD=3). Option `capture.crash-handler-type`, default MachAndBSD. Property `crashHandlerType`. |
| New | `maxPendingReports` (default 30), `maxPendingReportAge` days (default 30). Keys `config.max-pending-reports`, `config.max-pending-report-age`. |
| Removed | `killDetection` / `BugseeOptionDetectAndReportKill` / `BugseeKillDetectionKey` (key `detect.kill`). `enableMachExceptions` / `BugseeOptionCaptureMachExceptions` / `BugseeEnableMachExceptionsKey` (key `capture.mach-exceptions`). Both keys are dropped from the manifest. `mach-exceptions` is ignored with one `NSLog` warning (`BugseeOptions.m:~235`). |
| Default changed | `config.max-data-size` 50 to 150 (manifest). Meaning is now "disk for pending reports", oldest deleted. |
| Default changed | `reporting.triggers.shake` true to false (manifest; 7.1.0). |
| Default changed | `capture.screenshot` is now independent of video, default YES. |
| Hidden from headers | `BugseeDataEncryptionMode`, `dataEncryption` and `BugseeOptionConfigDataEncryption` are not in the 7.1.0 public headers. The key `config.data-encryption` (None=0, OnDevice=1, EndToEnd=2) is **still registered** in the manifest and in `BugseeOptions.m:311`. |
| Deprecated | `BugseeTheme.reportSendButtonColor` and `reportCloseButtonColor` are "not applied" (`DEPRECATED_MSG_ATTRIBUTE`). The `RGBA` macro was removed from the public header. |
| Unchanged | `BugseeSeverityLevel` Low=1, Medium=2, High=3, Critical=4, Blocker=5. `BugseeLogLevel` Invalid=0, Error=1, Warning=2, Info=3, Debug=4, Verbose=5. [M] |

Published manifest diff, beta3 to 7.1.0 (`https://download.bugsee.com/sdk/options/ios/<version>.json`, format 1, buildConfiguration release) [M]: 70 to 72 options. Removed 2, added 4, changed defaults 2 (as above). The only `hidden` option is `$$ENDPOINT`. There is no `$$WRAPPER`, `$$DEBUG` or `wrapper_info` entry.

### 2.4 Behaviour documented in the 7.1.0 headers

- Report handler: live reports run handlers on the main thread, 30 s per callback. Recovered reports run off main, bounded about 3 s, with no wait for completion. The handler may run again after a kill. The handler runs after the wrapper's handler. [M] (`Bugsee.h:~165-242`; constants in `BGSIssueReportingCoordinator.m:37,42,48` [S])
- Filters: log, network and breadcrumb filters must answer within 10 s or the event is dropped. [M]
- `logException`, `logError`, `logUnhandledException` are no-ops on simulators and Mac Catalyst, but completions still run. [M]
- A network filter (block or delegate) turns off built-in redaction. Call `defaultNetworkSanitizer sanitize:` inside the filter to keep it. [M]
- `Launching` is a real state. Public data calls during it are retained and flushed. [M]

## 3. Wrapper integration API delta

Source of truth is now `BugseeSPI.h` (567 lines) + `BugseeExchange.h`. Compare with beta3 `BGSContracts.h` (1093 lines). [M]

### 3.1 Protocols a wrapper implements or receives

| Protocol / symbol | 7.1.0 | Delta vs beta3 |
|---|---|---|
| `BGSBugseeWrapper` (alias `BugseeWrapper`) | Required: `wrapperVersion`, `wrapperType`, `wrapperBuild` (nullable), `context` (nullable `NSDictionary<NSString*,NSString*>`), `requestDataWithType:callback:` (from `BGSDataRequestProvider`). `@optional`: `onLifecycleEvent:data:`, `secureRectanglesForDisplay:`, `onWrapperChannelAvailable:`, and the two `BGSReportHandler` methods. | Same shape. Unprefixed aliases gone. `BugseeWrapperChannel` alias gone. |
| `BGSDataRequestProvider` / `BGSDataRequestResultCallback` | `requestDataWithType:callback:`, `onResult:(nullable NSString*)` | Unchanged |
| `BGSReportHandler` | `onBefore/onAfterReportCreated:isTerminating:completion:` (both `@optional`) | Added `NS_SWIFT_NONISOLATED` |
| `BGSReportContract` / `BGSAttachmentContract` | Full report surface (severity, labels, attributes, path/bytes attachments, screenshots, `replaceLabels:`) | Unchanged. Limit wording changed (see 4, row 8.3). |
| `BGSWrapperChannel` | `logWithTag:message:level:source:`, **new** `logWithTag:...timestamp:`, **new** `currentTimeMillis`, `addNetworkEvent:requiresFiltering:`, `addBreadcrumb:`, **new** `addBreadcrumb:requiresFiltering:` (all `@optional`) | The three new members arrived after beta3 and before 7.0.0 (see rows 5.2.5, 5.3.6). |
| `BGSExtension` | `type`, `launchWithOptions:`, `stop`. Registered via `+[Bugsee registerExt:]` (SPI). | Moved from public to SPI |
| Constants | `BGSLifecycleEvent*` (15 `static NSString * const`), `BGSSecureRectanglesVersionUnknown` (0), `BGSWrapperChannelTimestampNow` (-1), `BGSLogEventSource` enum | Same values. **These are `static` in the header, so they are not exported symbols and cannot be `[Field]`-bound** (see 5.5). |
| `BGSBreadcrumb`, `BGSNetworkEventContract`, `BGSBugseeExchangeFactory`, `BGSEvent`, stage/absence/websocket enums | Now in `BugseeExchange.h` (public umbrella), not the SPI | Moved out of the contracts header |

Dropped from the shipped surface: `BGSCryptoProvider`, `BGSEventEmitter`, `BGSControllableComponent`, `BGSAppearance`/`BGSReportAppearance`/`BGSNotificationAppearance`, `BGSReportingRequest`/`BGSReportingSource`/`BGSReportFile`, listeners, `BGSBugseeProxy`, `Callback*`/`Function*`/`Predicate*` protocols, and about 70 unprefixed aliases. A wrapper compiled against beta3 `BGSContracts.h` will not compile.

### 3.2 `+setWrapper:` and `wrapper_info`

- `+setWrapper:` is now in `Bugsee (SPI)`, `BugseeSPI.h:554` [M]. Implementation `Bugsee.m:2990-3013` [S]: writes the environment, compares by pointer identity (`gBGSChannelHolder`, line 2995-2999), mints a channel via `+[BGSWrapperChannelImpl channelForNewRegistration]`, and calls `onWrapperChannelAvailable:` synchronously, outside the lock, in an `@try`.
- `sdk.wrapper` is built from the registered wrapper's `wrapperType/Version/Build/context`; `wrapper_info` is used only when no wrapper is registered (`BGSEnvironment.m:305-331`). [S]
- **But `wrapper_info` is also parsed unconditionally from the launch options for the crash/Unity logic.** `BugseeOptions.m:275` calls `[BGSWrapperOptions optionsFromDictionary:_options[@"wrapper_info"]]`. `BGSWrapperOptions.m:19-43` recognises only the exact strings `UNITY`, `CORDOVA`, `XAMARIN`, `DOTNET`. `BGSCrashSignals.h:26-37` removes SEGV and BUS for `DOTNET` and `XAMARIN` when `crashSignals == Default`. `BGSCrashManager.m:208-210` and `:477` consume it. [S]
- `wrapper_info` is a dictionary under that key: `type`, `version`, `build` (the doc `.docs/2026-09-17-options-manifest.md:675` states that `wrapper_info` "drives BGSWrapperOptions type checks (Unity capture, Xamarin/.NET crash handling)"). [S]
- Nothing in the SDK clears the registered wrapper. `clearConfiguration` (`BGSBugseeEnvironment.m:244`) does, but it has no callers. [S]

### 3.3 Network event factory

`-[BGSExchangeFactory createNetworkEventWithTimestamp:...]` still returns `nil` unconditionally (`BGSExchangeFactory.m:25-33`, comment "not wired to a public concrete type yet; callers should use Bugsee.addNetworkEvent: with BugseeNetworkEvent"). Unchanged from beta3. The header (`BugseeExchange.h`) says "Nullable: may return nil while the network-event capture subsystem is not ready", which is not what the code does. [S] Use `+[BugseeNetworkEvent eventWithID:HTTPmethod:...]` (`BugseeNetworkEvent.h:26`). [M]

Breadcrumbs: `createBreadcrumb` and `createBreadcrumbWithTimestamp:` work. `createBreadcrumb` stamps epoch milliseconds (`BGSExchangeFactory.m:37-41`, a past bug was seconds). [S]

### 3.4 Report seeding and severity

Beta4 (`fe857ad9`): a new report is seeded at creation with the global attributes, the user identifier as `email`, and the default severity for its type (`BGSReportingRequestImpl.m` `initializeReport`, ~116-131; defaults from `reporting.defaults.{bug,error}-priority` = High and `crash-priority` = Blocker). [S]

### 3.5 sdk-version members

The `sdk/sdk-version` spec members (`Bugsee.sdkVersion` / `sdkBuild`) do **not** exist on iOS in 7.1.0. No such class property is in the headers (grep: none) and `nm -gU` shows none. [M]

Available instead: the framework `Info.plist` `CFBundleShortVersionString` (`7.1.0`; it was `1.0` in beta3 and beta5, so only reliable from 7.0.0), and an exported C symbol `_bgs_sdkVersion` (NSString const, `BGSConstants.m:85`; not in a public header). [M/S] `respondsToSelector:@selector(currentTimeMillis)` on the channel remains the documented feature probe for the timestamp trio (`BugseeSPI.h:396-399`). [M]

## 4. Workbook claims (part by part)

Status values: **TRUE** (still holds), **CHANGED** (differs now), **FIXED** (SDK defect the workbook records is fixed), **UNVERIFIED** (could not check from the artefacts), **N/A for .NET**. "Rel" is the first release containing the change. SDK file lines are 7.1.0 source unless marked [M] (shipped header).

### Part 0: Orientation

| Claim | Status | Evidence |
|---|---|---|
| 0.1 iOS contracts live in `BGSContracts.h`. Read it for the whole wrapper surface. | **CHANGED** | `BGSContracts.h` is not shipped. The contract is `BugseeSPI.h` (+ `BugseeExchange.h`); in the source tree they are `BugseeSPI.h` and `BugseeExchange.h`. [M] 026327bc, 7.0.0. |
| 0.3 floor "iOS 7.0.0-beta3", beta4/beta5 fixes, take highest beta | **CHANGED** | Latest is 7.1.0 (GA). Betas are superseded. Pin 7.1.0 (or 7.0.1+). [M] |
| 0.3 deployment target 15.0, forced by the toolchain | TRUE | `minos 15.0` in the binary, Package.swift `.iOS(.v15)`. [M] |
| 0.3 iOS distribution SPM, CocoaPods retired, podspec vendors the zip | TRUE | spm README: "CocoaPods and Carthage are no longer supported", direct zip documented. [M] |
| 0.3 `+log:level:enforceFiltering:` renamed `requiresFiltering:` | TRUE | `Bugsee.h:423`. [M] |

### Part 1

| Claim | Status | Evidence |
|---|---|---|
| 1.5.3 iOS `NSJSONSerialization` rejects a lone surrogate | UNVERIFIED | Platform behaviour, not SDK. |
| 3.5.4 / 3.5 iOS archived-size limit 1124 bytes, drops silently while reporting success | TRUE (constant), UNVERIFIED (behaviour) | `CUSTOM_ATTRIBUTE_SIZE_LIMIT 1124` in `BGSConstants.h:11`. The 800-1024 gap was not re-measured. |

### Part 2: Registration

| Claim | Status | Evidence |
|---|---|---|
| 2.3 `+setWrapper:` is a plain write, no launch dependency, nothing clears it | TRUE | `Bugsee.m:2990-3013`. `clearConfiguration` clears it but has no caller (`BGSBugseeEnvironment.m:244`). |
| 2.3 iOS has no auto-init ordering problem | TRUE [I] | iOS has no auto-init provider. Registration before `+launchWithToken:` suffices. The SDK reads the wrapper during launch and recovery (`BGSEnvironment.m:305`). |
| 3.4 `wrapper_info` is a fallback, read only when no wrapper is registered | **CHANGED (incomplete)** | True for `sdk.wrapper` (`BGSEnvironment.m:329`). For **crash signals** and Unity capture, `wrapper_info` is the only source (`BugseeOptions.m:275`, `BGSWrapperOptions.m:19-43`, `BGSCrashSignals.h:26-37`). Type must be exactly `DOTNET`/`XAMARIN`. |
| 2.4.3 one spelling of the type string | **CHANGED (new constraint)** | `setWrapper:wrapperType` is free-form [S], but `wrapper_info.type` must be `DOTNET` for SDK crash handling. The two registrations are independent. See Open questions. |
| 2.5 "iOS rejects `launch` from any thread but main and does not start the SDK" | **CHANGED** (contradicted by source) | `Bugsee.m:634-641`: off main, it logs "Incorrect bugsee launch, please make sure that you run bugsee in main thread!" and then `dispatch_sync(dispatch_get_main_queue(), bugseeLaunch)`. The launch **does run**, but the caller blocks on main. Same code in beta3. The observed failure ("logs and does not start") is not explained by this code path alone. [I] Possible causes: a deadlock where main waits on the bridge thread, or an earlier UIKit read off main (`BGSTrackerApplication isApplicationInBackground`, `Bugsee.m:~367`). Keep the hop. UNVERIFIED on device. |
| 2.5 deferred launch (not stated) | New | If the app reads as background at launch, the SDK defers capture until `UIApplicationDidBecomeActive` and calls the completion with Launched early (`Bugsee.m:365-425`). |
| 2.5.1 hop `stop`, `showReportDialog`, `deleteCollectedDataOnDevice` to main | UNVERIFIED | Only `launch` has an explicit main-thread check (`Bugsee.m:634`). The others use internal hops (`BGSThreadWrapper onMainThread`, lines 1159-1204, 2022...). Hopping is harmless. |
| 2.5.2 do not hop channel `log`/`addNetworkEvent`/`addBreadcrumb` | TRUE | The channel methods run on the caller thread (`BGSWrapperChannelImpl.m:168-228`). |

### Part 4: Lifecycle

| Claim | Status | Evidence |
|---|---|---|
| 4.1 dispatch by name `com.bugsee.lifecycle.*`; forward unknown names | TRUE | `BugseeSPI.h:43-73`. The `BGSLifecycleEvent*` list is unchanged. Dispatch is on a serial `com.bugsee.lifecycle` queue (`BGSUtil.m:1020`). |
| 4.4 events arrive off the main thread | TRUE | `BugseeSPI.h:439-449`, `BGSUtil.m:1020-1024`. |
| 4.5 iOS `Before/AfterReportShown` carry the request id (= report id), `BGSReportingRequestImpl.m:92` | **CHANGED / contradicted** | The header says `data` is `nil` for `Before/AfterReportShown` (`BugseeSPI.h:439-444`, identical in beta3), and the emit site passes no data (`BGSInterfaceManager.m:64`, `Bugsee_SendLifeCycleEvent(BugseeLifecycleEventBeforeReportShown)`). Do not rely on a report id there. |
| 4.5 iOS `Before/AfterFeedbackShown` never reach the wrapper | TRUE | `BGSUtil.m:1050-1054` returns nil. |
| 4.6 `bugseeDidChangeStatus:` belongs to the app's delegate | TRUE [S] | Status is delivered to the delegate; the wrapper gets lifecycle events only (`Bugsee.m:503-508`). |

### Part 5: Wrapper channel

| Claim | Status | Evidence |
|---|---|---|
| 5.1 channel delivered synchronously inside `setWrapper:`, re-registration of the same object is a no-op (identity), latest channel wins | TRUE | `Bugsee.m:2995-3012`; `BugseeSPI.h:514-527`. |
| 5.1 superseded channel: iOS reports once per process after 5 s grace | TRUE | `BGSWrapperChannelImpl.m:40, 86-96` (internal log only, not `NSLog`). |
| 5.1.4 calls before launch / after stop / between are silently dropped | TRUE | `acceptsData` -> `bugseeAvailableForUserDumps` (`BGSWrapperChannelImpl.m:71-77`); that predicate accepts `Launching` and `Launched` (`Bugsee.m:~2233`). |
| 5.2.1 sources allow-list: Custom, WebView, StdOut, StdErr, Unknown; others coerced to Custom, reported once | TRUE | `BGSWrapperChannelImpl.m:100-117, 133-140`. |
| 5.2.2 iOS nil source reads 0 = Unknown | N/A for .NET | A C# enum value is never nil. |
| 5.2.3 `tag` dropped on iOS | TRUE | `BGSWrapperChannelImpl.m:173-176`. |
| (omitted) channel `log` records nothing when `capture.logs` is off | **New, not in workbook** | `BGSWrapperChannelImpl.m:184-186`; spec `sdk/wrapper-channel` covers it. Rel 7.0.0-beta7 (fc260bc0). The `capture.logs` default is true [M manifest]. |
| 5.2.5 timestamped `logWithTag:...timestamp:`, `currentTimeMillis` exist on iOS from 7.0.0 | TRUE | `BugseeSPI.h:374-401`. Absent in beta3 [M]. Rel 7.0.0 (4d65292f, ba208dfe). |
| 5.2.5 SDK clock is wall-clock epoch ms | TRUE | `BGSWrapperChannelImpl.m:155-157` (`BugseeGetSdkTimeMs`); `BugseeSPI.h:389-391`. |
| 5.2.6 any negative or later-than-now becomes now; workbook says "7.0.0 source not diffed" | TRUE, now verified on a release | `BGSWrapperChannelImpl.m:159-166`. |
| 5.2.7 older than session start is recorded at session start, applied by the log provider | UNVERIFIED in the provider | Header documents it (`BugseeSPI.h:358-365`); the provider code was not read. |
| 5.2.8 probe with `respondsToSelector:@selector(currentTimeMillis)` | TRUE | `BugseeSPI.h:396-399`. |
| 5.3.1 `createNetworkEvent` returns nil on beta3 | **STILL TRUE in 7.1.0** | `BGSExchangeFactory.m:25-33`. Workbook scopes it to beta3; the scope must widen to "all 7.x through 7.1.0". |
| 5.3.2 pass `requiresFiltering = true` | TRUE [S] | The public `+addNetworkEvent:` (no argument) defaults to **NO** (`Bugsee.m:2773-2775`). The channel passes the flag through (`BGSWrapperChannelImpl.m:212-217`). |
| 5.3.3 iOS drops `addNetworkEvent` while `Launching` | TRUE | `Bugsee.m:2777-2788` (state must be `Launched`; was line 1967). Header says the same (`BugseeSPI.h:403-409`). |
| 5.3.4 iOS NSURLSession capture does not see non-NSURLSession clients | UNVERIFIED | Not re-checked. For .NET, `NSUrlSessionHandler` uses NSURLSession [I]; `HttpClientHandler` on SocketsHttpHandler does not [I]. |
| 5.3.5 breadcrumb level mapping, iOS `BugseeLogLevel` Error=1..Verbose=5 | TRUE | `BugseeLogger.h:17-23`. [M] |
| 5.3.6 `addBreadcrumb:requiresFiltering:` exists on iOS from 7.0.0 | TRUE | `Bugsee.h:760`, `BugseeSPI.h:427`. Rel 7.0.0 (f5d755c2). |
| 5.3.6 iOS `NO` path does not clamp the timestamp; epoch ms in an `NSTimeInterval` | TRUE | `BGSCaptureDataProviderBreadcrumb.m:110-125` (`storeBreadcrumb:timestamp:crumb.timestamp bypassTimingCheck:YES`). `createBreadcrumb` stamps ms (`BGSExchangeFactory.m:41`). |
| 5.3.6 `false` skips every app breadcrumb filter, not only the wrapper's | TRUE | Same code path: no filter on `requiresFiltering == NO`. |
| 5.4 iOS filter decision: "run-once decision block with no timeout" | **CHANGED** | `BGSFilterDeadline.m:14` `BGSFilterDeadlineDefaultSeconds = 10.0`. Used by log (`BGSCaptureDataProviderLog.m:167`), network (`BGSCaptureDataProviderNetwork.m:139,147`) and breadcrumb (`BGSCaptureDataProviderBreadcrumb.m:202`). Timeout resolves with nil = drop. Later answers are ignored. Rel 7.0.0 (78903ef3, #290). Headers say "within 10 seconds, once". |
| 5.4.2 on iOS a throwing filter is swallowed and the line dropped | UNVERIFIED | Not re-read. |
| 5.5 table: iOS "no recycle, a late reply still records, a timer completing with nil drops an event the SDK would record" | **CHANGED** | The SDK now drops at 10 s and ignores a late reply, for log, network and breadcrumb. A wrapper-side reply deadline just under 10 s (as for Android log/network) is now correct on iOS too, and a late answer is discarded rather than recorded. |
| 5.5.4 iOS gap request stays in the pending table until the process dies | UNVERIFIED | Wrapper-internal. With the deadline, the SDK side no longer holds it forever. |
| 5.5 console echo / native log capture: `captureLogs` also gates console, CocoaLumberjack, WebView console and forwarded wrapper output | **New** | `BugseeOptions.h` doc and `BGSWrapperChannelImpl.m:184`. Rel beta7 (fc260bc0). |

### Part 6: Secure rectangles

| Claim | Status | Evidence |
|---|---|---|
| 6.1 buffer `[version, count, l,t,r,b...]`, LE int32 in `NSData`, r/b exclusive, floor/ceil outward | TRUE | `BugseeSPI.h:450-511`. |
| 6.2 version contract; version 0 = unknown means the SDK compares rectangles | TRUE | `BugseeSPI.h:474-481, 291`. `BGSSecureRectanglesVersionUnknown = 0`. The workbook does not mention 0 as a safe fallback; it is. |
| 6.2 iOS polls once per frame and per screenshot, >=100 ms apart idle, display 0 only | TRUE | `BugseeSPI.h:492-499, 506-507`. Header also says up to 10 times a second on main when idle. |
| 6.3 iOS takes points | TRUE | `BugseeSPI.h:483-487` ("Coordinates are in points ... same convention as `addSecureRectangle:`"). |
| 6.4 do not reuse a buffer across threads | TRUE | `BugseeSPI.h:466-472` (use-after-free warning). |
| (new) callback runs on the thread that snapshots the frame (currently main); must be cheap; a thrown exception or non-NSData keeps the previous set | **New detail** | `BugseeSPI.h:492-500`. A managed callback that blocks or throws freezes the old rectangles. |

### Part 7: Data requests

| Claim | Status | Evidence |
|---|---|---|
| 7.2 only flow is `vh`, reply is a String | TRUE | `BGSCaptureDataProviderViewHierarchy.m:24` `BGSManagedHierarchyDataType = @"vh"`, `:331`. |
| 7.4 budget 500 ms from when `requestData` returns | TRUE | `:28` `BGSManagedHierarchyTimeoutMs = 500`; the timer is armed after the call returns (`:340-345`). |
| 7.5 called on the main thread | TRUE | `:299-304` ("Asked on the main thread"). |
| 7.7 after 3 consecutive timeouts, 50 ms until next capture; in-time reply restores 500 | TRUE | `:37-38` (`kBGSManagedHierarchySilentAfterTimeouts = 3`, `...SilentTimeoutMs = 50`); `:340-342, 371, 375`. |
| 7.7 the SDK holds the snapshot for the async reply | TRUE | settle slack 250 ms (`:43`); passes are registered per capture epoch (`:310-322`). |

### Part 8: Report handlers

| Claim | Status | Evidence |
|---|---|---|
| 8.1 `isTerminating` is NO on iOS for recovered reports; no producer of YES | TRUE | `BugseeSPI.h:232-247`, `Bugsee.h:~225-237`. |
| 8.1 live reports: main thread, 30 s per handler, 60 s per chain | TRUE | `BGSIssueReportingCoordinator.m:37,42`. A handler still waiting for main when its bound ends is skipped (`BugseeSPI.h:251-254`; 76e77aa8, rel 7.0.0). |
| 8.1 recovered: off main, 3 s cap, completion not waited for | TRUE | `BGSIssueReportingCoordinator.m:48`; `BugseeSPI.h:255-262`. |
| 8.1 **iOS recovered `onAfter` edits are a coin flip (~1 in 5), SDK fix pending** | **FIXED** | 18fbad44 "recovered-crash handler edits are lost unless they land within a few ms (#229)": the drain now holds the recovered report until its handlers settle (bounded), and a late completion re-persists until the bundle is assembled. First in 7.0.0-beta6. The header still limits the guarantee: late edits count only if completion arrives before bundling (`BugseeSPI.h:259-262`). The workbook's "best-effort, do not assert the edit landed" is now **too pessimistic** for edits made within the 3 s window; edits made synchronously or before completion should land. Not measured on device. |
| 8.1 iOS live handlers on main cannot run during a hang (bugsee-cocoa #135 open) | UNVERIFIED | The handler is now skipped, not run late (`Bugsee.h` doc, 76e77aa8). Issue state not checked. |
| 8.2 `onAfter` at least once, `onBefore` at most once | TRUE | `BugseeSPI.h:267-277` ("not exactly once"). |
| 8.3.3 attachments capped 3 MB each, 5 per report | **CHANGED (not yet true in 7.1.0)** | 7.1.0: `kBGSMaxReportAttachments = 1000` (`BGSReport.m:354`), no size cap on the wrapper path (`BugseeSPI.h:142,165`; `BugseeReport.h:~118` says wrapper additions are "not limited"). The 5/3 MB limit is `bugsee-cocoa` `main` commit `23b668f0` (#354, 2026-11-27) and is **unreleased**. |
| 8.4.1 untouched iOS report reads severity 0; crash/error ship 0 | **CHANGED** | Beta4 (fe857ad9) seeds default severity per type at creation (`BGSReportingRequestImpl.m` ~116-131). A fresh report now reads the configured default. 0 remains possible for a report rebuilt from disk that was never seeded. Keep the 0 mapping defensively. Setter ignores 0 and out-of-range (`BGSReport.m:204-211`: TRUE). |
| 8.4.3 `screenshotDisplayIds` ascending; setter completion synchronous on calling thread | TRUE | `BugseeSPI.h:186-203`. |
| 8.4.5 `replaceLabels:` atomic, no `setLabels:` | TRUE | `BugseeSPI.h:136-138`. |
| 8.4.6 path/bytes attachments return nil when refused; `createAndAddAttachmentWithName:` can return an unadded attachment | TRUE | `BugseeSPI.h:139-185`. |
| 8.4.8 cleared summary reaches `request.json` as `""` on iOS | UNVERIFIED | Not checked. |
| 8.5.2 severity `Low=1` on iOS | TRUE | `BugseeConstants.h:22-38`. [M] |
| report `type` string | TRUE | `BugseeSPI.h:100-109` (`"bug"`, `"crash"`, `"error"`). |

### Part 9: Options

| Claim | Status | Evidence |
|---|---|---|
| 9.2 `$$ENDPOINT` without version; flat `endpoint` alias works | TRUE | `$$ENDPOINT` is in the published manifest (hidden, string) [M]. The alias was not re-checked. |
| 9.3 `getLaunchOptions` is defaults + overrides; "Android also has `getHostLaunchOptions()`" | **CHANGED** | iOS has `+getHostLaunchOptions` too (`Bugsee.h:401`) and had it in beta3 [M]. |
| 9.4 hidden keys and `wrapper_info` may leak into uploaded `sdk.options` on iOS (INFERRED) | **Likely TRUE [S]** | `BGSEnvironment.m:105` uploads `bgs_options().userOptions`. `userOptions` = `_options` (which holds `wrapper_info` and any unknown/hidden key) plus changed typed properties (`BugseeOptions.m:285, 452-460`). No filter was found. Not checked in a bundle. |
| 9.5 "iOS has published manifests for beta1 and beta2" | **CHANGED** | Published for 7.0.0-beta1, beta3, beta7, 7.0.0, 7.0.1, 7.1.0 (HTTP 200 each; also checked). Immutable, release-config, format 1. URL `https://download.bugsee.com/sdk/options/ios/<version>.json`. [M] |
| 9.5 iOS drops unknown option keys silently | TRUE | Unknown keys are stored in `_options` and ignored (`BugseeOptions.m:~250-253, 235`). `mach-exceptions` logs one warning, nothing else does. |
| 9.6 maximum data size shared, iOS default 50 | **CHANGED** | iOS default is now 150 (manifest) and the semantics are "disk for pending reports". |
| 9.6 Android 7.3.0 added `max-pending-*`, workbook says do not forward Android-only `max-pending-*` to iOS | **CHANGED** | iOS now has `config.max-pending-reports` (30) and `config.max-pending-report-age` (30). Gate by the pinned manifest, not by name. |
| 9.6.1 re-derive each bump | TRUE | Both a removal and a default change occurred inside 7.x. |

### Part 10: Verification

| Claim | Status | Evidence |
|---|---|---|
| 10.3.6 simulator app with code signing disabled: keychain -34018, never Launched | UNVERIFIED | Not re-run. |
| 10.6.4/10.6.5 Metal shaders compile from source on main inside `launch()` (`startCapturing` -> `InitMetalDevice` -> `newLibraryWithSource:`) | TRUE [S], UNVERIFIED (thread) | `Capture/Providers/Video/BGSScreenCaptureEngine.m:631-644` (`newLibraryWithSource:` in `InitMetalDevice`), called from `BGSCaptureVideoSource.m:275, 1129, 1138`. Unchanged. That it runs on main inside `launch()` was not traced; the compile call is unchanged since beta3. |
| 10.8.3 iOS before beta5 drops any customer URL containing `bugsee` (`BGSNetworkInterceptionIsBugseeURL`) | TRUE, **FIXED in beta5** | bac30d2f (#193): "tell the SDK's own traffic apart by session, not by URL"; the symbol and constant no longer exist in 7.1.0 (grep: none). Rel 7.0.0-beta5. |

### Part 11: Managed exceptions

| Claim | Status | Evidence |
|---|---|---|
| 11 iOS compiles `logException`/`logUnhandledException` out of the simulator and the no-op does not call completion | **FIXED (partly)** | 143bfd69 / 75342474 (#232): completion now called on simulator and Mac Catalyst; nothing is filed. `Bugsee.m:2147-2166` (handled), `:2170-2200` (unhandled). Rel 7.0.0-beta7. `logError:` has no completion and files nothing on the simulator (`Bugsee.m:2070-2084`). |
| 11 beta3 does not recover an unhandled exception from `override_report.plcrash` | **FIXED** | 7bca39c5 (#177). Rel 7.0.0-beta4. Source: `Detection/Crash/BGSCrashReport.m:285` prefers the override file. |
| 11 crash recovery intermittent in beta3/beta4 | **FIXED** | 5fb5f916 "claim the previous run's report by the build that armed the reporter (#194)". First in 7.0.0-beta5 [S]. Not re-measured on a device. |
| 11.1 "hand the payload across verbatim" (managed frames) | **UNVERIFIED / design gap** | 7.1.0 has no iOS API that takes a managed frame payload. `logException` takes `NSException` or name+reason(+domain, skipFrames) and builds frames from `exception.callStackSymbols` and `callStackReturnAddresses` (`BGSExceptionUtils.m:15-38`). `BugseeExceptionLoggingOptions` (labels, includeVideo, mergingRules) is gone. See Open questions. |
| 11 `includeVideo` on an exception is dead | TRUE (moot) | The option type is removed. |
| 11 Android `logUnhandledException` double report | N/A (Android) | |

### Part 12: Reporting operations

| Claim | Status | Evidence |
|---|---|---|
| 12.4 second `createReport` resets attributes of earlier reports (file-scope globals `internalAttributes`, `screenshotInitialized`) | **FIXED** | `BugseeExtendedReport.m` has no such globals in 7.1.0 (they were at lines 23-24 in beta3). c3c6b9e2 "BugseeExtendedReport keeps its state per instance (#224)"; rel 7.0.0-beta7. The "one created report at a time" rule is no longer needed on iOS. |
| 12.5 iOS `upload` files `source.type = "unknown"`, Android `code_upload` | **CHANGED** | 966ebf3f (#250): iOS `uploadWithSummary` now uses `BGSReportingTriggerTypeUpload` -> `code_upload` (`Bugsee.m:2365`; `BGSReportingTriggerType.m:23`). Beta3 used `...TypeUnknown`. Rel 7.0.0-beta7. |
| 12.7 `deleteCollectedDataOnDevice`: refuses while launched, both flags | TRUE / **new overload** | `Bugsee.h:330-378`. Refused call completes with NO; completion is async on main. `includingBundles` form is new since beta3 (b3e90e77, rel 7.0.0). |

### Part 13-15

| Claim | Status | Evidence |
|---|---|---|
| 13 span API shape (`startTransaction`, span setters, finish) | UNVERIFIED | `BGSSpan.h` changed only in a doc line (`setOperation` effect). [M] |
| 14 iOS appearance is writable `report*Color` properties on `BugseeTheme` | TRUE, with 2 deprecations | `reportSendButtonColor`, `reportCloseButtonColor` are "not applied" (`BugseeTheme.h`). [M] |
| 15 iOS feedback is a separate package pinning the core exactly | TRUE | `feedback-spm/Package.swift`: `.package(url: ".../bugsee/spm", exact: "7.1.0")`. [M] |
| 15 "declaring the artefact is the integration, the wrapper registers nothing further" | **CHANGED for iOS** | Registration is `[BugseeFeedback register]` in `+load` of the `BugseeFeedbackAutoRegister` Objective-C target (`BugseeFeedbackAutoRegister.m`), idempotent, or the host calls `BugseeFeedback.register()` before launch. It is not a given for a .NET binding, which does not link that SPM target. See 5.6 item 6. |

### Part 16-17, Appendix A

| Claim | Status | Evidence |
|---|---|---|
| 16.10 dSYM upload via scheme post-action | UNVERIFIED | The zip ships `Tools/BugseeAgent` and `Tools/BugseeClean`; the README says to keep `Tools/` next to the `.xcodeproj`. [M] |
| Appendix A row "iOS `createNetworkEvent` on beta3" | Widen to 7.1.0 | |
| Appendix A rows for second `createReport`, recovered-edit coin flip, URL `bugsee`, simulator exception, unhandled recovery | Mark fixed with versions (above) | |
| Appendix A row "Every iOS call hopped, including channel submit" | TRUE | |
| (no row) filter timer asymmetry | Needs update | See Part 5 above. |

### Claims that depend on the iOS SDK that I could not verify

- The device-run numbers (2/5, 3/16, 1/5, 2.1 s Launched median, 3/3 failure counts) are measurements on the reference wrapper's devices. Not reproducible from artefacts.
- iOS `NSJSONSerialization` surrogate behaviour, RN bridge null handling: not SDK.
- 8.4.8, 5.4.2, 5.5.4: not re-read.

## 5. Binding author notes (.NET net-ios, no Xamarin)

### 5.1 Distribution and consumption

- **Binary.** `Bugsee.xcframework` in the zip `https://download.bugsee.com/sdk/ios/spm/Bugsee-<version>.zip`. Each release is pinned by SHA-256 in `bugsee/spm/Package.swift`. That `Package.swift` is the single place the checksum is published. [M]
- **Only Swift Package Manager and the direct zip are supported.** No CocoaPods, no Carthage. [M]
- **It is a dynamic framework** (`@rpath/Bugsee.framework/Bugsee`). [M] A .NET iOS app must embed it in `Frameworks/` and sign it with the app. [I] net-ios treats an `.xcframework` `NativeReference` with `Kind=Framework` this way; I did not test it.
- **Simulator slices are universal `arm64`+`x86_64`**, device `arm64` only. Mac Catalyst, tvOS, visionOS slices exist. [M] A net-ios binding needs only `ios-arm64` and `ios-arm64_x86_64-simulator`.
- **Version stamping.** Plan to record the zip version and checksum in one place. Framework `CFBundleShortVersionString` is reliable from 7.0.0 only (it read `1.0` in betas). [M]
- **Symbols.** The zip ships dSYMs per slice and `Tools/BugseeAgent`. The agent resolves symbols for upload. [M]
- **Privacy manifest** is inside the framework. [M]

### 5.2 Frameworks and linker flags (measured)

- `otool -L` of the `ios-arm64` binary lists: Metal, CoreImage, QuartzCore, CoreVideo, CoreGraphics, Security, Foundation, CoreMotion, SystemConfiguration, CoreFoundation, AssetsLibrary, CoreMedia, AVKit, CFNetwork, UIKit, AVFoundation, MetalPerformanceShaders, libc++, libobjc, libSystem. [M]
- The module map's `link framework` list differs slightly (adds OSLog, omits several). **CoreTelephony is deliberately not linked**: "the SDK resolves `CTTelephonyNetworkInfo` with `NSClassFromString` and skips carrier data when the host app has not loaded the framework." [M] A .NET app gets no carrier data unless it loads CoreTelephony (net-ios linking may strip it). [I]
- Because the framework is dynamic, the app does not need to add these frameworks to its own link line. `-ObjC` is not needed for the dynamic framework. [I] The `Bugsee (SPI)` category lives in the same dylib.

### 5.3 Which headers define the surface

| Purpose | Header |
|---|---|
| App-facing API | `Bugsee.h` (umbrella, imports `BugseeConstants.h`, `BugseeOptions.h`, `BugseeReport.h`, `BugseeExtendedReport.h`, `BugseeNetworkEvent.h`, `BugseeLogEvent.h`, `BugseeTheme.h`, `BugseeLogger.h`, `BugseeAttachment.h`, `BugseeReportFields.h`, `BGSSpan.h`, `BGSTransaction.h`, `BugseeExchange.h`) |
| Wrapper contract (SPI) | `BugseeSPI.h`, `BGSOptionsContainer.h`, `BugseeCommunicationManager.h`, `BugseeAPIRequest.h`, `BugseeAPIResponse.h` (the explicit `Bugsee.SPI` submodule) |
| Event types and exchange factory | `BugseeExchange.h` (public) |

For a binding project, bind `Bugsee.h` and `BugseeSPI.h` (+ `BugseeExchange.h`) separately, or bind the SPI header as part of the same API definition. SPI types are `id<...>` protocol values (`BGSReportContract`, `BGSWrapperChannel`, `BGSBreadcrumb`) with no concrete classes, so they bind as protocol interfaces implemented by the SDK. [I]

### 5.4 Public vs SPI

- The SPI is "not app API" and "may change in any core release" (the feedback add-on pins the core exactly because of this; `feedback-spm/Package.swift`). [M] A wrapper must pin the exact native version and re-bind every bump.
- Wrapper-only today: `+setWrapper:`, `+registerExt:`, `BGSWrapperChannel`, `BGSBugseeWrapper`, `BGSReportContract`/`BGSAttachmentContract` (a wrapper's report handler), `BGSExtension`. The public report path for an app is `BugseeReportHandler` + `BugseeReport`. [M]
- Public and wrapper-usable without the SPI: `+getExchangeFactory`, `+addNetworkEvent:requiresFiltering:`, `+addBreadcrumb:requiresFiltering:`, `+log:level:requiresFiltering:`, `+setNetworkEventFilter:`, `+setLogEventFilter:`, `+setBreadcrumbFilter:`, `+defaultNetworkSanitizer`. [M]

### 5.5 Binding friendliness

All read from headers [M] unless marked [I].
- **Objective-C with nullability annotations** (`NS_ASSUME_NONNULL_BEGIN`, `nullable`/`nonnull`). Blocks are typedef'd (`BugseeEmptyBlock`, filter decision blocks, `BGSCallback`). `NS_SWIFT_NAME`, `NS_SWIFT_SENDABLE` and `NS_SWIFT_NONISOLATED` are Swift-only and can be ignored by a bind tool.
- **Protocols a managed type must implement:** `BGSBugseeWrapper` (or `BugseeWrapper`), optionally `BugseeReportHandler`/`BGSReportHandler`, `BGSExtension`. In a binding these are `[Protocol, Model]` with `[Abstract]` on the required members. [I] Required members of `BGSBugseeWrapper`: `wrapperType`, `wrapperVersion`, `wrapperBuild`, `context`, `requestDataWithType:callback:`.
- **Callbacks into managed code come from SDK threads:** lifecycle on a serial QoS user-initiated queue, `vh` on main, `secureRectanglesForDisplay:` on main (per frame, up to 10 per second idle), log/network/breadcrumb filters on the caller thread of the channel, report handlers on main (live) or off main (recovered, possibly the launch thread). [S] The managed code must be cheap and must not block these threads.
- **`static` constants in headers** (`BGSLifecycleEvent*`, `BGSSecureRectanglesVersionUnknown`, `BGSWrapperChannelTimestampNow`) are not exported symbols. `[Field]` will not find them; hand-copy the values. [I] (`nm -gU` shows `BugseeOption*` constants exported, 73 of them, which can be `[Field]`-bound.) [M]
- `@property(class, ...)` (`defaultNetworkSanitizer`) -> static property.
- `BugseeCrashSignals` is `NS_OPTIONS` (NSUInteger) -> `[Flags]` with a native-int underlying type. Several enums are anonymous `typedef enum: NSUInteger` (`BugseeStatus`, `BugseeLifecycleEventType`). `BugseeStatus` raw values "cross the binary-SDK boundary": new cases are appended. [M]
- `timestamp` is `NSTimeInterval` but carries **epoch milliseconds** (breadcrumb, `BGSBreadcrumb.timestamp`, `BGSEvent.timestamp`). The channel's timestamp argument is `int64_t` epoch ms (`BugseeSPI.h:378`). [M]
- Options can be passed as an `NSDictionary` (`+launchWithToken:andOptions:`) or a `BugseeOptions` object. `BugseeOptions` can also take arbitrary keys via `+optionsFrom:` and `-updateLaunchOptions:` (`BugseeOptions.h:17, 38`), which is how `wrapper_info` and non-property keys get in. [M]
- `BugseeOptions` is `NSCoding`; unknown keys are kept and ignored. [S]
- Not in the umbrella, but present: `BugseeAttachment`, `BugseeNetworkEvent` (a concrete class with `+eventWithID:HTTPmethod:...`), `BugseeLogEvent`. [M]

### 5.6 What needs hand-written native glue (all [I] unless stated)

1. **Early registration, iOS.** None strictly required. `+setWrapper:` is a synchronous write with no launch dependency (`Bugsee.m:2990`), so calling it from managed code before `+launchWithToken:` is enough. A thin native shim is only needed if you want registration before managed startup (for example, to be sure the wrapper is in place before a possible deferred launch), which is not an iOS requirement. Compare Android's `initOrder` provider, which is. [S]
2. **`wrapper_info` must be passed at launch** with `type = "DOTNET"` for the SDK's .NET crash defaults (3.2). Either put it in the options dictionary or set `crashSignals` explicitly. This is plain managed code, no glue.
3. **Main-thread hop for launch.** `+launchWithToken:` off main logs a warning and `dispatch_sync`s to main (`Bugsee.m:634-641`). Hop from managed code (`UIApplication.SharedApplication.InvokeOnMainThread` or the dispatch queue) and avoid synchronous waits from main on the calling thread. [S]
4. **Exceptions.** A managed exception cannot cross as a managed stack through the public API (`Open questions`). A native shim that builds an `NSException` whose `callStackSymbols`/`callStackReturnAddresses` carry managed frames is the only route the 7.1.0 code supports. [I] from `BGSExceptionUtils.m:15-38`.
5. **Block marshalling.** Filters take decision blocks that must be called once, within 10 s. A managed filter that is async must keep the block alive and call it once. [S]
6. **Feedback add-on.** `BugseeFeedback` is Swift source (13 Swift files, about 1315 lines) in `bugsee/feedback-spm`, imports `Bugsee.SPI`, and registers itself with `+[Bugsee registerExt:]` via an Objective-C `+load` shim (`BugseeFeedbackAutoRegister`). It exposes `@objc` `+register`, `+shared`, `-showFeedbackUI`, `-setGreeting:`, `-setListener:`. [M] A .NET binding must compile the Swift into its own `.xcframework`, build it against the exact same core xcframework, and bind its `@objc` surface. The add-on must be registered **before** `launch`; "an add-on registered afterwards misses it". [M] (feedback-spm README). The feedback package's tags: `7.0.0-beta1..7`, `7.0.0`, `7.0.1`, `7.1.0`, pinned `exact:` to the same core version. [M]

### 5.7 Other iOS-side facts a binding author needs

- **Launch result.** `+launchWithToken:` returns before capture is up. The `started:` block reports acceptance, not "capture running". A launch from the app delegate while the app reads as background is deferred to `UIApplicationDidBecomeActive`, and the completion reports Launched early (`Bugsee.m:365-425`). [S] Wait for the `Launched` lifecycle event (the wrapper gets it) if you need a running SDK.
- **Crash handling init is synchronous and early** ("required for wrappers which mess with signal handlers before and after Bugsee launch (i.e. Bugsee .NET SDK)", `Bugsee.m:~408, 521`). [S] The default crash handler is Mach+BSD (`crash-handler-type`). Mono/NativeAOT turn SIGSEGV/SIGBUS into `NullReferenceException`. With `wrapper_info` `DOTNET` the SDK excludes SEGV and BUS. The design doc records the trade-off: real native null-dereference crashes in a .NET app are then not reported, and "excluding SIGABRT also drops uncaught NSException crashes" (`.docs/2026-10-14-hybrid-signal-handler.md:~112-116`). [S]
- **Simulator.** Crash reporting and `logException`/`logError`/`logUnhandledException` file nothing on simulators and Mac Catalyst (`#if !TARGET_OS_SIMULATOR && !TARGET_OS_MACCATALYST`). [S]
- **Session/token.** Keychain write by the SDK fails (-34018) for an unsigned simulator app. [UNVERIFIED, workbook 10.3.6]
- **Metal shader compile** happens at capture start from source; cold start costs. [S]
- **Platform floor.** iOS 15 (higher than the .NET iOS default minimum). `SupportedOSPlatformVersion` must be at least 15.0. [I]
- **SDK version at run time.** No `sdkVersion` class member on iOS (3.5). Read the framework Info.plist or use the exported `bgs_sdkVersion` symbol. [M]
- **Data deletion.** `+deleteCollectedDataOnDevice:...` refuses while launched and completes on main with NO. [M]
- **`BugseeSwiftUI`, `BugseeCrashExtension`** are Swift source targets; not relevant to a .NET MAUI/net-ios binding. `BugseeCrashExtension` is for an iOS 27+ Crash Reporter Extension target. [M]

## 6. Open questions

1. **`wrapper_info.type` vs `wrapperType`.** What `wrapperType` string should the .NET wrapper return from `setWrapper:` so the backend and dashboards recognise it, given that the SDK's crash logic needs the exact string `DOTNET` in `wrapper_info.type`? Is `DOTNET` what the backend expects, or should the wrapper pass different strings in the two places? Source did not answer this. The SDK file `BGSWrapperOptions.h` also defines `Unity`, `Xamarin`, `Cordova`; does MAUI/net-ios count as `DOTNET`?
2. **`crashSignals` default for .NET.** Is excluding SEGV and BUS the right default for net-ios (CoreCLR/NativeAOT on iOS, not Mono)? `BGSCrashSignals.h` comments only on Mono and NativeAOT. The design doc (`.docs/2026-10-14-hybrid-signal-handler.md:115`) lists the trade-off as open: "The better long-term design ... install after the runtime and report only if the runtime does not resume the fault". Do we want the wrapper to set the SIGSEGV/SIGBUS bits itself?
3. **Managed exception delivery on iOS.** How does the reference wrapper (React Native) pass a JS stack and debug ids to iOS `logException` in 7.1.0, given the public API takes only `NSException` or name+reason(+domain,skipFrames)? `BugseeExceptionLoggingOptions` is gone and `framesFromException:` reads native call stack properties. Is there an unpublished channel, or does the wrapper subclass `NSException`? The spec `sdk/reporting/bundle/crash.md` says iOS frames from `logException` "may be bare `{"trace": <string>}`" but does not say how a wrapper supplies them.
4. **Attachment limit target.** Which release will carry the 5-attachment / 3 MB limit (#354 is on `main`, not in 7.1.0)? Until then the wrapper must enforce it itself, or document that iOS has no size cap.
5. **`createNetworkEvent`.** Is wiring the factory planned? If not, the workbook should say "never call it" rather than "not on beta3". The `nullable` comment in `BugseeExchange.h` is misleading.
6. **`sdkVersion`/`sdkBuild` on iOS.** Not implemented (checked in headers and exported symbols). When is it planned? Until then, a .NET harness has to use the Info.plist version or `bgs_sdkVersion`.
7. **`data-encryption`.** The option key and enum are still in the published manifest and `BugseeOptions.m`, but absent from the public headers. Is it supported surface for wrappers, or being retired? (The manifest does not mark it `deprecated`.)
8. **Dashboard/receiver side of a `DOTNET` wrapper.** Not an SDK question, but `sdk.wrapper.type` in the bundle comes from the registered wrapper's `wrapperType`, so the .NET value we choose must be agreed with the backend.
9. **Off-main `launch` failure.** The workbook records that an off-main `launch` does not start the SDK. The 7.1.0 and beta3 code does a `dispatch_sync` to main and so should start. Which of the two is right on device, and what was the actual failure the reference hit? Source alone cannot tell.
10. **Recovered-report edit reliability.** Was the 7.0.0-beta6 fix (#229) re-measured against the reference wrapper's one-in-five failure? If not, the workbook's 8.1 trap should stay as "reported fixed in beta6, not re-measured".
11. **`BugseeFeedback` distribution for .NET.** The add-on is Swift source in a separate SPM package pinned to the exact core, with no binary. Do we want to ship our own xcframework build of it per core version, and is rebuilding it against `Bugsee.SPI` supported by the SDK team?
12. **Filter deadline and wrapper timers.** With the 10 s SDK deadline on iOS (#290), should the wrapper adopt the same sub-10 s round-trip deadline on iOS that Android needs, rather than the "no timer on iOS" rule?
13. **7.1.0 vs the `release` branch history.** `origin/main` does not contain the 7.1.0 release commits. Is future work going to `release` or `main`? This matters for tracking the next SDK sync (the audit baseline is `release`).
