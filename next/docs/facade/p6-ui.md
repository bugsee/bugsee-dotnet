# P6 UI, MAUI, feedback and view hierarchy: phase (b)

Module P6 of the public facade plan (rows H1-H4, I1, K3, L1-L3, M1). **Phase (a)** was the managed core, the public members, the seam interfaces, fakes and unit
tests. **Phase (b)** (this state of the branch) adds the Android and iOS seam implementations, the `Bugsee.Feedback` platform glue and the MAUI-typed code
(`Bugsee.Maui`). What is still not done is in "Deferred", each with its reason. Requests to other modules are in `p6-ui-requests.md`. Design source: `maui-vh-design.md`
(synchronous on main inside `requestData`; collect, probe, assemble).

Evidence tags: **[V]** verified by a test or build in this branch; **[I]** inferred or taken from the design, not run on a device.

## What is in this branch

| Row | Capability | State |
|---|---|---|
| H1 | `Bugsee.Appearance.Report.*` | done, unit tested (tables checked against the pinned SDKs) |
| H2 | `Bugsee.Appearance.Feedback.*` | done, unit tested; **not gated on the feedback package** (deviation, below) |
| H3 | shake / screenshot triggers, style | options, owned by P2 (`Public/Options`); nothing here |
| H4 | `SetKeyboardVisibility` | `[Obsolete]` no-op, done |
| I1 | feedback members + `IFeedbackExtension` seam | done; the package side (`Bugsee.Feedback`) is phase (b) |
| K3 | `BugseeSecure.IsSecure`, `BugseeSecureView` | `BugseeSecure.IsSecure` done (a8d5120), host tested; `BugseeSecureView` deferred (see Deferred) |
| L1 | `CaptureViewHierarchy()` | done over a seam, native half is phase (b) |
| L2 | `SetViewHierarchyProvider(...)` | done (public extension point) |
| L3 | MAUI view tree | the neutral core (collect, probe, assemble, privacy, caps, JSON) is done and fully tested; `MauiTreeReader` is phase (b) |
| M1 | `UseBugsee()` | done (a8d5120): installs `MauiTreeProvider` through `SetViewHierarchyProvider`; does not register feedback (see Deferred) |

## Public API

All in `namespace BugseePlugin` (`BugseePlugin.Maui` for the MAUI package). Every member is guarded (`Guard`), has a "Without a native SDK" remark,
and is mirrored on `IBugsee`.

- **Appearance** (`Public/Appearance`): `Bugsee.Appearance` returns `IBugseeAppearance { Report, Feedback }`. `IBugseeReportAppearance` has 14 colors
  (`BugseeColor?`) and 4 placeholders (`string?`); `IBugseeFeedbackAppearance` has 28 colors, plus an `[Obsolete]` alias `FeedbackVersionChangedTextColor`
  (the old name of `VersionChangedTextColor`). Shape and names follow the old SDK; the color type is the G0 `BugseeColor` struct (nullable: null is "unset").
  A name the running platform lacks (for example `CellBackgroundColor` on Android, `ActionBarColor` on iOS): the write is a **no-op plus one debug
  warning per name and platform** (property name only, never the value), the read returns null. This is the plan's decision on workbook 14.3 (open
  question 3). Without a native SDK: writes dropped (the one per-process neutral warning), reads null.
- **Obsolete**: `SetKeyboardVisibility(bool)`: no 7.x API or option exists [V from the plan], so it does nothing and says nothing.
- **Feedback** (`Public/Bugsee.Feedback.cs`): `ShowFeedbackUI()`, `SetFeedbackGreetingMessage(string?)`, `SetNewFeedbackMessagesHandler(Action<string[]>?)`. They
  forward to the `IFeedbackExtension` that the separate `Bugsee.Feedback` package registers. A greeting or handler set **before** the package registers
  is kept and applied when it does. `ShowFeedbackUI` without the package: nothing, plus one debug warning that names the package.
- **View hierarchy** (`Public/ViewHierarchy`): `CaptureViewHierarchy()`, `SetViewHierarchyProvider(IBugseeViewHierarchyProvider?)`, and the extension
  point types `IBugseeViewHierarchyProvider`, `IBugseeViewNode`, `BugseeViewNodeKind`, `BugseeViewContentKind`. `IBugseeViewNode` is the design's `IUiNode`, made
  public so that a UI-framework package (the MAUI one) installs its tree through the public provider slot and needs no `InternalsVisibleTo` for it.
  **By construction no member can return user-visible text**; the two identifier-like strings are `AutomationId` and `StyleId`.
