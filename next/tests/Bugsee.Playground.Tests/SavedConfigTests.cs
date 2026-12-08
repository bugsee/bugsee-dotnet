using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class SavedConfigTests
{
    private const string Ios = "00000000-0000-4000-8000-000000000001";
    private const string Android = "00000000-0000-4000-8000-000000000002";

    private static SavedConfig Sample()
    {
        var c = new SavedConfig
        {
            IosToken = Ios,
            AndroidToken = Android,
            Endpoint = "https://bugsee.example.com",
            AutoLaunchNextStart = true,
            EverLaunched = true,
        };
        c.Common.Video = false;
        c.Common.LogLevel = BugseeLogLevel.Warning;
        c.Common.DurationSeconds = 30;
        c.Common.MaxDataSizeMb = 100;
        c.Common.WifiOnly = true;
        c.Advanced["com.bugsee.option.example"] = "true";
        return c;
    }

    [Fact]
    public void Defaults_are_empty_tokens_cloud_endpoint_and_everything_captured()
    {
        var c = new SavedConfig();
        Assert.Equal(1, c.Version);
        Assert.Equal(string.Empty, c.IosToken);
        Assert.Equal(string.Empty, c.AndroidToken);
        Assert.Null(c.Endpoint); // never set; "" is a deliberate cloud choice
        Assert.False(c.AutoLaunchNextStart);
        Assert.False(c.EverLaunched);
        Assert.Empty(c.Advanced);
        Assert.True(c.Common.Video && c.Common.Network && c.Common.Logs && c.Common.Breadcrumbs && c.Common.Crash && c.Common.Hang);
        Assert.False(c.Common.WifiOnly);
        Assert.Equal(BugseeLogLevel.Verbose, c.Common.LogLevel);
        Assert.Null(c.Common.DurationSeconds);
        Assert.Null(c.Common.MaxDataSizeMb);
    }

    [Fact]
    public void TokenFor_picks_the_platform_token()
    {
        var c = Sample();
        Assert.Equal(Ios, c.TokenFor(PlaygroundPlatform.Ios));
        Assert.Equal(Android, c.TokenFor(PlaygroundPlatform.Android));
    }

    [Fact]
    public void Serialisation_round_trips()
    {
        var back = SavedConfigJson.Deserialize(SavedConfigJson.Serialize(Sample()));
        Assert.Equal(SavedConfigJson.Serialize(Sample()), SavedConfigJson.Serialize(back));
        Assert.Equal(Android, back.AndroidToken);
        Assert.False(back.Common.Video);
        Assert.Equal(BugseeLogLevel.Warning, back.Common.LogLevel);
        Assert.Equal(30, back.Common.DurationSeconds);
        Assert.Equal("true", back.Advanced["com.bugsee.option.example"]);
        Assert.True(back.AutoLaunchNextStart && back.EverLaunched);
    }

    [Fact]
    public void The_json_carries_the_schema_version() => Assert.Contains("\"version\":1", SavedConfigJson.Serialize(Sample()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"version\":2,\"iosToken\":\"x\"}")]
    [InlineData("{}")]
    public void Garbage_or_an_unknown_version_gives_fresh_defaults(string? json)
    {
        var c = SavedConfigJson.Deserialize(json);
        Assert.Equal(SavedConfigJson.Serialize(new SavedConfig()), SavedConfigJson.Serialize(c));
    }

    [Fact]
    public void A_field_of_the_wrong_type_falls_back_alone()
    {
        const string json = "{\"version\":1,\"iosToken\":42,\"androidToken\":\"" + Android + "\",\"endpoint\":null,\"autoLaunchNextStart\":\"yes\"," +
            "\"common\":{\"video\":\"no\",\"network\":false,\"logLevel\":\"Nonsense\",\"durationSeconds\":\"x\",\"maxDataSizeMb\":12}," +
            "\"advanced\":{\"a\":\"1\",\"b\":2}}";
        var c = SavedConfigJson.Deserialize(json);
        Assert.Equal(string.Empty, c.IosToken);
        Assert.Equal(Android, c.AndroidToken);
        Assert.Null(c.Endpoint);
        Assert.False(c.AutoLaunchNextStart);
        Assert.True(c.Common.Video);
        Assert.False(c.Common.Network);
        Assert.Equal(BugseeLogLevel.Verbose, c.Common.LogLevel);
        Assert.Null(c.Common.DurationSeconds);
        Assert.Equal(12, c.Common.MaxDataSizeMb);
        Assert.Single(c.Advanced);
        Assert.Equal("1", c.Advanced["a"]);
    }

    [Fact]
    public async Task The_in_memory_store_returns_defaults_before_the_first_save()
    {
        IConfigStore store = new InMemoryConfigStore();
        var c = await store.LoadAsync();
        Assert.Equal(SavedConfigJson.Serialize(new SavedConfig()), SavedConfigJson.Serialize(c));
    }

    [Fact]
    public async Task The_in_memory_store_saves_and_loads_independent_copies()
    {
        IConfigStore store = new InMemoryConfigStore();
        var saved = Sample();
        await store.SaveAsync(saved);
        saved.IosToken = "changed-after-save";
        var loaded = await store.LoadAsync();
        Assert.Equal(Ios, loaded.IosToken);
        loaded.Endpoint = "mutated";
        Assert.Equal("https://bugsee.example.com", (await store.LoadAsync()).Endpoint);
    }

    [Fact]
    public async Task Clear_resets_to_defaults()
    {
        IConfigStore store = new InMemoryConfigStore();
        await store.SaveAsync(Sample());
        await store.ClearAsync();
        Assert.Equal(string.Empty, (await store.LoadAsync()).IosToken);
    }

    [Fact]
    public void An_empty_endpoint_and_a_never_set_one_survive_a_json_round_trip_as_different_values()
    {
        var cleared = SavedConfigJson.Deserialize(SavedConfigJson.Serialize(new SavedConfig { Endpoint = string.Empty }));
        Assert.Equal(string.Empty, cleared.Endpoint);
        var unset = SavedConfigJson.Deserialize(SavedConfigJson.Serialize(new SavedConfig { Endpoint = null }));
        Assert.Null(unset.Endpoint);
    }
}
