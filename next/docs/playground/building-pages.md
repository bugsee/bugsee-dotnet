# Building a Playground tab page

For the tabs Capture, Privacy, Errors, Reports, Data and Perf (`samples/Bugsee.Playground.Maui/Pages/<Tab>Page.xaml(.cs)`). Each is a placeholder with a
`TODO(playground-tab)` marker. One tab, one page file pair; do not edit the shared controls in `Ui/` or `Session/` (ask for a change instead).

## Page skeleton

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:ui="clr-namespace:BugseePlayground.Ui" x:Class="BugseePlayground.DataPage" Title="Data">
  <ScrollView>
    <VerticalStackLayout Style="{StaticResource PageStack}">
      <ui:NotLaunchedBanner />                       <!-- shows itself while Bugsee is not launched -->
      <ui:Section x:Name="UserSection" Title="User" Description="optional" />
      <ui:ResultLogView x:Name="Result" />           <!-- one per page, at the bottom -->
    </VerticalStackLayout>
  </ScrollView>
</ContentPage>
```

```csharp
using Bugsee.Playground.Core;
using BugseePlayground.Ui;

namespace BugseePlayground;

// The app namespace is not under "Bugsee", but Bugsee.Playground.Core puts a namespace named Bugsee in scope, which hides the BugseePlugin.Bugsee class.
// This alias, placed INSIDE the namespace (after the file-scoped namespace line), wins over it. Without it `Bugsee.Log(...)` does not compile.
using Bugsee = BugseePlugin.Bugsee;

public partial class DataPage : ContentPage
{
    private static readonly ActionDescriptor SetUser = new("data.user.set", "Set user", "Bugsee.SetUserIdentifier(\"jane@example.com\")",
        "The report shows user jane@example.com.");           // Expect text WITHOUT the "Expect:" prefix: the control adds it

    public DataPage()                                       // add SessionService (and others) as constructor parameters if needed: pages are DI-resolved
    {
        InitializeComponent();
        UserSection.Add(new ActionButton(SetUser, Result.Log).Does(() => Bugsee.SetUserIdentifier("jane@example.com")));
    }
}
```

Use the `Id` that `ApiCoverage.Entries` (Bugsee.Playground.Core) already assigns to the API, and add new ids there (`ApiCoverageTests` checks them). Keep the
call text identical to the code in the lambda: a reader should be able to copy it.

## The controls (`BugseePlayground.Ui`)

| Control | Use |
|---|---|
| `ActionButton(ActionDescriptor, ResultLog)` | A button with the label, the call in monospace, a gray `Expect:` line, and a known-issue badge when the descriptor has `knownIssueId`. Attach the call with one of `.Does(Action)` (log `-> ok`), `.Returns<T>(Func<T>)` (log `-> value`), `.DoesAsync(Func<Task>)`, `.ReturnsAsync<T>(Func<Task<T>>)`. An exception is logged as `!! Type: message`; it never escapes. While a call runs the button is disabled. |
| destructive actions | `new ActionDescriptor(..., destructive: true)`: the button asks for confirmation (label, call and Expect line), waits 300 ms after the tap (`ActionButton.DestructiveDelay`) so the tap is captured, then runs. Use it for crashes, hangs, aborts, `Stop`, `DeleteCollectedDataOnDevice`. Say "reopen the app to send the report" in the Expect line of crashes. |
| `ResultLogView` | Shows the page's `ResultLog` (`Result.Log`, newest first, 50 lines). Pass `Result.Log` to every `ActionButton`. Write your own lines with `Result.Log.Add(...)`. It marshals to the UI thread itself, so events from SDK threads are fine. |
| `Section` | A titled group. In XAML the children are the content; in code `section.Add(view)`. `Title`, `Description` (optional). |
| `ToggleRow` | `Text`, `Detail`, `IsToggled` (two-way bindable), `Toggled` event. For on/off options such as `CaptureConsole`. |
| `Banner` | `Text` (empty hides it), `Kind` (`Info`, `Warning`, `Error`), optional `ActionText` plus `ActionClicked`. |
| `NotLaunchedBanner` | The "Bugsee not launched" strip. Put it first on every page. |
| `KnownIssueBadge(KnownIssue)` | Normally added by `ActionButton`; use directly for a non-button. Hides itself on the other platform. |
| `Theme` | `Theme.Text(...)` makes a themed label (`mono: true` for monospace, `muted: true` for gray), `Theme.Card(view)` a rounded surface, `Theme.MonoFont`. All colours follow light and dark mode. |

Inputs for an action (a text to log, a number) are ordinary `Entry`/`Picker` controls in the section; read them inside the lambda, so the call text can show the
values or a placeholder.

## Session (`SessionService`, injected)

`session.Platform` (`PlaygroundPlatform.Ios` or `Android`), `session.Config` (the saved config), `session.Status` and `session.IsLaunched`, `session.Lifecycle`
(a `LifecycleLog`), and `session.Changed` (raised on the UI thread). Pages never call `LaunchAsync` themselves; Home and Setup do.
Call the facade (`Bugsee.X`, with the alias above) directly, never the native bindings.

## Rules

- Known issues: the id must exist in `KnownIssues` (`new ActionDescriptor(..., knownIssueId: "cocoa-196")`); a wrong id throws when the page is created.
- Native-only things (crash triggers, a main-thread hang) go in `Native/` as platform partials, called from the page.
- No real tokens, endpoints or device ids anywhere; use `https://bugsee.example.com` and `00000000-0000-4000-8000-000000000001`.
- Build: `source scripts/env.sh; dotnet build samples/Bugsee.Playground.Maui -f net8.0-android` (and `-f net8.0-ios`). A page that does not build breaks the other tabs.

## QR scanning (the dependency decision)

`ZXing.Net.Maui.Controls` is pinned to **0.4.0**: the newest stable release that targets net7/net8. 0.5.0 and later target net9 and net10 only (their
packages carry `Microsoft.Maui.Controls` 9.0.40 or 10.0.0), which cannot be used with the `Microsoft.Maui.Controls` 8.0.100 floor of this repository. The
package is old (2023) and effectively unmaintained for .NET 8, so scanning sits behind `IQrScanner` (`Scanning/`); replacing the implementation (native
`AVCaptureMetadataOutput` and ML Kit, or a newer ZXing once the floor moves) touches one class and no page.