- **MAUI package** (`BugseePlugin.Maui`): `BugseeMauiOptions { CaptureManagedViewTree = true, IncludeAutomationIds = true }`. `UseBugsee`, `BugseeSecure`,
  `UseBugsee`, `BugseeSecure.IsSecure` and the element reader are done; `BugseeSecureView` and a `RegisterRoot` method are deferred (`ExtraRoots` exists).

## Where the code lives

| Piece | Path |
|---|---|
| neutral walk: seams, caps | `src/Bugsee/Internal/Facade/ViewHierarchy/{ViewTreeSeams,ManagedTreeAssembler,ManagedTreeSource,ViewHierarchyHub,INativeViewHierarchy,NeutralViewHierarchy}.cs` |
| appearance | `src/Bugsee/Internal/Facade/Appearance/*` (`AppearanceTable` is the name table; `AppearanceAccess` the one read/write path; the two implementation classes are mechanical) |
| feedback | `src/Bugsee/Internal/Facade/Feedback/{IFeedbackExtension,FeedbackHub}.cs` |
| runtime partials (per `design-rules.md`, "Seams") | `src/Bugsee/Internal/Facade/Core/FacadeRuntime.{ViewHierarchy,Appearance,Feedback}.cs` |
| iOS router | `src/Bugsee/Internal/Adapters/iOS/IosDataRequestRouter.cs` (stops always answering nil) |
| tests | `tests/Bugsee.Tests/Facade/{ViewHierarchy,Appearance,Feedback}`, `tests/Bugsee.Maui.Tests`, probes `tests/Bugsee.Consumer.Compile/Probe.{Appearance,Feedback,ViewHierarchy}.cs` |

## The view-tree walk (design sections 5 and 6, as built)

`ManagedTreeSource.Capture(reply)` (an `IViewHierarchySource`, the seam the Android router already had) runs **synchronously on the caller's thread** and
replies before it returns, exactly once. Gates: on the main thread (else null, no hop), no blackout (else null; a gate that cannot be read is null), a
provider is installed. Then `ManagedTreeAssembler.Build`:

1. **Collect** (managed, iterative, explicit stack, reference-equality visited set): nodes that are not visible, or at or below opacity 0.001, or have no
   view (unless `Composite`) are dropped with their subtree before any identifier is read. Children are sorted back to front by `ZIndex` (stable). A secure
   boundary's children are never enumerated; content that is not made of views (web, map, media, drawing, native host) is a leaf.
2. **Probe**: ONE call `IGeometryProbe.Probe(handles)` for every surviving handle; a result array of the wrong length answers null.
3. **Assemble**: drop what the probe says is not attached, not shown, alpha at or below 0.001, `Ok == false`, or in a `FLAG_SECURE` window; clip rule
   (a node outside the clip is dropped with its subtree if it is a Page or clips children, otherwise not emitted but its children are still walked and attach
   to the nearest emitted ancestor); composites get the union of their children; pre-order ids; compact JSON with `Utf8JsonWriter` (culture independent).

Caps (all in `ViewTreeLimits`, defaults as designed): **40 ms**, **2000** emitted, **16000** visited, depth **200**, **512 KiB**. Every cap marks the walk the same
way: `truncated: true` on the node where it tripped and on every open ancestor, `options.truncated: true` on the root. The windows (top level) are exempt
from the caps, so a reply always names the root and its windows. An oversized payload is replaced by the root plus its windows, marked; if even that
does not fit, the answer is null. Privacy fails closed in each direction (see the table in the design, 6.2); the exact rules are the tests of
`ManagedTreePrivacyTests`.

Deviations from the design, all deliberate:

- The root option is `framework_version` (not `maui_version`): the core is framework-neutral and the provider supplies `Framework`, `FrameworkVersion`,
  `RootTypeName`. Provider facts, `native_class`, class names and identifiers are validated by shape before they are written (a lone surrogate or a
  NaN cannot be written as JSON, so none of them may reach the writer).
