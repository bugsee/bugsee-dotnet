using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>The three facade calls the launch flow needs, so the flow is testable without a device. The app implements it over the static <c>Bugsee</c> class.</summary>
public interface IBugseeRuntime
{
    bool IsLaunched { get; }

    Task<LaunchResult> LaunchAsync(string token, BugseeLaunchOptions options);

    Task StopAsync();
}

public sealed record LaunchOutcome(bool Success, LaunchResult? Result, string Message);

/// <summary>Setup's Launch button: validate, save, build options, stop a running Bugsee, launch, remember that a launch happened.</summary>
public sealed class LaunchCoordinator
{
    private readonly IBugseeRuntime _runtime;
    private readonly IConfigStore _store;
    private readonly PlaygroundPlatform _platform;

    public LaunchCoordinator(IBugseeRuntime runtime, IConfigStore store, PlaygroundPlatform platform)
    {
        _runtime = runtime;
        _store = store;
        _platform = platform;
    }

    public async Task<LaunchOutcome> LaunchAsync(SavedConfig config)
    {
        var token = config.TokenFor(_platform);
        if (!AppToken.IsValid(token))
        {
            return new LaunchOutcome(false, null, "Enter a valid app token (a UUID).");
        }
        token = AppToken.Normalize(token);
        BugseeLaunchOptions options;
        try
        {
            options = LaunchConfigBuilder.Build(config, _platform);
        }
        catch (ArgumentException e)
        {
            return new LaunchOutcome(false, null, e.Message);
        }

        try
        {
            await _store.SaveAsync(config);
            if (_runtime.IsLaunched)
            {
                await _runtime.StopAsync();
            }
            var result = await _runtime.LaunchAsync(token, options);
            if (result is LaunchResult.Launched or LaunchResult.Deferred)
            {
                config.EverLaunched = true;
                await _store.SaveAsync(config);
                return new LaunchOutcome(true, result, result == LaunchResult.Launched ? "Launched." : "Launch accepted; capture starts when the app is in the foreground (Deferred).");
            }
            return new LaunchOutcome(false, result, $"Launch returned {result}.");
        }
        catch (Exception e)
        {
            return new LaunchOutcome(false, null, $"{e.GetType().Name}: {e.Message}");
        }
    }

    public Task StopAsync() => _runtime.StopAsync();
}
