using Bugsee.Playground.Core;
using BugseePlayground.Session;
using BugseePlayground.Ui;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>Status, lifecycle log, current launch options and the session controls: Launch, Relaunch, Stop, delete data, auto-launch.</summary>
public partial class HomePage : ContentPage
{
    private static readonly ActionDescriptor LaunchAction = new("home.launch-async", "Launch with saved config",
        "var r = await Bugsee.LaunchAsync(token, options)", "Result enum below; the status above goes Launching, then Launched. A running Bugsee is stopped first.");

    private static readonly ActionDescriptor RelaunchAction = new("home.relaunch-async", "Relaunch with edited options",
        "await Bugsee.RelaunchAsync(newOptions)  (via Setup)", "Setup opens; Launch there stops and launches again with the edited token, endpoint and options.");

    private static readonly ActionDescriptor StopAction = new("home.stop", "Stop", "await Bugsee.Stop()",
        "Status becomes Stopped. Later Event, Log and Trace calls are discarded until you launch again.", destructive: true);

    private static readonly ActionDescriptor ShowOptionsAction = new("home.get-launch-options", "Show effective launch options",
        "Bugsee.GetLaunchOptions()", "A dictionary of the option keys the native SDK runs with (empty when not launched).");

    private static readonly ActionDescriptor DeleteIntermediateAction = new("home.delete-data", "Delete collected data, including intermediate",
        "await Bugsee.DeleteCollectedDataOnDevice(true)", "-> true. Pending reports and rolling capture data on the device are removed; nothing queued uploads afterwards.",
        destructive: true, knownIssueId: "cocoa-195");

    private static readonly ActionDescriptor DeleteKeepAction = new("home.delete-data.keep", "Delete collected data, keep intermediate",
        "await Bugsee.DeleteCollectedDataOnDevice(false)", "-> true. Finished reports are removed; the rolling capture should stay.",
        destructive: true, knownIssueId: "android-250");

    private readonly SessionService _session;
    private bool _loading;

    public HomePage(SessionService session)
    {
        InitializeComponent();
        _session = session;

        SessionActions.Add(new ActionButton(LaunchAction, Result.Log).ReturnsAsync(async () =>
        {
            var outcome = await _session.LaunchAsync(_session.Config);
            return outcome.Result?.ToString() ?? outcome.Message;
        }));
        SessionActions.Add(new Button { Text = RelaunchAction.Label, AutomationId = RelaunchAction.Id }.OnClick(async () => await ((App)Application.Current!).ShowSetupAsync()));
        SessionActions.Add(Theme.Text(RelaunchAction.CallText, size: 12, mono: true));
        SessionActions.Add(Theme.Text(RelaunchAction.ExpectLine, size: 12, muted: true));
        SessionActions.Add(new ActionButton(StopAction, Result.Log).DoesAsync(() => _session.StopAsync()));
        SessionActions.Add(new ActionButton(ShowOptionsAction, Result.Log).Returns(() => Bugsee.GetLaunchOptions()));

        DeleteActions.Add(new ActionButton(DeleteIntermediateAction, Result.Log).ReturnsAsync(() => Bugsee.DeleteCollectedDataOnDevice(true)));
        DeleteActions.Add(new ActionButton(DeleteKeepAction, Result.Log).ReturnsAsync(() => Bugsee.DeleteCollectedDataOnDevice(false)));

        _session.Changed += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        _loading = true;
        StatusLabel.Text = $"Status: {_session.Status}   IsLaunched: {_session.IsLaunched}   Supported: {Bugsee.IsSupported}";
        var v = Bugsee.Version;
        VersionLabel.Text = $"{v.WrapperVersion} / native {v.NativeSdkVersion}" + (v.NativeSdkBuild != null ? $" ({v.NativeSdkBuild})" : string.Empty);
        OptionsLabel.Text = Describe(_session.Config);
        AutoLaunchRow.IsToggled = _session.Config.AutoLaunchNextStart;
        var lines = _session.Lifecycle.Entries.Select(e => $"{e.At:HH:mm:ss}  {e.Text}").ToList();
        LifecycleLabel.Text = lines.Count == 0 ? "Nothing yet." : string.Join("\n", lines);
        _loading = false;
    }

    private string Describe(SavedConfig c)
    {
        var o = c.Common;
        var token = TokenMismatch.Prefix(c.TokenFor(_session.Platform));
        return string.Join("\n", new[]
        {
            $"platform: {AppPlatform.Name}",
            $"token: {(token.Length == 0 ? "(none)" : token + "...")}",
            $"endpoint: {(c.Endpoint.Length == 0 ? "Bugsee cloud" : c.Endpoint)}",
            $"video={o.Video} network={o.Network} logs={o.Logs} breadcrumbs={o.Breadcrumbs}",
            $"crash={o.Crash} hang={o.Hang} wifiOnly={o.WifiOnly}",
            $"logLevel={o.LogLevel} duration={o.DurationSeconds?.ToString() ?? "default"} maxDataMb={o.MaxDataSizeMb?.ToString() ?? "default"}",
            $"custom options: {c.Advanced.Count}",
        });
    }

    private async void OnAutoLaunchToggled(object? sender, ToggledEventArgs e)
    {
        if (!_loading && e.Value != _session.Config.AutoLaunchNextStart)
        {
            await _session.SetAutoLaunchAsync(e.Value);
        }
    }

    private async void OnOpenShop(object? sender, EventArgs e)
    {
        try
        {
            await Shell.Current.GoToAsync("shop");
        }
        catch (Exception)
        {
            await DisplayAlert("Demo shop", "The demo shop is not part of this build yet.", "OK");
        }
    }
}

internal static class ButtonExtensions
{
    public static Button OnClick(this Button button, Func<Task> handler)
    {
        button.Clicked += async (_, _) => await handler();
        return button;
    }
}
