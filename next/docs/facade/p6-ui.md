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
| K3 | `BugseeSecure.IsSecure`, `BugseeSecureView` | `BugseeSecure.IsSecure` done (a8d5120), host tested; since fix pass B it also registers the element's native view with `AddSecureView` on handler changes (verified on iOS simulator and Android emulator, see verification.md); `BugseeSecureView` deferred (see Deferred) |
| L1 | `CaptureViewHierarchy()` | done over a seam; the Android and iOS seam implementations call the bound native members (see Native mapping); the iOS managed-tree path ran on the iOS 18.4 simulator up to the SDK capture parts (verification.md, fix pass B item 3); bundle sent to the server: NOT VERIFIED; Android ran on emulators |
| L2 | `SetViewHierarchyProvider(...)` | done (public extension point) |
| L3 | MAUI view tree | the neutral core (collect, probe, assemble, privacy, caps, JSON) is done and fully tested; the MAUI element reader (`MauiTreeProvider`, `MauiViewNode`, `MauiHandles`) is done (a8d5120), host tested; on the iOS 18.4 simulator the managed tree reaches the capture parts (`framework: maui`, `secure: true`, verification.md item 3); bundle sent to the server: NOT VERIFIED |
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
- **MAUI package** (`BugseePlugin.Maui`): `BugseeMauiOptions { CaptureManagedViewTree = true, IncludeAutomationIds = true }`. `UseBugsee`, `BugseeSecure`
  (the `BugseeSecure.IsSecure` attached property; its Get and Set never throw: null or a failed read gives false, a failed write does nothing) and the element reader are done; `BugseeSecureView` and a `RegisterRoot` method are deferred (`ExtraRoots` exists).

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

The seam implementations of phase (b), against the P1 rows that were actually used (`p1-bindings.md`, the P6 rows of the Android table and of the iOS table).
The left column is the internal seam.

| Seam (internal) | Android | iOS |
|---|---|---|
| `INativeAppearance` (`SetColor/GetColor/SetString/GetString` by key) | `Bugsee.Appearance` (`getAppearance()`) then `SetColor(string, Integer)`, `GetColor`, `SetString`, `GetString`; keys `Report::X` / `Feedback::X` | `BGSNetBridge.SetAppearanceValue(NSObject?, name)` and `BGSNetBridge.GetAppearanceValue(name)`, by the `BugseeTheme` property name in the table (27 writable properties, 2 not applied); the main-thread hop is inside the glue (`MainSyncTimeoutSeconds`, default 2 s) |
| `INativeViewHierarchy.CaptureNow` | `Bugsee.CaptureViewHierarchy()` | `BGSNetBridge.CaptureViewHierarchy()` (inline on main, a hop otherwise, inside the glue) |
| `INativeViewHierarchy.SetManagedSource` | `AndroidPlatformHost.Instance.SetViewHierarchySource` (exists) | `IosViewHierarchySlot.Set`, read inline by the default source of `IosDataRequestRouter` (done) |
| `IViewHierarchyHost` | `Looper.MyLooper() == Looper.MainLooper`; `Bugsee.IsBlackout` | `NSThread.IsMain`; `IsBlackout()` returns false (an inference, see Unverified) |
| `IGeometryProbe` | one JNI crossing per read through Mono.Android (the batched Java probe is Deferred) | C# over UIKit (design 5.2) |
| `ISecureRegions` | `SecureRegionRegistry` snapshots of every display, adapted to `ScreenRect` | same |
| `IFeedbackExtension` (package `Bugsee.Feedback`) | `FeedbackAccess.IsAvailable` (static property), `FeedbackAccess.Show()`, `FeedbackAccess.SetGreeting(string?)`, `FeedbackAccess.SetListener(IFeedbackListener?)` (listener `OnNewMessageSent(string)`, `OnNewMessagesReceived(IList<string>)`) | `BGSNetFeedbackBridge.EnsureRegistered()` (before launch), `IsAvailable()`, `Show()`, `SetGreeting(string?)`, `SetHandlers(received, sent)` (both null removes) |
| secure view (`BugseeSecureView`, Deferred) | `Bugsee.AddSecureView(Android.Views.View)` / `RemoveSecureView`, bound, not called | `BGSNetBridge.AddSecureView(UIView)` / `RemoveSecureView`, bound, not called |

## What phase (b) needs from P1 (exact native members)

These are the P1 rows this branch calls (`p1-bindings.md`, P6 rows). All are bound; none of them ran on a device.

