# Bugsee for .NET — next generation (work in progress)

Rewrite of the .NET SDK against the 7.x native SDKs, following the cross-platform
wrapper workbook (`github.com/bugsee/specs`, `sdk/wrapper-workbook`). The existing
SDK in the repo root (`Bugsee/`, `Bugsee.Android.Bindings/`, ...) is **not touched**;
this tree evolves in parallel and nothing here reuses its code.

Snapshots used while planning, in `docs/sync/`:
`workbook-snapshot-2026-11-30.md`, `android-sync-report.md` (workbook vs Android 7.6.1),
`ios-sync-report.md` (workbook vs iOS 7.1.0). Where a sync report disagrees with the
workbook, the sync report (read from source) wins until the specs PR lands.

## Decisions

| Topic | Decision |
|---|---|
| Native pins | Android 7.6.1 (+ NDK, Gradle plugin 4.1.1), iOS 7.1.0 (SPM). One file: `versions.json`, mirrored by `build/Versions.props`, guarded by `VersionPinsTests`. Floors: Android 7.5.0, iOS 7.0.0 |
| Target frameworks | `net8.0-android`, `net8.0-ios` (floor), plus a plain `net8.0` facade. No Xamarin, no netstandard, no net7 or older. Add newer TFMs only when a newer-only API is needed |
| Tooling | Needs the .NET 8 SDK with net8 `android`/`ios` workloads (`global.json`; `source scripts/env.sh`). The default 9/10 SDKs cannot build net8 mobile |
| Bindings | Written from scratch, one project per platform, only what the new SDK needs. Hand-written Java/Objective-C lives in the bindings projects |
| Two layers | (1) Customer-facing API forwards to the **public** SDK APIs (launch, stop, user filters, ...). (2) Everything the wrapper itself exchanges with the SDK (its filters, logs, network events, breadcrumbs, lifecycle, `requestData`, secure rectangles, report handlers) goes **only** through the object passed to `setWrapper` (Android `BugseeWrapper` + channel, iOS `BugseeSPI.h`), never through public APIs |
| Filters | The wrapper's managed filters run in C# before submit; submit through the channel with `requiresFiltering = true`, so the embedder's native filter still runs afterwards (Flutter style). Wrapper-owned filter getters (`specs/sdk/wrapper-filters`) are proposed, not shipped in 7.6.1 / 7.1.0; keep the filter logic in one place so it can move |
| Wrapper type | Registered type (`setWrapper` / `getWrapperType`) is lowercase `dotnet`. The iOS `wrapper_info.type` launch option stays upper-case `DOTNET`: the SDK compares it case-sensitively and keys its crash handling off it |
| Crash signals | Pass `capture.crash-signals` explicitly at launch on both platforms, plus `wrapper_info.type = "DOTNET"` on iOS. Default for .NET (**proposed**, `CrashSignalMask.DefaultForDotNet`): ABRT, ILL, TRAP, plus FPE on arm64; SEGV and BUS left out because the .NET runtimes turn them into `NullReferenceException`. Pending SDK-team confirmation. Today it is a tested helper only: the launch-options assembly in the facade phase will apply it, and nothing applies it yet |
| Android startup hold | decided ON by default (`com.bugsee.wrapper-hold=true`: recording is blacked out until the managed side calls `DotNetWrapper.notifyWrapperReady()`), but OFF in the shipped bindings manifest: the managed call and the facade controller release exist, but no production Android lifecycle seam (phase b) reaches them yet, so turning it on would record black forever. `HoldPairingTests` and `ProviderTests` fail if the meta-data appears without a seam that releases it. An app can opt in by declaring the meta-data itself once phase b lands |
| Attachments | 5 per report, 3 MB (3 * 1024 * 1024 bytes) each, enforced by the wrapper until the SDKs ship the limit |
| Pre-launch queue | One policy for logs, network events and breadcrumbs: keep with the production stamp, submit on `Launching` |
| Privacy | Nothing from a native error message or user value in a reject or a log (workbook 1.6) |
| Public namespace | Every public type is in `BugseePlugin` (`using BugseePlugin; Bugsee.Launch(...)` as in the old SDK); `BugseePlugin.Maui` and `BugseePlugin.Extensions.Logging` in their packages. Internals `BugseePlugin.Internal.*`, bindings `BugseePlugin.Bindings.iOS` / `.Android`. No namespace starting with `Bugsee` may ship (it breaks that line with CS0234); `tests/Bugsee.Consumer.Compile` is the gate. See `docs/facade/design-rules.md` |
| Facade shape | `public static partial class Bugsee` plus `partial interface IBugsee`, one partial file per area; `internal partial class FacadeRuntime` composition root with one `INative<Area>` seam per area and a fake in the tests. Every public member runs in `Guard` and never throws into app code. Plain `net8.0` is a documented no-op (`Bugsee.IsSupported == false`) |
| Public API gate | `Microsoft.CodeAnalysis.PublicApiAnalyzers` per package and target framework (`src/<pkg>/PublicAPI/<tfm>/`), plus `tests/Bugsee.ApiSurface.Tests` (namespaces, leaks, docs, nullability, async naming, `IBugsee` mirror, TFM parity, source rules). Details in `docs/facade/design-rules.md` |
| Packages | `Bugsee`, `Bugsee.Maui`, `Bugsee.Feedback`, `Bugsee.Extensions.Logging` (all in `Bugsee.Next.sln`, created once so modules never edit the solution). The MAUI sample is in the solution with its build step off (needs the MAUI workloads) |

## Layout

```
global.json            pins the .NET 8 SDK
versions.json          the single source of native versions
build/Versions.props   MSBuild mirror of versions.json
src/Bugsee/            public library (net8.0 facade + net8.0-android + net8.0-ios)
src/Bugsee.Maui/, src/Bugsee.Feedback/, src/Bugsee.Extensions.Logging/   add-on packages (shells until their modules land)
samples/Bugsee.Sample.Maui/   MAUI sample (shell; not in the default build)
tests/Bugsee.Tests/    unit tests incl. the version drift guard and the facade core
tests/Bugsee.ApiSurface.Tests/   reflection guards over the built packages (all target frameworks)
tests/Bugsee.Consumer.Compile/   customer-shaped project that must compile for all target frameworks
docs/facade/           design rules for the public facade
scripts/env.sh         puts the .NET 8 SDK on PATH
docs/sync/             planning snapshots (see above)
```

## Build and test

```
source scripts/env.sh
dotnet build Bugsee.Next.sln
dotnet test tests/Bugsee.Tests
dotnet test tests/Bugsee.ApiSurface.Tests   # builds every package for net8.0, net8.0-android, net8.0-ios first
```

## Working rules (for everyone, including sub-agents)

- Do not edit anything outside `next/`. Do not touch the old SDK.
- Do not push, open PRs, or contact any real endpoint; tests use a dead loopback endpoint and a placeholder token only (workbook 10.6).
- Never hand-write an enum value or option key: extract it from the pinned SDK source or manifest and test it (8.5, 9.6).
- Keep tests honest: a test must be able to fail (mutate the thing it guards at least once and watch it fail).