- An unreadable `TypeName` becomes `class_name: "Unknown"` (the node and its geometry are kept) instead of dropping the node.
- A node whose `Children` cannot be read is emitted as a marked leaf (`truncated`), not dropped.
- `NativeHost` content is reported as `content_kind: "native_host"` (the design had no name for it).
- The members that threw are named once per process in one debug warning (`FaultedMembers`, names only, never what the exception said).

## Native mapping

Phase (b) fills these seams; the left column is what exists now.

| Seam (internal) | Android | iOS |
|---|---|---|
| `INativeAppearance` (`SetColor/GetColor/SetString/GetString` by key) | `Bugsee.getAppearance()` then `Appearance.setColor(String, Integer)`, `getColor`, `setString`, `getString`; keys `Report::X` / `Feedback::X` | `BugseeTheme.shared` (`+[Bugsee getAppearance]`), KVC-free property set by the property name in the table (27 writable properties, 2 not applied); setter on the main thread, inline if already there, else a SYNCHRONOUS hop |
| `INativeViewHierarchy.CaptureNow` | `Bugsee.captureViewHierarchy()` | `+[Bugsee captureViewHierarchy]` |
| `INativeViewHierarchy.SetManagedSource` | `AndroidPlatformHost.Instance.SetViewHierarchySource` (exists) | `IosViewHierarchySlot.Set`, routed inline from `IosDataRequestRouter` (done here; request 5 to P2 only asks for the host-side wiring) |
| `IViewHierarchyHost` | `Looper.MyLooper() == Looper.MainLooper`; `Bugsee.isBlackout()` | `NSThread.IsMain`; blackout read not needed (the SDK checks on main before it asks) |
| `IGeometryProbe` | design 5.2 asks for one batch call; built as one JNI crossing per read, see Deferred | C# over UIKit (design 5.2) |
| `ISecureRegions` | `SecureRegionRegistry` snapshots of every display, adapted to `ScreenRect` | same |
| `IFeedbackExtension` | `Bugsee.ext(Feedback.class)` | `BugseeFeedback` (Swift add-on) |

## What phase (b) needs from P1 (exact native members)

**Android** (core AAR `com.bugsee:bugsee-android` 7.6.1, package `com.bugsee.library`):
`Bugsee.captureViewHierarchy()`; `Bugsee.getAppearance()` returning `contracts.appearance.Appearance` with `setColor(String, Integer)`, `getColor(String)`,
`setString(String, String)`, `getString(String)`; `Bugsee.isBlackout()` (the binding surface lists it as bound; confirm). **Feedback AAR**
`com.bugsee:bugsee-android-feedback`: `Bugsee.ext(Class)` with `contracts.extensions.Feedback` (`showFeedbackActivity()`, `setDefaultFeedbackGreeting(String)`,
`setOnNewFeedbackListener(contracts.feedback.FeedbackListener)`), `FeedbackListener` (`onNewMessageSent(String)`, `onNewMessagesReceived(List<FeedbackMessage>)`),
`FeedbackMessage.getMessage()`. For the probe, a hand-written Java class in `Bugsee.Android.Bindings/Java` (precedent `DotNetWrapper.java`):
`com.bugsee.dotnet.wrapper.ViewProbe.probe(Object[] handles, int[] outInts, float[] outFloats)` doing, per handle in its own try/catch,
`isAttachedToWindow`, `isShown`, `getLocationOnScreen`, `getWidth/getHeight`, `getAlpha`, `ViewGroup.getClipChildren`, password input types of `EditText`
and `PasswordTransformationMethod` of `TextView`, and the window `FLAG_SECURE` of the root's `WindowManager.LayoutParams` (once per root). Fallback with no
Java: the same calls from C# through Mono.Android (about 7 JNI crossings per node, not measured).

