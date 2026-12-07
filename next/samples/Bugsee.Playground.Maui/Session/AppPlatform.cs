using Bugsee.Playground.Core;

namespace BugseePlayground.Session;

/// <summary>The Playground's platform enum for the device the app runs on.</summary>
public static class AppPlatform
{
    public static PlaygroundPlatform Current => DeviceInfo.Platform == DevicePlatform.iOS ? PlaygroundPlatform.Ios : PlaygroundPlatform.Android;

    public static string Name => Current == PlaygroundPlatform.Ios ? "iOS" : "Android";
}
