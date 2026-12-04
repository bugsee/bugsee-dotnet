# Bugsee.iOS.Bindings

`net8.0-ios` binding of the Bugsee iOS SDK **7.1.0** (the pin in `build/Versions.props`, mirrored in
`native.json`) plus a small hand-written Objective-C glue. Everything is `internal`; the customer API is
the `Bugsee` assembly. What is bound and why: [binding-surface.md](binding-surface.md).

## Build

```
source ../../scripts/env.sh                 # .NET 8 SDK with the ios workload
scripts/fetch-native.sh                     # downloads Bugsee.xcframework, verifies SHA-256, unpacks to native/
scripts/build-glue.sh                       # native/BugseeGlue.xcframework (ios-arm64 + simulator arm64/x86_64)
dotnet build -c Release
dotnet test ../../tests/Bugsee.iOS.Bindings.Tests
```

`native/` is git-ignored: no binary is committed. `fetch-native.sh --zip FILE` uses a zip you already have
(still verified). The checksum is pinned in `native.json`; the tests tie it to the real `Package.swift` of the
tag (see below).

Not in `Bugsee.Next.sln` yet. A fresh clone must run the two scripts before `dotnet build`; the project fails with
a message that says so if `native/` is empty.

## How the binding consumes the SDK

The SDK is a **dynamic xcframework** (`@rpath/Bugsee.framework/Bugsee`), distributed only as an SPM
`binaryTarget` zip. There is no CocoaPods. The project references it as

```xml
<NativeReference Include="native/Bugsee.xcframework"><Kind>Framework</Kind><SmartLink>false</SmartLink></NativeReference>
```

The glue is a **static library** xcframework, force-loaded so its `+load` runs at start-up:

```xml
<NativeReference Include="native/BugseeGlue.xcframework"><Kind>Static</Kind><ForceLoad>true</ForceLoad>...
```

Both travel inside the binding assembly (`Bugsee.iOS.Bindings.resources.zip`, about 54 MB because the whole SDK
xcframework, all slices, is embedded) and are unpacked by the app build.

Verified (build only, no run): a throwaway net8.0-ios app that references the binding builds and links for
`iossimulator-arm64` (Debug) and `ios-arm64` (Release, code signing off). The bundle contains
`Frameworks/Bugsee.framework`, the executable has `@rpath/Bugsee.framework/Bugsee` as a load command and an
`@executable_path/Frameworks` rpath, and the glue's symbols (`BGSNetBridge`) are in the executable.

Option keys are `[Field(..., "__Internal")]` constants resolved with `dlsym` against the process. That works when
the framework is loaded at start-up (it is: it is a link-time dependency). **Not run on a device**, so the lookup
itself is unobserved.

## The SPI (`Bugsee.SPI`) is internal: what the binding author must do

- `+setWrapper:`, `BGSBugseeWrapper`, `BGSWrapperChannel`, `BGSReportContract` are declared in `BugseeSPI.h`, an
  **explicit submodule** (`explicit module SPI`) of the framework module map. `import Bugsee` does not bring it in;
  a client asks for it with `#import <Bugsee/BugseeSPI.h>` or `@import Bugsee.SPI;`.
- The headers **do ship** inside every slice of the xcframework (`Bugsee.framework/Headers/BugseeSPI.h`,
  `BGSOptionsContainer.h`, `BugseeCommunicationManager.h`, `BugseeAPIRequest.h`, `BugseeAPIResponse.h`). The glue
  compiles with `-F native/Bugsee.xcframework/<slice>` and `#import <Bugsee/BugseeSPI.h>`: nothing else to configure.
  `scripts/build-glue.sh` does exactly that, against the pinned headers.
- A .NET binding generator (`btouch`) never reads headers; it reads `ApiDefinition.cs`. So the SPI types are bound
  by hand, `[Internal]`, with their selectors checked against the headers by `scripts/extract-surface.py` and the
  tests. **Only what managed code must call is bound** (the channel, the report contract); the wrapper itself
  (`BGSBugseeWrapper`) is implemented in Objective-C inside the glue and never appears in C#.
