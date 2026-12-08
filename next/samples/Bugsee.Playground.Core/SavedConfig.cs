using System.Text.Json;
using System.Text.Json.Nodes;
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

    /// <summary>Null means never set (a build-time endpoint may prefill the form); empty means the user chose the Bugsee cloud.</summary>
    public string? Endpoint { get; set; }

    public CommonOptions Common { get; set; } = new();

    /// <summary>Advanced launch options: key to raw text value, applied through SetCustomOption.</summary>
    public Dictionary<string, string> Advanced { get; set; } = new(StringComparer.Ordinal);

    public bool AutoLaunchNextStart { get; set; }
    public bool EverLaunched { get; set; }

    public string TokenFor(PlaygroundPlatform platform) => platform == PlaygroundPlatform.Ios ? IosToken : AndroidToken;
}

/// <summary>Writes the config as JSON and reads it back tolerantly: a field of the wrong type falls back to its default alone.</summary>
public static class SavedConfigJson
{
    public static string Serialize(SavedConfig config)
    {
        var o = new JsonObject
        {
            ["version"] = config.Version,
            ["iosToken"] = config.IosToken,
            ["androidToken"] = config.AndroidToken,
            ["endpoint"] = config.Endpoint,
            ["common"] = new JsonObject
            {
                ["video"] = config.Common.Video,
                ["network"] = config.Common.Network,
                ["logs"] = config.Common.Logs,
                ["logLevel"] = config.Common.LogLevel.ToString(),
                ["breadcrumbs"] = config.Common.Breadcrumbs,
                ["crash"] = config.Common.Crash,
                ["hang"] = config.Common.Hang,
                ["durationSeconds"] = config.Common.DurationSeconds,
                ["maxDataSizeMb"] = config.Common.MaxDataSizeMb,
                ["wifiOnly"] = config.Common.WifiOnly,
            },
            ["advanced"] = new JsonObject(config.Advanced.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)JsonValue.Create(kv.Value)))),
            ["autoLaunchNextStart"] = config.AutoLaunchNextStart,
            ["everLaunched"] = config.EverLaunched,
        };
        return o.ToJsonString();
    }

    public static SavedConfig Deserialize(string? json)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(json) || JsonNode.Parse(json) is not JsonObject root ||
                !(root["version"] is JsonValue v && v.TryGetValue<int>(out var version) && version == 1))
            {
                return new SavedConfig();
            }
            var c = new SavedConfig
            {
                IosToken = Str(root["iosToken"]) ?? string.Empty,
                AndroidToken = Str(root["androidToken"]) ?? string.Empty,
                Endpoint = Str(root["endpoint"]),
                AutoLaunchNextStart = Bool(root["autoLaunchNextStart"]) ?? false,
                EverLaunched = Bool(root["everLaunched"]) ?? false,
            };
            if (root["common"] is JsonObject co)
            {
                var d = c.Common;
                d.Video = Bool(co["video"]) ?? d.Video;
                d.Network = Bool(co["network"]) ?? d.Network;
                d.Logs = Bool(co["logs"]) ?? d.Logs;
                d.Breadcrumbs = Bool(co["breadcrumbs"]) ?? d.Breadcrumbs;
                d.Crash = Bool(co["crash"]) ?? d.Crash;
                d.Hang = Bool(co["hang"]) ?? d.Hang;
                d.WifiOnly = Bool(co["wifiOnly"]) ?? d.WifiOnly;
                d.DurationSeconds = Int(co["durationSeconds"]);
                d.MaxDataSizeMb = Int(co["maxDataSizeMb"]);
                if (Str(co["logLevel"]) is { } name && Enum.TryParse<BugseeLogLevel>(name, out var level) &&
                    Enum.IsDefined(level) && level != BugseeLogLevel.Invalid)
                {
                    d.LogLevel = level;
                }
            }
            if (root["advanced"] is JsonObject adv)
            {
                foreach (var kv in adv)
                {
                    if (Str(kv.Value) is { } text)
                    {
                        c.Advanced[kv.Key] = text;
                    }
                }
            }
            return c;
        }
        catch (JsonException)
        {
            return new SavedConfig();
        }
    }

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static bool? Bool(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    private static int? Int(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;
}

/// <summary>Where the saved config lives. The MAUI app implements it over Preferences (settings) and SecureStorage (tokens).</summary>
public interface IConfigStore
{
    Task<SavedConfig> LoadAsync();

    Task SaveAsync(SavedConfig config);

    Task ClearAsync();
}

/// <summary>An in-memory store for tests and previews. It keeps the JSON text, so loads and saves never share mutable objects.</summary>
public sealed class InMemoryConfigStore : IConfigStore
{
    private string? _json;

    public Task<SavedConfig> LoadAsync() => Task.FromResult(SavedConfigJson.Deserialize(_json));

    public Task SaveAsync(SavedConfig config)
    {
        _json = SavedConfigJson.Serialize(config);
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        _json = null;
        return Task.CompletedTask;
    }
}
