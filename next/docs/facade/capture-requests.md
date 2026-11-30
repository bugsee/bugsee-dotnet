# Requests from module P4 (capture) to other owners

Nothing here was changed by P4; each item is a file P4 does not own.

## To G0 (foundation, `tests/Bugsee.ApiSurface.Tests/**`, `tests/Bugsee.Tests/Safety/RawMessageScanner*`, `README.md`, shared csproj)

1. **Public delegates cannot pass `PublicDocumentationTests` or the nullability rule.** The compiler-generated `#ctor`, `Invoke`, `BeginInvoke`, `EndInvoke` of a delegate cannot carry XML docs and have no nullable
   annotations, so any public delegate fails 8 of 139 tests (observed: `Failed!  - Failed: 8, Passed: 131, Total: 139`). Please make both guards skip members of delegate types (and check the delegate type itself and its
   `Invoke` parameters instead). P4 then restores `BugseeLogEventFilterHandler`, `BugseeLogEventFilterDecisionHandler`, `BugseeNetworkEventFilterHandler`, `BugseeNetworkEventFilterDecisionHandler`
   (old SDK names; today the members take `Action<...>` shapes, call sites with lambdas are identical).
2. **`RawMessageScanner` rule R1 forbids a non-exception member named `Message`.** The previous SDK's `IBugseeLogEvent.Message` (and P3's planned `BugseeBreadcrumb.Message`) therefore cannot keep their name. Suggest: R1 ignores
   a property declaration and member accesses on non-exception receivers it can resolve by declaration (the scanner already tracks exception variables by declared type), or allows a marked line. P4 then adds `Message` back as the
   documented name of `IBugseeLogEvent.Text` (alias).
3. **`InternalsVisibleTo` for the add-on packages.** `Bugsee.csproj` exposes internals only to `Bugsee.Tests`. P4 worked around it with a public `Bugsee.AddLogEntry` that the logging package calls through `IBugsee`. If G0 prefers the
   plan's direct channel access, add `<InternalsVisibleTo Include="Bugsee.Extensions.Logging" />` and P4 will switch the provider to the internal engine.
4. **`ShippedAssembly` resolver** (`ShippedAssemblies.cs`): it only searches the runtime directory and the dll's own folder, so a package with NuGet dependencies fails to load until its csproj copies them locally. P4 set
   `CopyLocalLockFileAssemblies=true` in `src/Bugsee.Extensions.Logging/Bugsee.Extensions.Logging.csproj` (its own file). `Bugsee.Maui` and `Bugsee.Feedback` will need the same unless the resolver also searches the NuGet cache.
5. **README decisions table** lines proposed by P4: "Capture: user filters are native and composite with the echo drop; wrapper filters run before submit; channel submit always requiresFiltering; HttpClient capture is opt-in
   and never reads a stream of unknown length"; "ILogger appends the exception type only".

## To P2 (lifecycle, hosts, adapters)

1. `src/Bugsee/Platforms/iOS/BindingChannelNative.cs` line 40: qualify the binding type (`BugseePlugin.Bindings.iOS.BugseeNetworkEvent.Create(...)`) so the public name from the plan, `BugseeNetworkEvent`, can be used by the facade again.
   P4 renamed its public class to `BugseeNetworkEventInfo` to keep every TFM building (consumer compile and the solution build caught it).
2. Phase (b) will read `AndroidPlatformHost.ChannelHolder` and `IosAdapterCore.Channel` (both exist). Please keep them reachable from `Platforms/*/Facade/Capture` (an internal accessor on the host is enough), and expose the
   `MaxNetworkBodySize` launch option value (or a getter) for `INativeCapture.MaxNetworkBodyBytes`.

## To P3 (data, privacy, spans)

1. `BugseeBreadcrumb` (row C4) is needed by `SetBreadcrumbFilter(Func<BugseeBreadcrumb, BugseeBreadcrumb?>?)` (row D3). P4 has the managed side ready (`CaptureEngine.SetUserBreadcrumbFilter`, `AddBreadcrumb`, `FilterBridge<BreadcrumbRecord>`,
   native slot `INativeCapture.SetBreadcrumbFilter`). When `BugseeBreadcrumb` lands, the public member is a small P4 follow-up (or P3 adds the filter call in its own partial using `FacadeRuntime.Current.CaptureEngine`).
2. `Bugsee.Log` (row C3) is the app's own entry; P4's `AddLogEntry` is the captured-line variant and shares only `BugseeLogLevel` with it.

## Phase (b) additions

### To P2 (lifecycle, hosts, adapters)

3. `src/Bugsee/Internal/Adapters/Android/AndroidSpecs.cs`, `AndroidNetworkStages`: `TryResolve` does not know the managed stage name `Cancel` (the SDK's wire string is `abort`, member `RequestAborted`), so `HttpExchangeRecorder`'s `Cancel` event is rejected by the Android channel adapter and never reaches the SDK. Please accept `Cancel` as `abort`. P4's filter side already maps `abort` back to `Cancel` (`NativeCaptureNames.AndroidStage`).
4. `Platforms/iOS/Facade/Capture/IosCapture.cs` calls `IosPlatformHost.EnsureStarted()` from `Channel` (first use of capture starts the adapter, which is idempotent). If P2 prefers a non-starting accessor for the holder, expose one and P4 will switch.
5. `MaxNetworkBodySize`: P4 reads the SDK's own option container (`Bugsee.LaunchOptions` / `getLaunchOptions`) rather than a value kept by P2, so nothing is needed from P2 unless it wants a managed copy.

### To G0 (foundation)

6. `RawMessageScanner` R1 still forbids `.Message` on non-exception receivers. Phase (b) worked around it twice (JNI read of the Java `getMessage`, key-value coding on iOS, a property pattern `{ Message: var m }` on the managed `BreadcrumbRecord`). The exemption suggested in item 2 above would remove all three workarounds.

### To P1 (bindings)

7. The Java `NetworkEvent`/`LogEvent` setters are bound as methods (`SetUrl`, `SetMessage`, ...) but `Breadcrumb` binds `Category`, `Type` and `Message` as get/set properties; nothing is required, noted so a metadata change is not made without telling P4.

## To P1 (bindings), phase (a) text, now answered

The members it asked for are bound and used (see `capture.md`, "Phase (b)"). Still open: a native "protected" or source member on iOS log events (none exists), and the iOS network event's error dictionary keys.

## To P1 (bindings), original request

Phase (a) asked for the filter setters and the event write-back members on both platforms, `defaultNetworkSanitizer` on iOS, and a native "protected" or source member on the log events. All but the last were delivered and are used; there is no such member on iOS and on Android the source is used instead.