**iOS** (core xcframework 7.1.0): `+[Bugsee captureViewHierarchy]`, `+[Bugsee getAppearance]` and the writable `BugseeTheme` properties listed in
`tests/Bugsee.Tests/Facade/Appearance/Fixtures/ios-7.1.0-appearance-properties.txt` (`report*`, `feedback*`; `reportSendButtonColor` and `reportCloseButtonColor` are
"Not applied" in the header). **Feedback**: the Swift add-on `BugseeFeedback` from `bugsee/feedback-spm` built into our own xcframework against the exact core and bound:
`+register`, `+shared`, `-showFeedbackUI`, `-setGreeting:`, `-setListener:` (the add-on must be registered BEFORE launch). The probe uses UIKit through
Microsoft.iOS only (`UIView.Window/Hidden/Alpha/Bounds/ConvertRectToCoordinateSpace`, `UIScreen.FixedCoordinateSpace/CoordinateSpace`,
`UIWindow.WindowScene.Screen`, `NSProcessInfo.IsiOSApplicationOnMac`, `UITextField.SecureTextEntry`): nothing for P1.

## Test evidence

Full run on this branch (clean `dotnet build next/Bugsee.Next.sln -c Release`: 0 warnings, 0 errors): `Bugsee.Tests` 1035 passed, `Bugsee.ApiSurface.Tests` 149 passed,
`Bugsee.Maui.Tests` 37 passed (4 surface cases that failed on MAUI references are fixed in the resolver, see the red/green table). New tests of this module in `Bugsee.Tests`: `IosRouterViewHierarchyTests` 13, `ManagedTreeShapeTests` 21, `ManagedTreePruningTests` 25,
`ManagedTreePrivacyTests` 31, `ManagedTreeCapsTests` 22, `ManagedTreeFaultTests` 48, `ManagedTreeSourceTests` 16, `ViewHierarchyFacadeTests` 11, `AppearanceTableTests` 10,
`AppearanceFacadeTests` 104, `FeedbackTests` 19.

Red/green history (commit subjects start `red:` / `green:`; each red commit carries its failing output line):

| Area | red | green |
|---|---|---|
| iOS router | 252fe16 | 7351cf8 |
| payload shape | 695297b | c295c77 |
| probe and clip pruning | 827050f | f9a1110 |
| privacy | f43f603 | e404339 |
| caps, iterative, cycles | 73257ee | 720c71a |
| per-member guards | c67490b, 90b1ee3 | e6d6490 |
| source, hub, public members | d4b8df8 | 987e862 |
| appearance | f02a9a8 | 7ed6e32 |
| feedback | 67a2baf | b1bfa8d |
| Maui options | 7bed3ea | 7fb814e |
| ApiSurface guards (red evidence in the commit text) | n/a | 26ba909 |
| host logic of the phase (b) seams (secure regions, probe batch, ARGB, feedback adapter and registrar, iOS router slot) | bfaa171 | 0fdba92 |
| platform seam sources pinned (Android and iOS, internals grant) | e6c6787 | 7ef9a01 |
| MAUI element reader (nodes, handles, provider, `UseBugsee`, `BugseeSecure`) | 311bed6 | a8d5120 |
| surface tests resolve the MAUI references | 57e33d4 | aa1b010 |
| guarded copy of the native feedback message list | 34c325b | bdf9633 |
| consumer-compile probes (no red: a build gate; mutation by renaming an interface member breaks the build) | n/a | d4132de |

Note: commit `19c74da` ("red: LogException ...") on this branch is not part of this module. It was made by another agent that shared this worktree and it swept
up the staged stub files of the first red of the payload shape (`ManagedTreeAssembler` stub, `ViewTreeSeams`, the four public view-hierarchy types). Its content is
correct for this module; only its message is foreign.