- The SPI "may change in any core release" (the feedback add-on pins the core exactly for the same reason). Pin the
  exact native version and re-run `extract-surface.py`, then the tests, on every bump. `FixtureEqualsWhatTheFetchedHeadersSayNow`
  fails when the headers move away from `native-surface.json`.
- Header constants that are `static` (`BGSLifecycleEvent*`, `BGSSecureRectanglesVersionUnknown`,
  `BGSWrapperChannelTimestampNow`) are not exported symbols and cannot be `[Field]`-bound. The lifecycle names are
  generated into `LifecycleEvents.g.cs`; the two numeric constants are not used (the glue never returns a
  secure-rectangle version; the managed side passes -1 as the channel timestamp for "now").

## What the glue does

`glue/include/BGSNetIdentity.h` is the one place the wrapper types and the wrapper version live: `dotnet` for `setWrapper:` and the exact `DOTNET` for `wrapper_info.type`.
`glue/src/BGSNetBridge.m`:

1. **Registers the wrapper from `+load`** (before managed start-up, before any launch) and again from the launch
   helper (in case the linker dropped `+load`), through one `dispatch_once` around the only `+[Bugsee setWrapper:]`
   call. The identity is refined later with `refineIdentityWithBuild:context:` on the *same* object, so no second
   channel is minted (workbook 5.1, "superseded channel").
2. **`BGSBugseeWrapper`** delegating to the managed `BGSNetWrapperDelegate`: lifecycle (prefix stripped once, unknown
   names forwarded as is), `vh` data requests (delivered to the delegate on the main thread via the asynchronous hop; reply exactly once; nil only if there is no delegate or it throws; a silent delegate is NOT answered by the glue, because the SDK bounds the request itself with `BGSManagedHierarchyTimeoutMs`, 500 ms, extracted into `native-surface.json` as `dataRequestTimeoutMs`, or 50 ms after 3 consecutive timeouts, and an early nil would count as an answer and defeat that degradation), secure rectangles (managed
   returns the little-endian int32 buffer; only an `NSData` is passed on), report hooks (completion exactly once,
   completed natively when the process is terminating or the hook throws). `onWrapperChannelAvailable:` is the first
   thing that runs and does one atomic store.
3. **Launch helper** builds the launch dictionary: `wrapper_info = {type: "DOTNET", version, build}` and, **only
   when the caller supplies one**, `capture.crash-signals` (via the SDK's exported key symbol). No default mask is
   chosen here. See "Open questions".
4. **Main-thread hop** for `launch`, `relaunch`, `stop`, `showReportDialog`, `deleteCollectedDataOnDevice`, `captureViewHierarchy`, the secure-view calls and
   the `vh` data request's delegate call: inline on main, `dispatch_async` otherwise. There is no synchronous dispatch to main (the SDK does one itself
   when launched off main), with ONE exemption: appearance (`setAppearanceValue:forName:`, `appearanceValueForName:`, facade group 2) must be synchronous so a
   set followed by a get agrees (workbook 5.6.2a). It runs inline on main and otherwise queues to main and waits with a BOUNDED wait
   (`mainSyncTimeoutSeconds`, default 2 s, never forever), so a main thread that is itself waiting for the caller cannot deadlock it; on timeout the call
   returns NO/nil and the queued set still lands. A test pins that this is the only wait in the glue. Public setters that must stay ordered with a later
   returning call (workbook 5.6) are plain calls to the lock-only SDK setters.
5. **No logs, no error text** (workbook 1.6): the glue has no `NSLog`, formats no `NSError` or exception text, and a
   test scans it for both.

## Tests (`tests/Bugsee.iOS.Bindings.Tests`, plain net8.0, no device)

- `native.json`: version equals `BugseeIosSdkVersion`; `zipSha256` and `zipUrl` equal the `binaryTarget` in the
  **verbatim `Package.swift` of tag 7.1.0** (`Fixtures/spm-Package.swift.7.1.0`, whose git blob id was read from the
  tag and is recorded in `native.json`, so an edited copy no longer hashes to it); the fetch script hashes before it
  unzips and really rejects a wrong zip; no binary is tracked.
