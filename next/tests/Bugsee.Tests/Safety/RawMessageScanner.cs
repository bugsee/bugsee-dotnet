// RawMessageScanner: enforces workbook 1.6 (nothing from an error message or a user value crosses into a throw, a
// reject or a log) over the library source AS SHIPPED, instead of by review (1.6.4). It is a deliberately simple,
// regex-and-tokenizer scanner. It is conservative (it flags more than it must) and it HAS GAPS; they are listed
// here so nobody reads "the scan passes" as "no leak exists".
//
// WHAT IT FLAGS, in every .cs file under next/src/Bugsee (bin/ and obj/ excluded), after comments and ordinary string
// literals are blanked:
//   R1  any member access named Message              (.Message)
//   R2  v.ToString / .StackTrace / .InnerException / .Data / .Source / .HelpLink / .GetBaseException / .GetObjectData
//       where v is a tracked exception variable
//   R3  an interpolated-string hole that mentions v  (except v.GetType())
//   R4  string concatenation with v                  ("x" + v, v + "x")
//   R5  string.Format / Concat / Join with v as an argument
//   R6  v passed to a logging-looking call (Log*, Write*, Print*, Trace*, Debug*, Warn*, Error*, Info*, Append*,
//       Console) or as an argument of a new ...Exception(...) (an inner exception carries its message to whoever
//       prints it)
// A "tracked exception variable" is any identifier declared with a type whose name ends in Exception (catch
// variables, parameters, locals, out/pattern variables; qualified (System.Exception ex) and unqualified (Exception ex)
// spellings alike), plus simple aliases (x = v;). SafeError.Describe(...) and
// SafeError.ClassName(...) calls are the audited sink and are removed before rules R4-R6 run, except the operation
// (first) argument of Describe, which Describe copies into its result and which is therefore still checked.
// Character literals and comments inside interpolation holes are skipped, so their braces do not end the hole.
// It FAILS (rule UNREADABLE) on constructs it cannot read: raw string literals ("""), and, in the tree test, on any
// native-language source (.java .kt .m .mm .h .swift .c .cpp) under src/Bugsee.
//
// KNOWN GAPS (not detected):
//   - An exception held in a variable that is not declared with a ...Exception type (var e = ...; lambda parameters
//     "e =>"; foreach var; tuple deconstruction; Task.Exception; AggregateException.InnerExceptions elements;
//     fields/properties) unless it is read through .Message (R1 still catches that spelling).
//   - Aliases more than one step away, aliases through ternaries, collections or fields.
//   - Messages reaching a sink through reflection, dynamic, or helper methods in OTHER files that receive the raw
//     exception as an object parameter (the callee is scanned only for its own tracked variables).
//   - Nested parentheses deeper than one level inside SafeError.Describe(...) arguments; interpolation holes with
//     nested interpolated strings; strings assembled char by char.
//   - Values (not errors): a USER VALUE interpolated into a message is only caught when it is held in a tracked
//     exception variable. Attribute values etc. are covered by AttributeValidatorTests, not by this scan.
//   - Generated code, source in other projects (the bindings), shipped native code, MSBuild/XML, and the compiled
//     assembly. Platform bindings live in their own projects and need their own scan (workbook 1.6.4: each package as
//     it ships; for Java/Objective-C sources, a scanner for that language).
//   - The scanner reads the C# text, not the compiled behaviour: a call site hidden behind #if is scanned, a source
//     file excluded from compilation is scanned too (both over-report, which is the safe side).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BugseePlugin.Tests.Safety;

internal sealed record ScanFinding(string File, int Line, string Rule, string Snippet);

internal static class RawMessageScanner
{
    private static readonly HashSet<string> NotNames = new(StringComparer.Ordinal)
    {
        "when", "where", "is", "as", "and", "or", "in", "out", "ref", "new", "this", "base", "throw", "return",
    };

