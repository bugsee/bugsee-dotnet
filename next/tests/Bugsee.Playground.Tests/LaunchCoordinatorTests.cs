using BugseePlugin;
using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class LaunchCoordinatorTests
{
    private const string T = "00000000-0000-4000-8000-000000000001";

    private sealed class FakeRuntime : IBugseeRuntime
    {
        public bool IsLaunched { get; set; }
        public LaunchResult Result { get; set; } = LaunchResult.Launched;
        public Exception? Throw { get; set; }
        public List<string> Calls { get; } = new();
        public BugseeLaunchOptions? Options { get; private set; }

        public Task<LaunchResult> LaunchAsync(string token, BugseeLaunchOptions options)
        {
            Calls.Add("launch:" + token);
            Options = options;
            if (Throw != null)
            {
                throw Throw;
            }
            return Task.FromResult(Result);
        }

        public Task StopAsync()
        {
            Calls.Add("stop");
            IsLaunched = false;
            return Task.CompletedTask;
        }
    }

    private static (LaunchCoordinator c, FakeRuntime rt, InMemoryConfigStore store) Make(PlaygroundPlatform p = PlaygroundPlatform.Android)
    {
        var rt = new FakeRuntime();
        var store = new InMemoryConfigStore();
        return (new LaunchCoordinator(rt, store, p), rt, store);
    }

    private static SavedConfig Config() => new() { AndroidToken = T, IosToken = T };

    [Fact]
    public async Task A_successful_launch_calls_the_runtime_saves_the_config_and_marks_it_launched_once()
    {
        var (c, rt, store) = Make();
        var o = await c.LaunchAsync(Config());
        Assert.True(o.Success);
        Assert.Equal(LaunchResult.Launched, o.Result);
        Assert.Equal(new[] { "launch:" + T }, rt.Calls);
        Assert.IsType<AndroidLaunchOptions>(rt.Options);
        Assert.True((await store.LoadAsync()).EverLaunched);
    }

    [Fact]
    public async Task Ios_builds_ios_options()
    {
        var (c, rt, _) = Make(PlaygroundPlatform.Ios);
        await c.LaunchAsync(Config());
        Assert.IsType<IOSLaunchOptions>(rt.Options);
    }

    [Fact]
    public async Task A_running_bugsee_is_stopped_first_so_a_changed_token_takes_effect()
    {
        var (c, rt, _) = Make();
        rt.IsLaunched = true;
        await c.LaunchAsync(Config());
        Assert.Equal(new[] { "stop", "launch:" + T }, rt.Calls);
    }

    [Fact]
    public async Task A_deferred_launch_counts_as_launched()
    {
        var (c, rt, store) = Make();
        rt.Result = LaunchResult.Deferred;
        Assert.True((await c.LaunchAsync(Config())).Success);
        Assert.True((await store.LoadAsync()).EverLaunched);
    }

    [Theory]
    [InlineData(LaunchResult.Refused)]
    [InlineData(LaunchResult.InvalidToken)]
    [InlineData(LaunchResult.Unsupported)]
    [InlineData(LaunchResult.StopInProgress)]
    public async Task A_refused_launch_fails_with_the_result_name_but_still_saves_the_typed_config(LaunchResult result)
    {
        var (c, rt, store) = Make();
        rt.Result = result;
        var o = await c.LaunchAsync(Config());
        Assert.False(o.Success);
        Assert.Equal(result, o.Result);
        Assert.Contains(result.ToString(), o.Message);
        var saved = await store.LoadAsync();
        Assert.False(saved.EverLaunched);
        Assert.Equal(T, saved.AndroidToken);
    }

    [Fact]
    public async Task An_invalid_token_or_endpoint_never_reaches_the_runtime()
    {
        var (c, rt, _) = Make();
        var bad = new SavedConfig { AndroidToken = "nope" };
        var o = await c.LaunchAsync(bad);
        Assert.False(o.Success);
        Assert.Null(o.Result);
        var badEndpoint = Config();
        badEndpoint.Endpoint = "ftp://x";
        Assert.False((await c.LaunchAsync(badEndpoint)).Success);
        Assert.Empty(rt.Calls);
    }

    [Fact]
    public async Task An_exception_from_the_runtime_is_reported_not_thrown()
    {
        var (c, rt, _) = Make();
        rt.Throw = new InvalidOperationException("boom");
        var o = await c.LaunchAsync(Config());
        Assert.False(o.Success);
        Assert.Contains("InvalidOperationException", o.Message);
        Assert.Contains("boom", o.Message);
    }

    [Fact]
    public async Task Stop_delegates_to_the_runtime()
    {
        var (c, rt, _) = Make();
        await c.StopAsync();
        Assert.Equal(new[] { "stop" }, rt.Calls);
    }
}
