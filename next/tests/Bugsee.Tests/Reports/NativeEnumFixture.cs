using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Tests.Reports;

/// <summary>Reads Reports/Fixtures/native-enums.txt: enum values extracted by script from the pinned SDK sources.</summary>
internal static class NativeEnumFixture
{
    public static string Path { get; } =
        System.IO.Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Reports", "Fixtures", "native-enums.txt");

    public static IReadOnlyList<(NativePlatform Platform, string EnumName, string Member, long Value)> Load()
    {
        var rows = new List<(NativePlatform, string, string, long)>();
        foreach (var raw in File.ReadAllLines(Path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split(' ');
            if (parts.Length != 3) throw new InvalidDataException("bad fixture row");
            var kv = parts[2].Split('=');
            rows.Add((parts[0] == "android" ? NativePlatform.Android : NativePlatform.Ios, parts[1], kv[0], long.Parse(kv[1])));
        }
        return rows;
    }

    public static IReadOnlyList<(NativePlatform Platform, string EnumName, string Member, long Value)> For(string enumName) =>
        Load().Where(r => r.EnumName == enumName).ToList();
}
