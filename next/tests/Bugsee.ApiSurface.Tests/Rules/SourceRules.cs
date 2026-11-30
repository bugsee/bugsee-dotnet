using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BugseePlugin.ApiSurface.Tests.Rules;

/// <summary>
/// The source rules of docs/facade/design-rules.md, section "Guards". Comments and string contents are blanked first, so
/// words in prose are not code. Like RawMessageScanner this is a conservative text scan, not a compiler: it flags more
/// than it must, and a deliberate exception is marked on the line (see "posts-ok").
/// </summary>
internal static class SourceRules
{
    private static readonly Regex AsyncVoid = new(@"\basync\s+void\b", RegexOptions.Compiled);
    private static readonly Regex Blocking = new(@"\.\s*Result\b|\.\s*Wait\s*\(|GetAwaiter\s*\(\s*\)\s*\.\s*GetResult|\bTask\s*\.\s*Wait(All|Any)\b", RegexOptions.Compiled);
    private static readonly Regex Posting = new(
        @"\bTask\s*\.\s*Run\s*\(|\bTask\s*\.\s*Factory\s*\.\s*StartNew|\bThreadPool\s*\.\s*(Unsafe)?QueueUserWorkItem|\bBeginInvokeOnMainThread\b",
        RegexOptions.Compiled);
    private static readonly Regex ContextPost = new(@"\.\s*(Post|Send)\s*\(", RegexOptions.Compiled);
    private static readonly Regex Await = new(@"\bawait\b(?!\s+(foreach|using)\b)", RegexOptions.Compiled);
    private static readonly Regex Throw = new(@"\bthrow\b", RegexOptions.Compiled);

    /// <summary>Rules for every file of the library (S2: no async void).</summary>
    public static IReadOnlyList<Violation> ScanLibraryFile(string file, string source)
    {
        var code = Blank(source);
        return Find("S2", file, code, AsyncVoid, "async void").ToList();
    }

    /// <summary>Rules for facade code only (S1 blocking waits, S3 posting, S4 ConfigureAwait, S5 undocumented throw in Public).</summary>
    public static IReadOnlyList<Violation> ScanFacadeFile(string file, string source)
    {
        var code = Blank(source);
        var found = new List<Violation>();
        found.AddRange(Find("S1", file, code, Blocking, "blocking wait on a task"));

        var rawLines = source.Split('\n');
        var posts = Find("S3", file, code, Posting, "posts work to another thread").ToList();
        if (code.Contains("SynchronizationContext", StringComparison.Ordinal))
        {
            posts.AddRange(Find("S3", file, code, ContextPost, "posts work to a synchronization context"));
        }
        found.AddRange(posts.Where(v => !LineOf(rawLines, v).Contains("posts-ok", StringComparison.Ordinal)));

        foreach (Match m in Await.Matches(code))
        {
            var end = StatementEnd(code, m.Index);
            if (!code.Substring(m.Index, end - m.Index).Contains("ConfigureAwait(false)", StringComparison.Ordinal))
            {
                found.Add(new Violation("S4", Where(file, code, m.Index) + " await without ConfigureAwait(false)"));
            }
        }

        var normalized = file.Replace('\\', '/');
        if (normalized.Contains("/Public/", StringComparison.Ordinal) && !source.Contains("<exception", StringComparison.Ordinal))
        {
            foreach (Match m in Throw.Matches(code))
            {
                found.Add(new Violation("S5", Where(file, code, m.Index) + " throw in public API code without an <exception> doc; public members never throw (guard them)"));
            }
        }
        return found;
    }

    private static IEnumerable<Violation> Find(string rule, string file, string code, Regex rx, string what) =>
        rx.Matches(code).Select(m => new Violation(rule, Where(file, code, m.Index) + " " + what));

    private static string LineOf(string[] rawLines, Violation v)
    {
        var colon = v.Where.IndexOf(':');
        var space = v.Where.IndexOf(' ', colon + 1);
        return int.TryParse(v.Where.AsSpan(colon + 1, space - colon - 1), out var line) && line - 1 < rawLines.Length ? rawLines[line - 1] : string.Empty;
    }

    private static string Where(string file, string code, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (code[i] == '\n') line++;
        }
        return file + ":" + line;
    }

    private static int StatementEnd(string code, int from)
    {
        var depth = 0;
        for (var i = from; i < code.Length; i++)
        {
            var c = code[i];
            if (c == '(' || c == '{' || c == '[') depth++;
            else if (c == ')' || c == '}' || c == ']') { if (--depth < 0) return i; }
            else if (c == ';' && depth <= 0) return i;
        }
        return code.Length;
    }

    /// <summary>Blanks comments and the contents of string and char literals (newlines kept, so line numbers hold).</summary>
    private static string Blank(string s)
    {
        var o = new StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            var n = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '/' && n == '/')
            {
                while (i < s.Length && s[i] != '\n') { o.Append(' '); i++; }
            }
            else if (c == '/' && n == '*')
            {
                o.Append("  ");
                i += 2;
                while (i < s.Length && !(s[i] == '*' && i + 1 < s.Length && s[i + 1] == '/'))
                {
                    o.Append(s[i] == '\n' ? '\n' : ' ');
                    i++;
                }
                o.Append("  ");
                i += 2;
            }
            else if (c == '"' || c == '\'')
            {
                var verbatim = c == '"' && i > 0 && s[i - 1] == '@' || c == '"' && i > 1 && s[i - 1] == '$' && s[i - 2] == '@';
                o.Append(c);
                i++;
                while (i < s.Length)
                {
                    if (!verbatim && s[i] == '\\') { o.Append("  "); i += 2; continue; }
                    if (s[i] == c)
                    {
                        if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { o.Append("  "); i += 2; continue; }
                        o.Append(c);
                        i++;
                        break;
                    }
                    o.Append(s[i] == '\n' ? '\n' : ' ');
                    i++;
                }
            }
            else
            {
                o.Append(c);
                i++;
            }
        }
        return o.ToString();
    }
}
