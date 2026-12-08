using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>Just enough Objective-C reading for structural assertions on the glue: strip comments, find a method body.</summary>
internal static class ObjcSource
{
    public static string StripComments(string text)
    {
        text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(text, @"//[^\n]*", string.Empty);
    }

    public static string ReadGlue(string relative) => StripComments(File.ReadAllText(Path.Combine(Paths.Glue, relative)));

    /// <summary>All glue sources (comment-free), keyed by relative path.</summary>
    public static (string Path, string Text)[] AllGlue() =>
        Directory.GetFiles(Paths.Glue, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".h") || f.EndsWith(".m") || f.EndsWith(".mm") || f.EndsWith(".c"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path.GetRelativePath(Paths.Glue, f), StripComments(File.ReadAllText(f))))
            .ToArray();

    /// <summary>The body (between the outer braces) of the Objective-C method or C function whose
    /// signature matches <paramref name="signaturePattern"/> (a regex that ends right before the opening brace).</summary>
    public static string Body(string source, string signaturePattern)
    {
        var m = Regex.Match(source, signaturePattern + @"[^{;]*\{", RegexOptions.Singleline);
        if (!m.Success)
        {
            throw new InvalidOperationException("signature not found: " + signaturePattern);
        }
        var start = m.Index + m.Length;
        var depth = 1;
        var i = start;
        for (; i < source.Length && depth > 0; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}') depth--;
        }
        return source.Substring(start, i - start - 1);
    }
}