    private static readonly Regex Declaration =
        new(@"\b[\w.]*Exception\??\s+([A-Za-z_]\w*)\b", RegexOptions.Compiled);

    private static readonly Regex MessageAccess = new(@"\.\s*Message\b", RegexOptions.Compiled);

    private static readonly Regex SafeSink =
        new(@"\bSafeError\s*\.\s*(?:Describe|ClassName)\s*\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)", RegexOptions.Compiled);

    private static readonly Regex NameOf = new(@"\bnameof\s*\([^)]*\)", RegexOptions.Compiled);

    public static IReadOnlyList<ScanFinding> Scan(string file, string source)
    {
        var findings = new List<ScanFinding>();
        if (source.Contains("\"\"\"", StringComparison.Ordinal))
        {
            findings.Add(new ScanFinding(file, 1, "UNREADABLE", "raw string literal"));
            return findings;
        }

        var (code, holes) = Strip(source);
        var names = TrackedNames(code);

        // R1 / R2 over code and holes.
        var views = new List<(int Line, string Text)> { (1, code) };
        foreach (var hole in holes)
        {
            views.Add((hole.Line, hole.Text));
        }

        foreach (var (baseLine, text) in views)
        {
            foreach (Match m in MessageAccess.Matches(text))
            {
                findings.Add(new ScanFinding(file, LineOf(text, m.Index, baseLine), "R1", "member access .Message"));
            }

            foreach (var v in names)
            {
                var r2 = new Regex(@"(?<![\w.])" + Regex.Escape(v) + @"\s*\.\s*(?:ToString|StackTrace|InnerException|Data|Source|HelpLink|GetBaseException|GetObjectData)\b");
                foreach (Match m in r2.Matches(text))
                {
                    findings.Add(new ScanFinding(file, LineOf(text, m.Index, baseLine), "R2", v + " member read"));
                }
            }
        }

        // R3: interpolation holes.
        foreach (var hole in holes)
        {
            foreach (var v in names)
            {
                var stripped = Regex.Replace(hole.Text, @"(?<![\w.])" + Regex.Escape(v) + @"\s*\.\s*GetType\s*\(\s*\)", " ");
                if (Regex.IsMatch(stripped, @"(?<![\w.])" + Regex.Escape(v) + @"\b"))
                {
                    findings.Add(new ScanFinding(file, hole.Line, "R3", "interpolation of " + v));
                }
            }
        }

        // R4-R6 over code with the audited sink removed.
        var sinkless = SafeSink.Replace(NameOf.Replace(code, m => Blank(m.Value)), BlankSink);
        foreach (var v in names)
        {
            var e = Regex.Escape(v);
            Add(findings, file, sinkless, new Regex(@"\+\s*(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)"), "R4", v + " concatenated");
            Add(findings, file, sinkless, new Regex(@"(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)\s*\+(?!\+)"), "R4", v + " concatenated");
            Add(findings, file, sinkless, new Regex(@"\b(?:string|String)\s*\.\s*(?:Format|Concat|Join)\s*\([^;]*?(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)"), "R5", v + " in string.Format/Concat/Join");
            Add(findings, file, sinkless, new Regex(@"\b(?:Log|Write|Print|Trace|Debug|Warn|Error|Info|Append)\w*\s*\([^;]*?(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)"), "R6", v + " passed to a log-like call");
            Add(findings, file, sinkless, new Regex(@"\bConsole\s*\.[^;]*?(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)"), "R6", v + " passed to Console");
            Add(findings, file, sinkless, new Regex(@"\bnew\s+[\w.]*Exception\s*\([^;]*?(?<![\w.])" + e + @"\b(?!\s*\.\s*GetType)"), "R6", v + " passed into a new exception");
        }

        return findings
            .GroupBy(f => (f.Line, f.Rule, f.Snippet))
            .Select(g => g.First())
            .OrderBy(f => f.Line)
            .ToList();
    }

