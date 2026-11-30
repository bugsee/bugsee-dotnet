# Public facade: design rules and how to add to it

Owner: the foundation gate (G0). Read this before you add a public member. Everything here is enforced by a test, so
"I did not know" ends at the first red build. The plan this implements is `facade-plan.md` (sections 3, 4 and 5).

## Namespaces

- Every public type is in `namespace BugseePlugin` (continuity with the previous SDK: `using BugseePlugin; Bugsee.Launch(...)`).
  The only other public namespaces are `BugseePlugin.Maui` (package `Bugsee.Maui`) and `BugseePlugin.Extensions.Logging`
  (package `Bugsee.Extensions.Logging`), plus `BugseePlugin.Platforms` for platform-only statics (native view APIs, plan K4).
- Internals live in `BugseePlugin.Internal.*` (wrapper layer: `Channel`, `Lifecycle`, `Reports`, ...; facade: `Internal.Facade.<Area>`)
  and platform code in `BugseePlugin.Platforms.Droid` / `BugseePlugin.Platforms.Ios`.
- **No type in any shipped assembly may sit in a namespace whose first segment is `Bugsee`.** One such namespace, even holding only
  internal types, wins C# name lookup over the customer's `Bugsee` and breaks `using BugseePlugin; Bugsee.Launch(...)` with CS0234.
  `NamespaceRulesTests` checks every package and the bindings on every target framework; `tests/Bugsee.Consumer.Compile` proves the line compiles.
- A public type must not live under an `Internal` namespace (`PublicSurfaceTests`). `NativePlatform` and `ReportPath` were public by
  accident and are now internal; tests that need them as theory parameters take `object` and cast (a public test method cannot name an internal type).
- The Android resource designer (a public class `Resource`) is switched off in `Directory.Build.props` (`AndroidGenerateResourceDesigner=false`).

## Entry points

- `public static partial class Bugsee` and `public partial interface IBugsee` (instance form for DI and mocking) are split by area. A module adds
  `Public/Bugsee.<Area>.cs` and `Public/IBugsee.<Area>.cs`; nobody edits `Public/Bugsee.cs` or `Public/IBugsee.cs` (G0 owns them).
- `internal sealed partial class BugseeInstance` (in `BugseePlugin.Internal.Facade.Core`) implements `IBugsee`; every member just forwards to the
  static, so the two forms cannot drift. Put the forwarding member in the same `IBugsee.<Area>.cs` file that declares the interface member. That file has
  two namespace blocks, `namespace BugseePlugin { partial interface IBugsee ... }` and `namespace BugseePlugin.Internal.Facade.Core { partial class BugseeInstance ... }`.
- G0 already provides `IsSupported` and `GetInstance`; P2 must not add them again. The two static-only members that have no instance counterpart are
  `GetInstance` and `Instance`; the mirror test (`IBugseeMirrorsTheStaticBugseeOnEveryTargetFramework`) allows exactly those.
- Every public member has an XML doc comment (`PublicDocumentationTests`; the build keeps CS1591 off, the test is the gate), including a
  "Without a native SDK" remark (see below).

## Never throw: the guard

Every public member body runs inside `Guard` (`Internal/Facade/Core/Guard.cs`):

```csharp
public static bool IsSupported => Guard.Run(() => FacadeRuntime.Current.IsSupported, false);
public static Task<bool> WaitUntilLaunchedAsync(...) => Guard.RunAsync(() => ..., false);
```

- `Guard.Run` / `Guard.RunAsync`: any exception becomes the fallback plus one debug-only warning naming the member and the exception CLASS
  (through `SafeError`), never a message or a value. Async variants never return a faulted or canceled task and use `ConfigureAwait(false)`.
- `Guard.InvalidArgument("paramName")`: warns with the parameter NAME only and returns `false`. Do not throw `ArgumentNullException` either.
- `Guard.Callback(() => userCode(), failClosed)`: for callbacks the APP supplied (filters, handlers, providers). If they throw, the caller gets
  `failClosed` (drop the event, complete the report) and one warning.
