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

    /// <summary>How much of the file's head is inspected: generous for an R8/ProGuard header, and a fixed cost
    /// however the file is shaped (one line of hundreds of MiB is never materialised).</summary>
    internal const int HeaderChars = 64 * 1024;

    public static MappingInfo Read(string path)
    {
        try
        {
            string head;
            bool wholeFile;
            using (var reader = new StreamReader(path, System.Text.Encoding.UTF8, false))
            {
                var buffer = new char[HeaderChars];
                var read = 0;
                int n;
                while (read < buffer.Length && (n = reader.Read(buffer, read, buffer.Length - read)) > 0)
                {
                    read += n;
                }
                wholeFile = read < buffer.Length || reader.Peek() < 0;
                head = new string(buffer, 0, read);
            }
            var lines = head.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            // A line cut off by the budget is not judged: its end is not where its end is.
            var usable = Math.Min(200, wholeFile ? lines.Length : lines.Length - 1);
            var looks = false;
            string? id = null;
            for (var i = 0; i < usable; i++)
            {
                var line = lines[i];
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
