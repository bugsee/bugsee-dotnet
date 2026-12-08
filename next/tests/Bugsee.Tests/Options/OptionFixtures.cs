using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Tests.Options;

/// <summary>
/// The pinned option surfaces, extracted from the SDK sources (see the headers of the fixture files):
/// Android 7.7.0 (source at tag v7.7.0) and the iOS 7.2.0 published options manifest.
/// </summary>
internal static class OptionFixtures
{
    private static string Dir => Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Options", "Fixtures");

    public sealed record AndroidKey(string Key, string Type, string Section);

    public sealed record IosKey(string Key, string Type, bool Hidden);

    public static IReadOnlyList<AndroidKey> Android { get; } = LoadAndroid();

    public static IReadOnlyList<IosKey> Ios { get; } = LoadIos();

    public static string IosManifestPath => Path.Combine(Dir, "ios-7.2.0-options-manifest.json");

    public static string WrapperInfoPath => Path.Combine(Dir, "ios-7.2.0-wrapper-info.txt");

    private static IReadOnlyList<AndroidKey> LoadAndroid()
    {
        var rows = new List<AndroidKey>();
        var section = "";
        foreach (var raw in File.ReadAllLines(Path.Combine(Dir, "android-7.7.0-option-keys.txt")))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[') { section = line.Trim('[', ']'); continue; }
            var parts = line.Split(' ');
            rows.Add(new AndroidKey(parts[0], parts[1], section));
        }
        return rows;
    }

    private static IReadOnlyList<IosKey> LoadIos()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "ios-7.2.0-options-manifest.json")));
        return doc.RootElement.GetProperty("options").EnumerateArray()
            .Select(o => new IosKey(
                o.GetProperty("key").GetString()!,
                o.GetProperty("type").GetString()!,
                o.GetProperty("hidden").GetBoolean()))
            .ToList();
    }

    public static OptionValueType ParseType(string t) => t switch
    {
        "boolean" => OptionValueType.Boolean,
        "int" => OptionValueType.Int,
        "float" => OptionValueType.Float,
        "string" => OptionValueType.String,
        "enum" => OptionValueType.Enum,
        "map" => OptionValueType.Map,
        _ => throw new InvalidDataException("unknown fixture type"),
    };
}