**Android** (core AAR `com.bugsee:bugsee-android`, package `com.bugsee.library`): `Bugsee.CaptureViewHierarchy()`; `Bugsee.Appearance` with `SetColor(string, Integer)`,
`GetColor(string)`, `SetString(string, string)`, `GetString(string)`; `Bugsee.IsBlackout`. **Feedback** (`com.bugsee.dotnet.feedback.FeedbackAccess`, the hand-written helper of the feedback
binding): the static property `FeedbackAccess.IsAvailable`, `Show()` (false when absent or failed, never throws), `SetGreeting(string?)`, `SetListener(IFeedbackListener?)`, with
`IFeedbackListener.OnNewMessageSent(string)` and `OnNewMessagesReceived(IList<string>)`. For the probe, a hand-written Java class in `Bugsee.Android.Bindings/Java` (precedent `DotNetWrapper.java`) is still
requested and **not** used by this branch (request 12): `com.bugsee.dotnet.wrapper.ViewProbe.probe(Object[] handles, int[] outInts, float[] outFloats)` doing, per handle in its own try/catch,
`isAttachedToWindow`, `isShown`, `getLocationOnScreen`, `getWidth/getHeight`, `getAlpha`, `ViewGroup.getClipChildren`, password input types of `EditText`
and `PasswordTransformationMethod` of `TextView`, and the window `FLAG_SECURE` of the root's `WindowManager.LayoutParams` (once per root). Fallback with no
Java (what runs now): the same calls from C# through Mono.Android (about 9 JNI crossings per node, not measured).

**iOS** (core xcframework): `BGSNetBridge.CaptureViewHierarchy()`, `BGSNetBridge.SetAppearanceValue(NSObject?, name)` and `BGSNetBridge.GetAppearanceValue(name)` for the writable `BugseeTheme`
properties listed in `tests/Bugsee.Tests/Facade/Appearance/Fixtures/ios-7.1.0-appearance-properties.txt` (`report*`, `feedback*`; `reportSendButtonColor` and `reportCloseButtonColor` are
"Not applied" in the header). **Feedback** (`BGSNetFeedbackBridge`, the glue over the Swift add-on `BugseeFeedback` from `bugsee/feedback-spm`): `BGSNetFeedbackBridge.EnsureRegistered()` (BEFORE launch), `BGSNetFeedbackBridge.IsAvailable()`,
`BGSNetFeedbackBridge.Show()`, `BGSNetFeedbackBridge.SetGreeting(string?)`, `BGSNetFeedbackBridge.SetHandlers(received, sent)`. The probe uses UIKit through
Microsoft.iOS only (`UIView.Window/Hidden/Alpha/Bounds/ConvertRectToCoordinateSpace`, `UIScreen.FixedCoordinateSpace/CoordinateSpace`,
`UIWindow.WindowScene.Screen`, `NSProcessInfo.IsiOSApplicationOnMac`, `UITextField.SecureTextEntry`): nothing for P1.

## Test evidence

Full run on this branch at its final commit (clean `dotnet build next/Bugsee.Next.sln -c Release` after fetch-native, build-glue, fetch-feedback and build-feedback: 0 warnings, 0 errors, including net8.0-android; the commit before it, 2bb5f9a, did not build for net8.0-android, CS1955, because it was checked by host tests only): `Bugsee.Tests` 1130 passed (`-c Release`; counts of earlier commits in this branch differ because tests were added), `Bugsee.Maui.Tests` 40 passed, `Bugsee.Android.Bindings.Tests` 65 passed, `Bugsee.iOS.Bindings.Tests` 122 passed, `Bugsee.Extensions.Logging.Tests` 1 passed (`Bugsee.Consumer.Compile` has no tests, it is a build gate), every test project passing, P6DocsTests 68 passed,
`Bugsee.ApiSurface.Tests` 149 passed: the surface tests resolve the NuGet-only MAUI references from the package cache (the resolver change df88679/b094bef is carried on this branch, an out-of-scope edit, see Unverified). The stack overflow of the assembler in Debug builds is fixed (the assemble phase keeps an explicit stack, test `TheAssemblePhaseUsesAnExplicitStackNotOneFramePerTreeLevel`). New tests of this module in `Bugsee.Tests`: `IosRouterViewHierarchyTests` 13, `ManagedTreeShapeTests` 21, `ManagedTreePruningTests` 25,
`ManagedTreePrivacyTests` 31, `ManagedTreeCapsTests` 23, `ManagedTreeFaultTests` 48, `ManagedTreeSourceTests` 16, `ViewHierarchyFacadeTests` 11, `AppearanceTableTests` 10,
`AppearanceFacadeTests` 104, `FeedbackTests` 19.

Red/green history (commit subjects start `red:` / `green:`; each red commit carries its failing output line):

