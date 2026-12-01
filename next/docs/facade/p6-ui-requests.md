# Requests from module P6 (UI, MAUI, feedback, vh) to other modules

Except items 4 and 11 (P6 added `FacadeRuntime.<Area>.cs` files in a G0-listed folder, and made the carried resolver change df88679/b094bef in `tests/Bugsee.ApiSurface.Tests`; both are recorded there as out-of-scope edits), nothing below was changed by P6; each other item is something P6 needs in a file it does not own.

## G0 (foundation: `Bugsee.csproj`, `tests/Bugsee.ApiSurface.Tests`, README)

1. **`InternalsVisibleTo` for `Bugsee.Feedback`** in `src/Bugsee/Bugsee.csproj` (`<InternalsVisibleTo Include="Bugsee.Feedback" />`). The package registers its native extension with the internal
   `IFeedbackExtension` / `FeedbackHub` (`Internal/Facade/Feedback`), and needs it to raise the public `BugseeFeedback.MessageSent` event. Optional for `Bugsee.Maui`: the walk is installed through the
   public `Bugsee.SetViewHierarchyProvider`, so the MAUI package needs no internals for it.
2. **Delegate exemption in the guards.** `PublicDocumentationTests` and `DesignRuleTests` (nullability) fail for any public delegate because its compiler-generated members (`.ctor`, `Invoke`,
   `BeginInvoke`, `EndInvoke`) have no XML docs and are nullable-oblivious. P2 (`BugseeLifecycleEventHandler`), P4 (filter handlers) and P5 (report handlers) will hit the same. Please exempt
   compiler-generated delegate members. Once done, P6 changes `SetNewFeedbackMessagesHandler(Action<string[]>?)` back to the old name `BugseeNewFeedbackMessagesHandler` (a one-line change plus the public API lines).
3. **README decisions table**, proposed lines: "Appearance writes for a name the platform lacks are a no-op with one debug warning (not a throw)"; "The managed view tree is answered synchronously on the main thread inside
   `requestData`, through the public `IBugseeViewHierarchyProvider`"; "`Bugsee.Feedback` registers an `IFeedbackExtension` and a feedback value set earlier is applied on registration".
4. **Per-area `FacadeRuntime.<Area>.cs` files.** P6 added `FacadeRuntime.{ViewHierarchy,Appearance,Feedback}.cs` under `Internal/Facade/Core`, exactly as `docs/facade/design-rules.md` says a module should,
   although that folder is listed as G0's in plan 4.2. Please confirm this reading of the rule.

## P2 (lifecycle and options: `IosPlatformHost`, `IosAdapterCore`, `AndroidPlatformHost`)

5. **iOS view-hierarchy source slot.** `IosAdapterCore` builds `new IosDataRequestRouter()` (line 53) and `IosPlatformHost` has no counterpart of `AndroidPlatformHost.SetViewHierarchySource`.
   `IosDataRequestRouter` takes `Func<IViewHierarchySource?>`, and its default source reads `IosViewHierarchySlot`, which the facade fills (`IosViewHierarchy.SetManagedSource`). So the iOS wiring works with `IosAdapterCore` as it is
   and this request is **no longer needed**. A host-side `IosPlatformHost.SetViewHierarchySource` would only be a tidier form; P2 may decline it.
6. The Android router needs no change: it already hands the source a reply callback and accepts an inline reply.

## P1 (bindings)

7. The exact native members are in `p6-ui.md`, "What phase (b) needs from P1" (Android core, Android feedback AAR, Java `ViewProbe`, iOS core, iOS Swift feedback add-on).
8. `versions.json` / `Versions.props`: pins for the feedback artifacts if they are not pinned yet (Android `bugsee-android-feedback`, iOS `feedback-spm`), and for MAUI (see below).

## P3 (data, privacy)

9. K3 (`BugseeSecure`) will publish through P3's public secure-view API (`AddSecureView` of plan K4) and read rectangles through `SecureRegionRegistry` snapshots (the `ISecureRegions` adapter). Please keep
   `GetSnapshot(int display)` and the display ids of `IAndroidDisplayMetrics` available to `Platforms/*/Facade/ViewHierarchy`.

## V (integration, device verification)

10. The MAUI sample (`samples/Bugsee.Sample.Maui`) and the design's device assertions (overlay of managed and native nodes, no sentinel text, secure subtree, cost p50/p95) are phase (b); they need the
    `maui-android`/`maui-ios` workloads on the runner.

## G0 (ApiSurface guard)

11. **Open.** `tests/Bugsee.ApiSurface.Tests/ShippedAssemblies.cs` builds a `PathAssemblyResolver` from the framework reference assemblies only. `Bugsee.Maui` references `Microsoft.Maui.Controls`,
    so `RealPackagesObeyTheReflectionRules(Bugsee.Maui, *)` and `ThePublicSurfaceIsTheSameOnEveryTargetFrameworkOutsidePlatforms` throw FileNotFoundException. Please add the MAUI
    package assemblies (NuGet cache `microsoft.maui.*/lib/net8.0`; choose the cached version by parsed version, not by folder-name string order, where `8.0.91` would sort above `8.0.100`) to the resolver. **This is an out-of-scope edit, already made:** because the solution run needs it, P6 carries the change in this folder (`ShippedAssemblies.cs` and the new `ReferenceResolutionTests.cs`, commits df88679 red and b094bef green; an earlier attempt was reverted in f8155ec). G0 must accept it (then request 11 is done except the version parsing) or revert it.

## P1 (bindings), addendum

12. **Java `ViewProbe`** (batched probe, design 5.2): please add `com.bugsee.dotnet.wrapper.ViewProbe.probe(Object[] handles, int[] outInts, float[] outFloats)` to `Bugsee.Android.Bindings/Java`
    with its Metadata entry, as specified in `p6-ui.md` ("What phase (b) needs from P1"). P6 then replaces the per-read calls in `AndroidGeometryProbe` with one call; nothing else changes.