- Warnings go through `FacadeDiagnostics` to an attached debugger only (a shipped app is silent). Tests use `FacadeDiagnostics.Capture()`; the capture is per
  async flow, so parallel tests do not interfere.
- Privacy: no value, native message or exception message in a warning, log or exception. `RawMessageScannerTests` scans `src/Bugsee` and the add-on packages.
- Never post work whose order matters (`Task.Run`, `SynchronizationContext.Post`, main-thread posts): calls are direct and synchronous. Rule S3 below.

## Plain net8.0

`IsSupported == false` there (no native SDK). The documented behavior of a member without a native SDK (plan rule 9):
`LaunchAsync` returns `LaunchResult.Unsupported`; `Status` stays `NotLaunched`; attributes and the user identifier are kept in memory so code and
tests read back what they set; events, traces, logs, breadcrumbs, notify, exceptions and reports are dropped and return `false`/`null`; filters and handlers
are stored and never invoked; `GetHttpMessageHandler` returns a pass-through handler.

- A member that has nothing to forward to calls `FacadeRuntime.Current.NoteDropped(nameof(Member))` once: one debug warning per process, silent where a native SDK exists.
- Each member's XML doc ends with a "Without a native SDK" remark (`<remarks>Without a native SDK: ...</remarks>`).
- `FacadeSweepTests` invokes every public member of `Bugsee` and `IBugsee` with nulls and defaults on the neutral platform and over a native seam that
  throws on every read; no exception may escape, no task may fault, and every member must have been invoked (so a new member is swept automatically).

## Seams

Managed logic talks to native through one small internal interface per area, so it is built and unit-tested before the bindings exist.

Files, per area `<Area>` (all names are conventions the tests and reviews rely on):

| File | Content |
|---|---|
| `Internal/Facade/<Area>/INative<Area>.cs` | the seam: only what the area needs from native, in managed types |
| `Internal/Facade/<Area>/Neutral<Area>.cs` | the plain-net8.0 implementation (documented neutral behavior) |
| `Internal/Facade/Core/FacadeRuntime.<Area>.cs` | partial of the composition root: the seam property and its factory hook |
| `Platforms/Android/Facade/<Area>/FacadeRuntime.<Area>.Android.cs`, `.../iOS/.../FacadeRuntime.<Area>.iOS.cs` | implements the factory hook, thin: conversions only |
| `tests/Bugsee.Tests/Facade/<Area>/Fake<Area>.cs` | recording fake that can throw or never answer |

The worked example is the one G0 ships, `INativeCore` (`Internal/Facade/Core/INativeCore.cs`):

```csharp
// Internal/Facade/Core/FacadeRuntime.<Area>.cs (what a module writes; FacadeRuntime.cs shows the Core version)
internal sealed partial class FacadeRuntime
{
    private INative<Area>? _<area>;

    public INative<Area> <Area> => _<area> ??= CreateOrNeutral();

    private INative<Area> CreateOrNeutral()
    {
        INative<Area>? native = null;
        Create<Area>Native(ref native);            // implemented on Android and iOS only
        return native ?? Neutral<Area>.Instance;   // plain net8.0: no implementation compiled in, the call vanishes
    }

    partial void Create<Area>Native(ref INative<Area>? native);

    internal FacadeRuntime Use<Area>(INative<Area> fake) { _<area> = fake; return this; }   // for tests
}

// Platforms/Android/Facade/<Area>/FacadeRuntime.<Area>.Android.cs
internal sealed partial class FacadeRuntime
{
    partial void Create<Area>Native(ref INative<Area>? native) => native = new Android<Area>();
}
```

