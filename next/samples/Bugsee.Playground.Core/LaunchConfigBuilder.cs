using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>Turns the saved config into the facade's launch options for one platform.</summary>
public static class LaunchConfigBuilder
{
    public static BugseeLaunchOptions Build(SavedConfig config, PlaygroundPlatform platform) => throw new NotImplementedException();

    /// <summary>Types an advanced option's text: bool, int, long, double, else the trimmed string; blank gives null.</summary>
    public static object? ParseOptionValue(string text) => throw new NotImplementedException();
}
