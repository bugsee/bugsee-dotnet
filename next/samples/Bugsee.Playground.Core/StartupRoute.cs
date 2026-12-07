namespace Bugsee.Playground.Core;

public enum StartupRoute
{
    /// <summary>Show Setup: nothing was launched yet, or there is no token to auto-launch with.</summary>
    Setup,

    /// <summary>Show the tab bar.</summary>
    Tabs,

    /// <summary>Launch from the saved config before the first page, then show the tab bar.</summary>
    AutoLaunchThenTabs,
}

public static class StartupRouteDecider
{
    /// <summary>Setup until a launch succeeded once; afterwards the tabs, launching first when the auto-launch switch is on and this platform has a token.</summary>
    public static StartupRoute Decide(SavedConfig config, PlaygroundPlatform platform)
    {
        if (!config.EverLaunched)
        {
            return StartupRoute.Setup;
        }
        if (!config.AutoLaunchNextStart)
        {
            return StartupRoute.Tabs;
        }
        return AppToken.IsValid(config.TokenFor(platform)) ? StartupRoute.AutoLaunchThenTabs : StartupRoute.Setup;
    }
}