**Mutation testing** (a test must be able to fail). About 130 mutants were applied by script, one at a time, against the new `Internal/Facade/**` code and
`IosDataRequestRouter` with the relevant test classes (each outcome is in the green commit message). Killed: every gate, fallback direction, cap, marker, shape filter,
table entry and wiring flag listed there. Survivors found were closed by extra tests in the same green commit (for example: secure node outside the clip, probe
answers of the wrong length, composite slot refund, null child, kind mismatch). Equivalent mutants left: `break` versus `continue` after a collect-phase trip (same
output), caching the managed source in the hub (every source reads the hub's current provider), the explicit null-reply guard in `ManagedTreeSource.Capture`
(`Capture(null)` is covered separately), and the arbitrary message wording.

## Unverified and open

- **Everything native.** No Android or iOS code of this module ran: probe geometry, the iOS coordinate-space conversion, `FLAG_SECURE`, the iOS router in the real glue, the
  appearance setters, the feedback extension. [I]
- **The 40 ms budget** is the design's proposal and is unmeasured (design 9, gate 1). The caps are parameters of `ViewTreeLimits`.
- **MAUI workload**: `dotnet workload list` shows `maui 8.0.100` and `android 34.0.154` installed (no install was needed); `Microsoft.Maui.Controls 8.0.100` is referenced.
  `Bugsee.Maui` builds Release with 0 warnings on net8.0, net8.0-android and net8.0-ios, and `Bugsee.Maui.Tests` (37) pass on the host. The MAUI reader (`MauiViewNode`,
  `MauiHandles` safe `PlatformView`/`ContainerView` reads, `MauiTreeProvider`, `UseBugsee`, `BugseeSecure.IsSecure`) is **not verified on a device or emulator**.
  [I]
- **ApiSurface guard and MAUI references**: fixed in the surface tests' resolver (NuGet cache `microsoft.maui.*/lib/net8.0`; request 11 is therefore closed by this branch, G0 may still prefer its own form).
- **Clip rule for scroll views.** The design drops an off-screen `ScrollView`/`ItemsView`/`ListView` subtree; the neutral core uses `Page` or the probe's `ClipsChildren`
  for that. It holds if those controls clip natively. [I, device test]
- **Feedback registration.** A module initializer in `Bugsee.Feedback` only runs once the assembly is loaded. `BugseeFeedback.Register()` (idempotent) exists, and the public
  `BugseeFeedback.MessageSent` event exists (`FeedbackInternalsAccess.cs` grants the internals). The native feedback code is not run on a device. [I]
- **Deviations from the plan**: (1) feedback appearance is **not** gated on the package: the native store keeps keys independently of whether the feedback screen exists, and
  gating would drop values set before the package registers; (2) `SetNewFeedbackMessagesHandler` takes `Action<string[]>?` instead of the old named delegate, because the ApiSurface
  guards reject a public delegate (compiler-generated members are undocumented and nullable-oblivious); lambdas and method groups convert unchanged; (3) without a native SDK appearance writes are dropped,
  not stored (plan rule 9 lists attributes and the user identifier as the kept ones).
- **Android multi-display**: the request does not say which display asks (design 5.5); the same tree is served to each request.
- **iOS presentation layer**: the native iOS tree uses the presentation layer when there is one, the probe uses the model layer (design 10).

## Deferred

Not done in this branch. Each has the reason; none is hidden behind a passing test.

- **Batched native `ViewProbe`** (design 5.2). `AndroidGeometryProbe` reads each property through Mono.Android, so one node costs about 9 JNI crossings (location, attached, shown,
  width, height, alpha, clip, input type, layout params). The Java `com.bugsee.dotnet.wrapper.ViewProbe.probe(Object[], int[], float[])` described under "What phase (b) needs from P1"
  is not written. Reason: it belongs to the bindings module (Java under `Bugsee.Android.Bindings/Java`, compiled by its wrapper AAR target, plus a binding Metadata entry), no request
  item asked for it explicitly until now (request 12 in `p6-ui-requests.md`), and its value is only measurable on a device against the 40 ms budget, which has not been run. The seam
  (`IGeometryProbe`) and the tested batch loop do not change when it lands. Cost of the current version: unmeasured.
- **`BugseeSecureView`** (K3). Reason: it must publish its rectangle through P3's public secure-view API (`AddSecureView`, request 9), which is not available to this module, and it needs a
  device to prove the rectangle is blacked out. `BugseeSecure.IsSecure` (which the managed walk honors) is done.
- **`RegisterRoot`** (a method form of roots). `BugseeMauiOptions.ExtraRoots` (a list the reader walks next to the window roots) is done. Reason: the list covers the need at configuration time; a runtime `RegisterRoot` is not written and nothing in this branch calls for it.
- **`BugseeFeedback.Register()` from `UseBugsee()`**. Reason: `Bugsee.Maui` references only the core package (`Bugsee.csproj`), not the optional `Bugsee.Feedback` package, so `UseBugsee` cannot call
  it without making feedback a hard dependency. An app that uses feedback calls `BugseeFeedback.Register()` at startup, before `Bugsee.Launch`.