    public static IReadOnlyList<ScanFinding> ScanTree(string root)
    {
        var all = new List<ScanFinding>();
        foreach (var path in SourceFiles(root))
        {
            all.AddRange(Scan(Path.GetRelativePath(root, path), File.ReadAllText(path)));
        }
        return all;
    }

    public static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(p => !IsBuildOutput(root, p))
            .OrderBy(p => p, StringComparer.Ordinal);

    public static IEnumerable<string> UnreadableNativeSources(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(p => !IsBuildOutput(root, p))
            .Where(p => new[] { ".java", ".kt", ".m", ".mm", ".h", ".swift", ".c", ".cpp" }.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Select(p => Path.GetRelativePath(root, p));

    private static bool IsBuildOutput(string root, string path)
    {
        var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar);
        return parts.Any(p => p == "obj" || p == "bin");
    }

    private static HashSet<string> TrackedNames(string code)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Declaration.Matches(code))
        {
            var n = m.Groups[1].Value;
            if (!NotNames.Contains(n)) names.Add(n);
        }

        // One round of simple aliases: x = v;  /  var x = v;
        foreach (var v in names.ToList())
        {
            foreach (Match m in Regex.Matches(code, @"\b([A-Za-z_]\w*)\s*=\s*" + Regex.Escape(v) + @"\s*;"))
            {
                names.Add(m.Groups[1].Value);
            }
        }
        return names;
    }

    private static void Add(List<ScanFinding> findings, string file, string text, Regex rx, string rule, string snippet)
    {
        foreach (Match m in rx.Matches(text))
        {
            findings.Add(new ScanFinding(file, LineOf(text, m.Index, 1), rule, snippet));
        }
    }

    private static int LineOf(string text, int index, int baseLine)
    {
        var line = baseLine;
        for (var i = 0; i < index && i < text.Length; i++)
        {
            if (text[i] == '\n') line++;
        }
        return line;
    }

    // Blanks an audited sink call, except the operation (first) argument of Describe: Describe copies it into its
    // result, so whatever it concatenates must still be checked by R4-R6.
    private static string BlankSink(Match m)
    {
        var s = m.Value;
        if (!Regex.IsMatch(s, @"^SafeError\s*\.\s*Describe\b"))
        {
            return Blank(s);
        }
        var open = s.IndexOf('(');
        var end = s.Length - 1; // the closing parenthesis
        var depth = 0;
        for (var i = open + 1; i < s.Length - 1; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) { end = i; break; }
        }
        return Blank(s.Substring(0, open + 1)) + s.Substring(open + 1, end - open - 1) + Blank(s.Substring(end));
    }

    private static string Blank(string s) => new string(s.Select(c => c == '\n' ? '\n' : ' ').ToArray());

    private sealed record Hole(int Line, string Text);

    // Blanks comments and string-literal contents (keeping newlines, so line numbers hold) and collects the contents
    // of interpolation holes.
    private static (string Code, List<Hole> Holes) Strip(string src)
    {
        var o = new StringBuilder(src.Length);
        var holes = new List<Hole>();
        var line = 1;
        var i = 0;
        while (i < src.Length)
        {
            var c = src[i];
            var n = i + 1 < src.Length ? src[i + 1] : '\0';
            if (c == '/' && n == '/')
            {
                while (i < src.Length && src[i] != '\n') { o.Append(' '); i++; }
                continue;
            }
            if (c == '/' && n == '*')
            {
                o.Append("  ");
                i += 2;
                while (i < src.Length && !(src[i] == '*' && i + 1 < src.Length && src[i + 1] == '/'))
                {
                    if (src[i] == '\n') { o.Append('\n'); line++; } else { o.Append(' '); }
                    i++;
                }
                o.Append("  ");
                i += 2;
                continue;
            }
            if (c == '\'')
            {
                o.Append(' ');
                i++;
                while (i < src.Length && src[i] != '\'' && src[i] != '\n')
                {
                    if (src[i] == '\\') { o.Append(' '); i++; }
                    o.Append(' ');
                    i++;
                }
                if (i < src.Length && src[i] == '\'') { o.Append(' '); i++; }
                continue;
            }
            if (c == '"')
            {
                var verbatim = false;
                var interpolated = false;
                for (var k = i - 1; k >= 0 && k >= i - 2; k--)
                {
                    if (src[k] == '@') verbatim = true;
                    else if (src[k] == '$') interpolated = true;
                    else break;
                }
                o.Append('"');
                i++;
                while (i < src.Length)
                {
                    var d = src[i];
                    var e = i + 1 < src.Length ? src[i + 1] : '\0';
                    if (!verbatim && d == '\\')
                    {
                        o.Append(' ');
                        i++;
                        if (i < src.Length) { o.Append(src[i] == '\n' ? '\n' : ' '); if (src[i] == '\n') line++; i++; }
                        continue;
                    }
                    if (d == '"')
                    {
                        if (verbatim && e == '"') { o.Append("  "); i += 2; continue; }
                        o.Append('"');
                        i++;
                        break;
                    }
                    if (interpolated && d == '{')
                    {
                        if (e == '{') { o.Append("  "); i += 2; continue; }
                        var holeLine = line;
                        var text = new StringBuilder();
                        var depth = 1;
                        o.Append(' ');
                        i++;
                        while (i < src.Length && depth > 0)
                        {
                            var h = src[i];
                            if (h == '"')
                            {
                                // nested string inside a hole: keep it out of the hole text, skip to its end
                                text.Append(' ');
                                o.Append(' ');
                                i++;
                                while (i < src.Length && src[i] != '"')
                                {
                                    if (src[i] == '\\') { text.Append(' '); o.Append(' '); i++; }
                                    if (i < src.Length) { text.Append(' '); o.Append(src[i] == '\n' ? '\n' : ' '); if (src[i] == '\n') line++; i++; }
                                }
                                text.Append(' ');
                                o.Append(' ');
                                i++;
                                continue;
                            }
                            if (h == '\'' || (h == '/' && i + 1 < src.Length && (src[i + 1] == '*' || src[i + 1] == '/')))
                            {
                                // a character literal or a comment inside a hole: its braces do not count
                                var end = h == '\'' ? '\'' : src[i + 1] == '*' ? '*' : '\n';
                                text.Append(' ');
                                o.Append(' ');
                                i += h == '\'' ? 1 : 2;
                                if (h != '\'') { text.Append(' '); o.Append(' '); }
                                while (i < src.Length)
                                {
                                    if (end == '\'' && src[i] == '\\') { text.Append(' '); o.Append(' '); i++; }
                                    else if (src[i] == end && (end != '*' || (i + 1 < src.Length && src[i + 1] == '/'))) break;
                                    if (i < src.Length) { text.Append(src[i] == '\n' ? '\n' : ' '); o.Append(src[i] == '\n' ? '\n' : ' '); if (src[i] == '\n') line++; i++; }
                                }
                                if (end == '\'') { text.Append(' '); o.Append(' '); i++; }
                                else if (end == '*') { text.Append("  "); o.Append("  "); i += 2; }
                                continue;
                            }
                            if (h == '{') depth++;
                            if (h == '}')
                            {
                                depth--;
                                if (depth == 0) { o.Append(' '); i++; break; }
                            }
                            text.Append(h);
                            o.Append(h == '\n' ? '\n' : ' ');
                            if (h == '\n') line++;
                            i++;
                        }
                        holes.Add(new Hole(holeLine, text.ToString()));
                        continue;
                    }
                    if (d == '\n') { o.Append('\n'); line++; } else { o.Append(' '); }
                    i++;
                }
                continue;
            }
            if (c == '\n') line++;
            o.Append(c);
            i++;
        }
        return (o.ToString(), holes);
    }
}
