using System;
using System.Threading.Tasks;
using BugseePlugin.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace SampleApp;

public class App : Application
{
    public App()
    {
        MainPage = new MainPage();
    }
}

/// <summary>Code-only page: a status label, a BugseeSecure entry inside a scroll view, a button per scenario. The scenario from the launch config starts on appearing.</summary>
public class MainPage : ContentPage
{
    private readonly Label _status = new Label { Text = "idle", AutomationId = "status" };
    private bool _started;

    public MainPage()
    {
        var secure = new Entry { Placeholder = "secure entry", Text = "SECRET-TEXT-123", IsPassword = false, AutomationId = "secure-entry", BackgroundColor = Color.FromArgb("#FF00FF") };
        BugseeSecure.SetIsSecure(secure, true);
#if IOS
        // BugseeSecure.IsSecure only marks the managed tree (K3 BugseeSecureView is deferred): the native pixel mask needs the bound native call.
        secure.HandlerChanged += (s, _) =>
        {
            if (((Entry)s!).Handler?.PlatformView is UIKit.UIView v)
                System.Diagnostics.Debug.WriteLine("AddSecureView returned " + BugseePlugin.Platforms.BugseeSecureViews.AddSecureView(v));
        };
#endif
        var stack = new VerticalStackLayout { Padding = 16, Spacing = 8 };
        stack.Add(_status);
        stack.Add(secure);
        foreach (var name in Scenarios.Names)
        {
            var n = name;
            var b = new Button { Text = n, AutomationId = "run-" + n };
            b.Clicked += async (_, _) => await Start(new LaunchConfigClone(n).Config);
            stack.Add(b);
        }
        Content = new ScrollView { Content = stack };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var cfg = LaunchConfig.Current;
        if (!_started && cfg.Scenario != null)
        {
            _started = true;
            _ = Start(cfg);
        }
    }

    private async Task Start(LaunchConfig cfg)
    {
        _status.Text = "running " + cfg.Scenario;
        await Task.Run(() => Scenarios.Run(cfg));
        _status.Text = "done " + cfg.Scenario;
    }

    private sealed class LaunchConfigClone
    {
        public LaunchConfig Config { get; }

        public LaunchConfigClone(string scenario) =>
            Config = LaunchConfig.FromPairs(new[]
            {
                new System.Collections.Generic.KeyValuePair<string, string?>("scenario", scenario),
                new System.Collections.Generic.KeyValuePair<string, string?>("endpoint", LaunchConfig.Current.Endpoint),
            });
    }
}