In a test: `using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Android)).Use<Area>(fake))) { ... }`. The override is per async flow,
so tests stay parallel. `FakeNativeCore` (`tests/Bugsee.Tests/Facade/Core`) is the model fake. The public member only calls
`FacadeRuntime.Current.<Area>`; it never touches a binding type.

Platform code stays thin (conversions only); logic lives under `Internal/**` where the host tests reach it. The `Platforms/Android/**` and `Platforms/iOS/**`
folders compile only for their own target framework (`Bugsee.csproj`), so you never edit the csproj.

## Shared types

`Public/Common` holds the types more than one area needs: `BugseeLogLevel` (Invalid=0, Error..Verbose=5), `BugseeSeverityLevel` (Low=1..Blocker=5, the
native values, they agree on both platforms), `BugseeIssueType` (Bug=1, Error=2, Crash=3, byte) and `BugseeColor` (an ARGB value struct; `ToHex` is `#AARRGGBB`).
Names and values are those of the previous SDK; the underlying type of the two level enums is now `int` (it was `ulong` for the iOS native width). Values cross to native
by value, never by position; `CommonTypesTests` pins them against `NativeEnumTable`. A new shared type is a request to G0.

**Name clash on iOS:** the iOS bindings declare internal enums with the same names (`BugseeLogLevel`, `BugseeSeverityLevel`). In platform code inside
`BugseePlugin.*` the public type wins, so qualify the binding enum as `Bindings.iOS.BugseeLogLevel`.

## Public API files

`Microsoft.CodeAnalysis.PublicApiAnalyzers` runs in `Bugsee`, `Bugsee.Maui`, `Bugsee.Feedback` and `Bugsee.Extensions.Logging`, per target framework:
`src/<pkg>/PublicAPI/<tfm>/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` (first line `#nullable enable`). An undeclared public member is RS0016 and a
removed one RS0017, and warnings are errors, so the build fails. Add lines to `Unshipped.txt` only, sorted ordinally, no duplicates (so concurrent additions merge
line by line; on a conflict regenerate, never hand-merge removals). To generate:

```
source scripts/env.sh
dotnet format analyzers src/Bugsee/Bugsee.csproj --diagnostics RS0016 --severity info --no-restore
```

That fixes the first target framework only; copy the lines to the other `PublicAPI/<tfm>` files when the surface is identical (it must be, except
`BugseePlugin.Platforms`, see parity below) and edit by hand for platform-only API. It creates a `Debug` build folder: delete `src/*/obj/Debug` and
`src/*/bin/Debug` afterwards (the Android binding tests pick the newest `api.xml.fixed` they find). Shipping a release moves lines from Unshipped to Shipped.

## Guards

All in `tests/Bugsee.ApiSurface.Tests` (reflection over the BUILT dlls with MetadataLoadContext, so the android and ios builds are checked on a plain host)
unless noted. Each rule has fixture tests that prove it can fail.

| Guard | Rule |
|---|---|
| `NamespaceRulesTests`, `PackageShellTests` | no top-level `Bugsee` namespace in any package or binding, every TFM |
| `PublicSurfaceTests` | public types only in the package's allowed namespaces, none under `Internal` |
| `PublicApiFilesTests` | analyzer wiring and file hygiene per package and TFM |
| `PublicDocumentationTests` | every public type and member has XML docs |
| `DesignRuleTests` (reflection) | nullability annotations on every public signature (no oblivious code); a member returning `Task`/`ValueTask` ends in `Async`, except the old names `Stop`, `DeleteCollectedDataOnDevice`, `LogException`, `LogUnhandledException`; no `async void`; `[Obsolete]` has a message and `error: false`; `IBugsee` mirrors `Bugsee`; identical public surface on every TFM outside `BugseePlugin.Platforms` |
| `DesignRuleTests` (source), over `Public/**`, `Internal/Facade/**`, `Platforms/*/Facade/**`, the add-on packages | **S1** no `.Result`, `.Wait(`, `GetAwaiter().GetResult()`; **S2** no `async void` (whole library); **S3** never post work (`Task.Run`, `StartNew`, `QueueUserWorkItem`, `BeginInvokeOnMainThread`, context `Post/Send`); a deliberate, order-independent exception is marked `posts-ok` on that line; **S4** every `await` has `.ConfigureAwait(false)`; **S5** a `throw` in `Public/**` needs an `<exception>` doc in the file (public members never throw) |
| `FacadeSweepTests` (`tests/Bugsee.Tests`) | the neutral and throwing-native sweeps described above |
| `RawMessageScannerTests` (`tests/Bugsee.Tests`) | no exception message or value reaches a throw, log or string |
| `DocsTests` | this document and the README stay in step with the guards |