- Glue source: one `dotnet` literal and one `DOTNET` literal; one `setWrapper:` call, at `+load` and before the SDK launch; `wrapper_info`
  built from the constant; no invented crash mask; no `dispatch_sync`/waits; the hop shape and its use by the four
  entry points (the SDK call must sit inside the hop block; a negative case proves a call after the block is rejected), the data request's delegate call inside the hop and no glue-side timer; channel stored first and atomically; once-guards; no logs.
- `GlueHostTests`: compiles the glue against a **stub** SDK and runs `glue-host-tests/harness.m` on the Mac
  (once-guards, prefix, launch options, hop inline on main / asynchronous off main without blocking, the `vh` delegate runs on main, a silent delegate gets no answer from the glue, a late reply is delivered once). The child's stdout and stderr are read concurrently under a 3 minute kill timeout. Proves the
  glue's own logic only.
- Binding surface: every enum value, option key, lifecycle name and selector equals `native-surface.json`
  (extracted from the headers and, for what no header declares, from the pinned `bugsee-cocoa` source);
  `binding-surface.md` lists exactly the bound types and blocks; nothing "deliberately not bound" is bound.
- Tests that need the fetched SDK (`FixtureEqualsWhatTheFetchedHeadersSayNow`,
  `EveryBoundOptionKeyIsAnExportedSymbolOfTheFetchedBinary`) skip with a visible reason when `native/` is empty.
  CI that claims to verify the binding must fetch first.

Re-extract after a pin change:
`python3 -I scripts/extract-surface.py --headers native/Bugsee.xcframework/ios-arm64/Bugsee.framework/Headers --source-repo <bugsee-cocoa clone> --source-commit <release commit>`
(reads the clone with `git show`; never checks out or modifies it).

## Open questions (carried from the iOS sync report, not decided here)

1. **Default crash-signals mask for .NET: decided from the SDK sources (`docs/facade/crash-mask-decision.md`), not device verified.** The glue passes
   `capture.crash-signals` only when the caller supplies one; the managed layer is to supply
   `CrashSignalMask.DefaultForDotNet()` (ABRT, ILL, TRAP; plus FPE on arm64; never SEGV or BUS) when the embedder does not.
   The facade launch-options translation applies it; the SDK has no chain-first or early-install mode, so SEGV/BUS stay out.
2. **Two type strings (decided).** `wrapper_info.type` is exactly `DOTNET` (the SDK compares it case-sensitively and keys its
   crash logic off it); the type registered with `setWrapper:` (what the backend sees as `sdk.wrapper.type`) is lowercase
   `dotnet`. Two constants in `BGSNetIdentity.h`.
3. **Wrapper version source.** `BGS_NET_WRAPPER_VERSION` is a placeholder (`0.0.0-next`); `build-glue.sh
   --wrapper-version` overrides it. The next-generation managed package has to say where the real value comes from.
4. **Managed exception delivery, `createNetworkEvent`, `sdkVersion`, `data-encryption`, attachment limit** (report Q3,
   Q4, Q5, Q6, Q7): not bound or not relied on; see binding-surface.md.
5. **Unobserved:** every runtime behaviour. Nothing was run on a device or simulator: registration order against a real
   crash recovery, the off-main launch outcome (report Q9), `__Internal` field lookup, report hooks on the real SDK.
6. **Feedback add-on:** out of scope (separate Swift package).

## Shared-file changes the orchestrator needs

- Reference this project from `src/Bugsee/Bugsee.csproj` for `net8.0-ios` (and keep the assembly name `Bugsee`, which
  `InternalsVisibleTo` names).
- Add both projects to `Bugsee.Next.sln` (the iOS binding builds only with the .NET 8 iOS workload and on macOS).
- CI step before the build: `scripts/fetch-native.sh` then `scripts/build-glue.sh` (Xcode required).
- Optional: a `VersionPinsTests` row for `native.json`; this project's own test already checks it.
