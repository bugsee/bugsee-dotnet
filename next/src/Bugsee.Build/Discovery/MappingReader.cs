using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Bugsee.Build.Discovery;

internal sealed record MappingInfo(bool LooksLikeMapping, string? MapId);

/// <summary>Recognises an R8/ProGuard mapping file from its head and reads the R8 map id, if any.</summary>
internal static class MappingReader
{
    private static readonly Regex ClassLine = new(@"^\S.* -> \S+:\s*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex MapId = new(@"^#\s*pg_map_id:\s*([0-9A-Za-z]{1,64})\s*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex Compiler = new(@"^#\s*compiler:\s*\S+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static MappingInfo Read(string path)
    {
        try
        {
            using var reader = new StreamReader(path, System.Text.Encoding.UTF8, false);
            var looks = false;
            string? id = null;
            for (var i = 0; i < 200; i++)
            {
                var line = reader.ReadLine();
                if (line == null)
                {
                    break;
                }
                var m = MapId.Match(line);
                if (m.Success)
                {
                    id = m.Groups[1].Value;
                }
                if (Compiler.IsMatch(line) || ClassLine.IsMatch(line))
                {
                    looks = true;
                }
            }
            return new MappingInfo(looks, id);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return new MappingInfo(false, null);
        }
    }
}
