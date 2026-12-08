using Bugsee.Playground.Core;
using BugseePlayground.Session;

namespace BugseePlayground;

public partial class App : Application
{
    private readonly SessionService _session;
    private readonly IServiceProvider _services;

    public App(SessionService session, IServiceProvider services)
    {
        InitializeComponent();
        _session = session;
        _services = services;
        MainPage = new ContentPage { Content = new ActivityIndicator { IsRunning = true, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center } };
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        string? error = null;
        try
        {
            await _session.LoadAsync();
            var route = _session.DecideRoute();
            if (route == StartupRoute.AutoLaunchThenTabs)
            {
                var outcome = await _session.LaunchAsync(_session.Config);
                if (!outcome.Success)
                {
                    error = "Auto-launch failed: " + outcome.Message;
                    route = StartupRoute.Setup;
                }
            }
            if (route == StartupRoute.Setup)
            {
                await ShowSetupAsync(error);
                return;
            }
        }
        catch (Exception e)
        {
            error = $"Startup failed: {e.GetType().Name}: {e.Message}";
            await ShowSetupAsync(error);
            return;
        }
        ShowTabs();
    }

    // The default bar text is dark on the dark bar (the Shell title is white); give Setup the same white title.
    private static NavigationPage SetupNavigation(SetupPage page) => new(page) { BarTextColor = Colors.White };

    /// <summary>Replaces the window content with the tab bar.</summary>
    public void ShowTabs() => MainPage = new AppShell();

    /// <summary>
    /// Opens Setup. Before the first launch it is the root page and finishing it shows the tabs; from the tabs it is a modal page that closes after a launch.
    /// </summary>
    public async Task ShowSetupAsync(string? startupError = null)
    {
        var setup = _services.GetRequiredService<SetupPage>();
        setup.StartupError = startupError;
        if (MainPage is AppShell shell)
        {
            setup.Launched = async () => await shell.Navigation.PopModalAsync();
            await shell.Navigation.PushModalAsync(SetupNavigation(setup));
        }
        else
        {
            setup.Launched = () =>
            {
                ShowTabs();
                return Task.CompletedTask;
            };
            MainPage = SetupNavigation(setup);
        }
    }
}
