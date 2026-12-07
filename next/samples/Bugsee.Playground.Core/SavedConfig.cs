using BugseePlugin;

namespace Bugsee.Playground.Core;

public enum PlaygroundPlatform
{
    Ios,
    Android,
}

/// <summary>The common launch options Setup edits directly. Unset numbers keep the native default.</summary>
public sealed class CommonOptions
{
    public bool Video { get; set; } = true;
    public bool Network { get; set; } = true;
    public bool Logs { get; set; } = true;
    public BugseeLogLevel LogLevel { get; set; } = BugseeLogLevel.Verbose;
    public bool Breadcrumbs { get; set; } = true;
    public bool Crash { get; set; } = true;
    public bool Hang { get; set; } = true;
    public int? DurationSeconds { get; set; }
    public int? MaxDataSizeMb { get; set; }
    public bool WifiOnly { get; set; }
}

/// <summary>Everything the Playground remembers between runs.</summary>
public sealed class SavedConfig
{
    public int Version { get; set; } = 1;
    public string IosToken { get; set; } = string.Empty;
    public string AndroidToken { get; set; } = string.Empty;

    /// <summary>Empty means the Bugsee cloud.</summary>
    public string Endpoint { get; set; } = string.Empty;

    public CommonOptions Common { get; set; } = new();

    /// <summary>Advanced launch options: key to raw text value, applied through SetCustomOption.</summary>
    public Dictionary<string, string> Advanced { get; set; } = new(StringComparer.Ordinal);

    public bool AutoLaunchNextStart { get; set; }
    public bool EverLaunched { get; set; }

    public string TokenFor(PlaygroundPlatform platform) => throw new NotImplementedException();
}

public static class SavedConfigJson
{
    public static string Serialize(SavedConfig config) => throw new NotImplementedException();

    public static SavedConfig Deserialize(string? json) => throw new NotImplementedException();
}

/// <summary>Where the saved config lives. The MAUI app implements it over Preferences (settings) and SecureStorage (tokens).</summary>
public interface IConfigStore
{
    Task<SavedConfig> LoadAsync();

    Task SaveAsync(SavedConfig config);

    Task ClearAsync();
}

public sealed class InMemoryConfigStore : IConfigStore
{
    public Task<SavedConfig> LoadAsync() => throw new NotImplementedException();

    public Task SaveAsync(SavedConfig config) => throw new NotImplementedException();

    public Task ClearAsync() => throw new NotImplementedException();
}
