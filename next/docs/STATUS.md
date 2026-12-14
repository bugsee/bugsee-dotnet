# Bugsee .NET SDK (next-gen) — status and progress

Snapshot of the rewrite under `next/` on the long-lived `next-gen` branch (tip at time of writing: `d889294`, after PR #11). The old SDK on `master` is untouched.

## Standing decisions

- Xamarin dropped. Targets: `net8.0-android`, `net8.0-ios`, plain `net8.0` facade. Bindings written from scratch.
- Wrapper traffic goes only through the object passed to `setWrapper`; registered wrapper type is `dotnet` (iOS `wrapper_info.type` = `DOTNET`).
- Filters are Flutter-style. Attachments: 5 per report, 3 MB each (both native SDKs enforce it too).
- Android startup hold is ON, with an opt-out. One pre-launch queue policy.
- After a user Stop, new data is discarded (clears are not discarded — see open questions).
- Native pins: Android 7.7.0, iOS 7.2.0 (floors: Android 7.5.0, iOS 7.0.0; Gradle plugin 4.1.1). Audit: `next/docs/sdk-upgrade/7.7.0-7.2.0.md`.
- Labels/severity for exceptions are set through `ReportHandler`, not through `LogException` arguments.
- Crash mask default is ABRT|ILL|TRAP (+FPE except x86/x64). SEGV/BUS are excluded because Mono/CoreCLR use them for managed null references. The NDK extension is always packaged but does not catch SEGV by default.
- Abort hook: `BugseeExceptionHandlers.DoNotAbort = 8` is an opt-out modifier (not in `Default`/`All`); the default still aborts from `AppDomain.UnhandledException`. Documented in `next/docs/facade/p5-exceptions-reports.md`.

## Merged (all into `next-gen`, merge commits, red/green history kept)

| PR | Area |
|----|------|
| #2–#5 | Channel core, privacy core, bindings (Android 7.x AAR + NDK, iOS via SPM), facade base |
| #6–#8 | Facade phases (lifecycle, data, capture, reports, UI, crash gate), Android and iOS adapters |
| #9 | `Bugsee.Build` MSBuild package and `Bugsee.SymbolTool` symbol upload |
| #10 | Integration, SDK 7.7.0 / 7.2.0 adoption, abort opt-out |
| #11 | Playground MAUI app (`next/samples/Bugsee.Playground.*`): setup with QR autoconfig (`BGSAPT:<uuid>`), all feature tabs, offline demo shop. Native scanners (Google code scanner on Android, AVFoundation on iOS); ZXing removed. |

Open PRs: none. Review threads on all ten PRs were fixed (test-first) or answered with reasons and resolved.

## Verified

- Unit/CI: `next-ci` (macOS arm64) green on the merged heads.
- Android emulator and iOS simulator: SDK 7.7.0 / 7.2.0 adoption; labels/severity via `ReportHandler` observed at a loopback mock; Playground setup flow on the emulator against the loopback mock.
- Abort opt-out: emulator, simulator and one real iPhone (evidence: `next/docs/facade/evidence/abort-hook/runs.json`).

## Not verified

- iOS simulator interaction in the Playground; QR camera decode on any device.
- Capture report content, perf spans, privacy video masking.
- Real-Android-hardware scenarios (the intended tablet was not on adb).
- iOS report-handler thread fix at runtime; iOS crash/hang on device.
- Java uncaught-chain skip for non-background-thread origins.
- P7 crash gate is inert (the Stop path calls no `Uninstall`), so a native SEGV is not reported under the default mask.
- Native symbol upload for .NET apps (no Gradle plugin); Windows / Visual Studio paths of `Bugsee.Build`.
- `AddBreadcrumb` now returns true on iOS 7.2.0 — not investigated.

Honest per-item evidence: `next/docs/facade/verification.md`, `next/docs/playground/verification.md`.

## Open decisions (need an owner answer)

1. Public API for per-report `videoIncluded` and per-call options.
2. Typed `DetectExitMemoryLimit` launch property vs `SetCustomOption`.
3. Move the Android floor to 7.7.0.
4. NDK work: `NativeCrashReport` option plus an MSBuild switch to exclude the NDK; native symbol upload step; P7 gate device matrix.
5. Whether clears should also be discarded after Stop.
6. Placeholder wrapper versions.
7. iOS xcframework slimming (about 54 MB).
8. A dedicated skip reason for a named dSYM over the size limit.

## Suggested next steps

1. Real-device pass (Android tablet and iPhone) under the device lock once the tablet is reachable via adb.
2. Resolve the P7 crash-gate gap and the NDK default question (decision 4).
3. Finish the NOT VERIFIED Playground items above.
4. Housekeeping: remove merged worktrees/branches and stale backup bundles (needs owner OK). GitHub may still serve earlier commits by SHA; only GitHub Support can purge them.