Run: `dotnet test tests/Bugsee.ApiSurface.Tests` (builds net8.0, net8.0-android and net8.0-ios of every package first) and `dotnet test tests/Bugsee.Tests`.

## Consumer compile

`tests/Bugsee.Consumer.Compile` is a customer-shaped project (its own namespace, one `using BugseePlugin;`) that must build for all three target frameworks with only
`CS0618` (a call to an obsolete member) allowed. It is in the default solution build. Each module adds its old-style call sites as **new files**
`Probe.<Area>.cs` in that folder (the csproj globs them), for example the old `Bugsee.Launch(...)`, `Bugsee.Email = ...`, `Bugsee.SetLogFilter(...)`,
`Bugsee.Appearance.Report.TextColor = ...`. That is the gate that keeps naming continuity.

## Projects and the solution

G0 created every project and listed it in `Bugsee.Next.sln`; no later module edits the solution, `Directory.Build.props` or `src/Bugsee/Bugsee.csproj`
(need something? ask G0 for a small follow-up).

| Project | Target frameworks | Owner |
|---|---|---|
| `src/Bugsee.Maui` | net8.0, net8.0-android, net8.0-ios | P6 |
| `src/Bugsee.Feedback` | net8.0, net8.0-android, net8.0-ios | P6 |
| `src/Bugsee.Extensions.Logging` | net8.0 | P4 |
| `samples/Bugsee.Sample.Maui` | net8.0-android, net8.0-ios | P6, used by V |
| `tests/Bugsee.ApiSurface.Tests`, `tests/Bugsee.Consumer.Compile` | host / all three | G0 |
| `tests/Bugsee.Maui.Tests`, `tests/Bugsee.Extensions.Logging.Tests` | net8.0 | P6 / P4 |

The shells carry an internal `PackageMarker` (delete it with the first real type), `InternalsVisibleTo` for their test project, the public API files and a
reference to `src/Bugsee`. They are not packable yet. **The sample is in the solution with its Build step disabled** (a real MAUI app needs the
`maui-android`/`maui-ios` workloads, which the default runner lacks): build it explicitly with `dotnet build samples/Bugsee.Sample.Maui`. The MAUI-specific part
of `Bugsee.Maui` must also stay out of the default CI build until those workloads are installed (the owner decides how: a condition in that csproj).

## Notes for the bindings module

G0 renamed the binding namespaces because the bindings ship inside the Bugsee package (the probe in plan 1.2); P1 owns the files from here on.

- iOS binding: `namespace BugseePlugin.Bindings.iOS` (was `Bugsee.iOS.Bindings`), emitted by `scripts/extract-surface.py` and used by the hand-written files.
  Android binding: `RootNamespace` is `BugseePlugin.Bindings.Android`; the generated Java namespaces (`Com.Bugsee.*`) are unaffected. Assembly and project names are unchanged.
- Their test projects use `BugseePlugin.Bindings.iOS.Tests` / `BugseePlugin.Bindings.Android.Tests`.
- Do not introduce a namespace beginning with `Bugsee` in a binding (the guard fails). Keep new binding enums out of the names of public shared types,
  or accept the qualification rule above.
- `AndroidGenerateResourceDesigner=false` applies to all android projects.
