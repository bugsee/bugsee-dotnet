using Bugsee.Playground.Core;
using BugseePlugin;

namespace BugseePlayground.Session;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>The launch-flow calls of <see cref="LaunchCoordinator"/> over the public static facade.</summary>
public sealed class BugseeRuntime : IBugseeRuntime
{
    public bool IsLaunched => Bugsee.IsLaunched;

    public Task<LaunchResult> LaunchAsync(string token, BugseeLaunchOptions options) => Bugsee.LaunchAsync(token, options);

    public Task StopAsync() => Bugsee.Stop();
}
