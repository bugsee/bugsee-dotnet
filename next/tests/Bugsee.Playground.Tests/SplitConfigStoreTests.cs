using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class SplitConfigStoreTests
{
    private const string Ios = "00000000-0000-4000-8000-0000000000a1";
    private const string Droid = "00000000-0000-4000-8000-0000000000b2";

    private sealed class Plain : IPlainStorage
    {
        public Dictionary<string, string> Values { get; } = new();
        public string? Get(string key) => Values.TryGetValue(key, out var v) ? v : null;
        public void Set(string key, string value) => Values[key] = value;
        public void Remove(string key) => Values.Remove(key);
    }

    private sealed class Secrets : ISecretStorage
    {
        public Dictionary<string, string> Values { get; } = new();
        public bool Broken { get; set; }
        public Task<string?> GetAsync(string key) => Broken ? throw new InvalidOperationException("keychain unavailable") : Task.FromResult(Values.TryGetValue(key, out var v) ? v : null);
        public Task SetAsync(string key, string value) { if (Broken) { throw new InvalidOperationException("keychain unavailable"); } Values[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key) { if (Broken) { throw new InvalidOperationException("keychain unavailable"); } Values.Remove(key); return Task.CompletedTask; }
    }

    private static SavedConfig Config() => new() { IosToken = Ios, AndroidToken = Droid, Endpoint = "https://bugsee.example.com", EverLaunched = true };

    [Fact]
    public async Task Tokens_go_to_secret_storage_and_never_into_the_plain_json()
    {
        var plain = new Plain();
        var secrets = new Secrets();
        await new SplitConfigStore(plain, secrets).SaveAsync(Config());
        Assert.DoesNotContain(Ios, string.Concat(plain.Values.Values));
        Assert.DoesNotContain(Droid, string.Concat(plain.Values.Values));
        Assert.Contains(Ios, secrets.Values.Values);
        Assert.Contains(Droid, secrets.Values.Values);
    }

    [Fact]
    public async Task A_saved_config_loads_back_whole()
    {
        var plain = new Plain();
        var secrets = new Secrets();
        await new SplitConfigStore(plain, secrets).SaveAsync(Config());
        var loaded = await new SplitConfigStore(plain, secrets).LoadAsync();
        Assert.Equal(Ios, loaded.IosToken);
        Assert.Equal(Droid, loaded.AndroidToken);
        Assert.Equal("https://bugsee.example.com", loaded.Endpoint);
        Assert.True(loaded.EverLaunched);
    }

    [Fact]
    public async Task An_empty_store_loads_defaults()
    {
        var loaded = await new SplitConfigStore(new Plain(), new Secrets()).LoadAsync();
        Assert.Equal(string.Empty, loaded.IosToken);
        Assert.False(loaded.EverLaunched);
    }

    [Fact]
    public async Task Broken_secret_storage_falls_back_to_memory_for_the_session_and_warns()
    {
        var plain = new Plain();
        var secrets = new Secrets { Broken = true };
        var store = new SplitConfigStore(plain, secrets);
        Assert.Null(store.Warning);
        await store.SaveAsync(Config());
        Assert.NotNull(store.Warning);
        var loaded = await store.LoadAsync();
        Assert.Equal(Ios, loaded.IosToken);
        Assert.Equal(Droid, loaded.AndroidToken);
        Assert.DoesNotContain(Ios, string.Concat(plain.Values.Values));
    }

    [Fact]
    public async Task Broken_secret_storage_on_load_warns_and_returns_empty_tokens()
    {
        var plain = new Plain();
        var secrets = new Secrets();
        await new SplitConfigStore(plain, secrets).SaveAsync(Config());
        secrets.Broken = true;
        var store = new SplitConfigStore(plain, secrets);
        var loaded = await store.LoadAsync();
        Assert.NotNull(store.Warning);
        Assert.Equal(string.Empty, loaded.IosToken);
        Assert.Equal("https://bugsee.example.com", loaded.Endpoint);
    }

    [Fact]
    public async Task Clear_removes_everything_and_tolerates_broken_secrets()
    {
        var plain = new Plain();
        var secrets = new Secrets();
        var store = new SplitConfigStore(plain, secrets);
        await store.SaveAsync(Config());
        await store.ClearAsync();
        Assert.Empty(plain.Values);
        Assert.Empty(secrets.Values);
        secrets.Broken = true;
        await store.ClearAsync();
        Assert.NotNull(store.Warning);
    }

    [Fact]
    public async Task A_cleared_token_is_removed_from_secret_storage()
    {
        var plain = new Plain();
        var secrets = new Secrets();
        var store = new SplitConfigStore(plain, secrets);
        await store.SaveAsync(Config());
        var c = Config();
        c.IosToken = string.Empty;
        await store.SaveAsync(c);
        Assert.DoesNotContain(Ios, secrets.Values.Values);
        Assert.Contains(Droid, secrets.Values.Values);
    }
}