| Area | red | green |
|---|---|---|
| iOS router | 252fe16 | 7351cf8 |
| payload shape | 83854be | 68227be |
| probe and clip pruning | d4f4bd5 | d8b62d0 |
| privacy | 861e6c6 | f798df9 |
| caps, iterative, cycles | 357c785 | ea16998 |
| per-member guards | 6d65448, adfb87d | 1da7535 |
| source, hub, public members | 8fde280 | 44f5174 |
| appearance | e936f6d | 46c6f15 |
| feedback | c1336f0 | 589ee4a |
| Maui options | 126e4a1 | 2d976b6 |
| ApiSurface guards (red evidence in the commit text) | n/a | 54acf34 |
| host logic of the phase (b) seams (secure regions, probe batch, ARGB, feedback adapter and registrar, iOS router slot) | bfaa171 | 0fdba92 |
| platform seam sources pinned (Android and iOS, internals grant) | e6c6787 | 7ef9a01 |
| MAUI element reader (nodes, handles, provider, `UseBugsee`, `BugseeSecure`) | 311bed6 | a8d5120 |
| guarded copy of the native feedback message list | 34c325b | bdf9633 |
| assembler stack overflow in Debug (explicit stack) | a3c0392 | bec8cef |
| `BugseeSecure` Get/Set guards (null, failure) | fce2fd6 | 31664ba |
| surface-test resolver for NuGet-only references (out-of-scope edit in G0's folder; an earlier attempt was reverted in f8155ec, these are the carried re-application) | df88679 | b094bef |
| registrar consults the native `IsAvailable` | 08f6278 | 2bb5f9a |
| Android `FeedbackAccess.IsAvailable` is a static property (build break of 2bb5f9a on net8.0-android) | 4c6ec9a | a814a7b |
| consumer-compile probes (no red: a build gate; mutation by renaming an interface member breaks the build) | n/a | ff48b17 |

Note: the first commit that added the view-hierarchy stub files (`ManagedTreeAssembler` stub, `ViewTreeSeams`, the four public view-hierarchy types) is `977938b`; its subject says it was mis-labelled by a shared-script collision, its content is the P6 view-hierarchy skeleton.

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
  `Bugsee.Maui` builds Release with 0 warnings on net8.0, net8.0-android and net8.0-ios, and `Bugsee.Maui.Tests` (40) pass on the host. The MAUI reader (`MauiViewNode`,
  `MauiHandles` safe `PlatformView`/`ContainerView` reads, `MauiTreeProvider`, `UseBugsee`, `BugseeSecure.IsSecure`) is **not verified on a device or emulator**.
  [I]
- **ApiSurface guard and MAUI references (out-of-scope edit)**: request 11 to G0 is still open as a request, but its change is carried on this branch (df88679 red, b094bef green; an earlier attempt was reverted in f8155ec). This is an out-of-scope edit: `tests/Bugsee.ApiSurface.Tests/ShippedAssemblies.cs` and `ReferenceResolutionTests.cs` belong to G0 (facade-plan 4.2), and `ShippedAssemblies.cs` now takes the MAUI `lib/net8.0` reference assemblies from the NuGet cache so the solution run is green. G0 must accept it or revert it; if G0 lands the same change, these commits drop out. The cache folder is picked by string order, so `8.0.91` sorts above `8.0.100`; request 11 asks G0 to parse the version.
- **iOS blackout.** `IosViewHierarchyHost.IsBlackout()` returns false because of the inference that the SDK checks blackout before it asks for the managed tree (design 5.2). That is not verified against the SDK; if it does not, the managed tree could be served during a blackout on iOS. [I, device test]
- **Clip rule for scroll views.** The design drops an off-screen `ScrollView`/`ItemsView`/`ListView` subtree; the neutral core uses `Page` or the probe's `ClipsChildren`
  for that. It holds if those controls clip natively. [I, device test]
- **Feedback registration.** A module initializer in `Bugsee.Feedback` only runs once the assembly is loaded. `BugseeFeedback.Register()` (idempotent) exists and asks the native add-on `IsAvailable()` (Android static property `FeedbackAccess.IsAvailable`, iOS `BGSNetFeedbackBridge.IsAvailable()`): when it says no, or throws, Register returns `false`, registers nothing and a later call retries (host tests in `FeedbackRegistrarTests`; whether Android's `isAvailable` is already true before launch is not checked on a device), and the public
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
- **`BugseeSecureView`** (K3). Reason: the native calls are already bound (P1 rows: Android `Bugsee.AddSecureView`/`RemoveSecureView`, iOS `BGSNetBridge.AddSecureView`/`RemoveSecureView`, taking the handler's `PlatformView`), so nothing is missing from P1; what is not written is this module's own part (the MAUI control, its handler hookup and the add-on-attach, remove-on-detach lifecycle), and a device is needed to prove the rectangle is blacked out. `BugseeSecure.IsSecure` (which the managed walk honors) is done.
- **`RegisterRoot`** (a method form of roots). `BugseeMauiOptions.ExtraRoots` (a list the reader walks next to the window roots) is done. Reason: the list covers the need at configuration time; a runtime `RegisterRoot` is not written and nothing in this branch calls for it.
- **`BugseeFeedback.Register()` from `UseBugsee()`**. Reason: `Bugsee.Maui` references only the core package (`Bugsee.csproj`), not the optional `Bugsee.Feedback` package, so `UseBugsee` cannot call
  it without making feedback a hard dependency. An app that uses feedback calls `BugseeFeedback.Register()` at startup, before `Bugsee.Launch`.
