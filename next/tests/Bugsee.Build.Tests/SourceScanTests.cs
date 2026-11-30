using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Bugsee.Build.Tests;

/// <summary>
/// Workbook 1.6.4 for the build tool: enforce "nothing from an error message or a value in a message" by scanning the
/// source AS IT SHIPS (src/Bugsee.Build and tools/), not by review. Deliberately simple and conservative; known gaps are
/// listed at the bottom. The scanner is itself tested on hostile snippets so it can fail.
/// </summary>
internal static class BuildSourceScanner
{
    public sealed record Finding(string File, int Line, string Rule);

    private static readonly Regex Decl = new(@"\b[\w.]*Exception\??\s+([A-Za-z_]\w*)\b", RegexOptions.Compiled);
    private static readonly Regex SafeSink = new(@"\bSafeText\s*\.\s*Describe\s*\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)", RegexOptions.Compiled);

    /// <summary>Blank comments, ordinary and verbatim strings (interpolation holes are kept as code).</summary>
    public static string Strip(string src)
    {
        var sb = new StringBuilder(src.Length);
        for (var i = 0; i < src.Length; i++)
        {
            var c = src[i];
            if (c == '/' && i + 1 < src.Length && src[i + 1] == '/')
            {
                while (i < src.Length && src[i] != '\n') i++;
                sb.Append('\n');
            }
            else if (c == '/' && i + 1 < src.Length && src[i + 1] == '*')
            {
                var end = src.IndexOf("*/", i + 2, StringComparison.Ordinal);
                var stop = end < 0 ? src.Length : end + 2;
                for (; i < stop; i++) if (src[i] == '\n') sb.Append('\n');
                i = stop - 1;
            }
            else if (c == '"' || (c == '$' && i + 1 < src.Length && src[i + 1] == '"') || (c == '@' && i + 1 < src.Length && src[i + 1] == '"'))
            {
                var interpolated = c == '$';
                var verbatim = c == '@';
                if (c != '"') i++;
                if (src[i + 1 - 1] == '$' && i + 1 < src.Length && src[i + 1] == '@') i++;
                sb.Append('"');
                i++;
                while (i < src.Length)
                {
                    if (interpolated && src[i] == '{')
                    {
                        if (i + 1 < src.Length && src[i + 1] == '{') { i += 2; continue; }
                        var depth = 1; i++; sb.Append(' ');
                        while (i < src.Length && depth > 0)
                        {
                            if (src[i] == '{') depth++;
                            else if (src[i] == '}') { depth--; if (depth == 0) break; }
                            sb.Append(src[i] == '\n' ? '\n' : src[i]);
                            i++;
                        }
                        sb.Append(' ');
                        i++;
                        continue;
                    }
                    if (src[i] == '\\' && !verbatim) { i += 2; continue; }
                    if (src[i] == '"') { if (verbatim && i + 1 < src.Length && src[i + 1] == '"') { i += 2; continue; } break; }
                    if (src[i] == '\n') sb.Append('\n');
                    i++;
                }
                sb.Append('"');
            }
            else if (c == '\'' && i + 2 < src.Length)
            {
                var j = src[i + 1] == '\\' ? i + 3 : i + 2;
                if (j < src.Length && src[j] == '\'') { sb.Append("' '"); i = j; } else sb.Append(c);
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static IReadOnlyList<Finding> Scan(string file, string source)
    {
        var found = new List<Finding>();
        if (source.Contains("\"\"\"", StringComparison.Ordinal))
        {
            found.Add(new Finding(file, 1, "UNREADABLE raw string literal"));
            return found;
        }
        var code = Strip(source);
        int LineOf(int index) => code.Take(index).Count(ch => ch == '\n') + 1;

        foreach (Match m in Regex.Matches(code, @"\.\s*Message\b")) found.Add(new Finding(file, LineOf(m.Index), "R1 .Message"));
        foreach (Match m in Regex.Matches(code, @"\bLog(Error|Warning)FromException\b")) found.Add(new Finding(file, LineOf(m.Index), "R2 LogXFromException prints message and stack"));

        var names = Decl.Matches(code).Select(m => m.Groups[1].Value).Where(n => n != "when").Distinct().ToList();
        var sinkless = SafeSink.Replace(code, m => new string(m.Value.Select(ch => ch == '\n' ? '\n' : ' ').ToArray()));
        foreach (var v in names)
        {
            var id = @"(?<![\w.])" + Regex.Escape(v) + @"\b";
            foreach (Match m in Regex.Matches(sinkless, id + @"\s*\.\s*(ToString|StackTrace|InnerException|Data|Source|HelpLink|GetBaseException)\b"))
                found.Add(new Finding(file, LineOf(m.Index), "R3 " + v + " member read"));
            foreach (Match m in Regex.Matches(sinkless, @"(\+\s*" + id + "|" + id + @"\s*\+|\{\s*" + id + @")"))
                found.Add(new Finding(file, LineOf(m.Index), "R4 " + v + " in a string"));
            foreach (Match m in Regex.Matches(sinkless, @"\b(Log\w*|Write\w*|Print\w*|Warn\w*|Error\w*|Info\w*|Format|Concat|Join)\s*\([^;]*" + id))
                found.Add(new Finding(file, LineOf(m.Index), "R5 " + v + " passed to a sink"));
        }
        return found;
    }

    public static IEnumerable<string> ShippedSources(string nextRoot)
    {
        foreach (var dir in new[] { Path.Combine(nextRoot, "src", "Bugsee.Build"), Path.Combine(nextRoot, "tools") })
            foreach (var f in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var rel = f.Replace('\\', '/');
                if (rel.Contains("/obj/", StringComparison.Ordinal) || rel.Contains("/bin/", StringComparison.Ordinal)) continue;
                yield return f;
            }
    }
}

public class SourceScanTests
{
    [Fact]
    public void The_shipped_sources_contain_no_raw_message_access_and_no_real_endpoint_literal()
    {
        var findings = new List<string>();
        var files = BuildSourceScanner.ShippedSources(RepoPaths.NextRoot).ToList();
        Assert.True(files.Count >= 20, "scanner found only " + files.Count + " files");
        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            findings.AddRange(BuildSourceScanner.Scan(f, text).Select(x => x.File + ":" + x.Line + " " + x.Rule));
            // Never embed a real endpoint or token: a literal host of ours would be a way to hit the real API.
            var code = BuildSourceScanner.Strip(text);
            Assert.DoesNotMatch(new Regex(@"https?://", RegexOptions.CultureInvariant), code);
            foreach (Match m in Regex.Matches(text, "\"[^\"\\n]*\""))
            {
                var lit = m.Value;
                if (lit.Contains("bugsee.com", StringComparison.OrdinalIgnoreCase) || lit.Contains("api.bugsee", StringComparison.OrdinalIgnoreCase))
                    findings.Add(f + " real host literal");
            }
        }
        Assert.True(findings.Count == 0, string.Join("\n", findings));
    }

    [Theory]
    [InlineData("class A { void M() { try { } catch (Exception e) { log.Warn(e.Message); } } }", "R1")]
    [InlineData("class A { void M() { try { } catch (System.IO.IOException ex) { Log.Info(\"x \" + ex); } } }", "R4")]
    [InlineData("class A { void M() { try { } catch (Exception ex) { Console.WriteLine($\"failed {ex}\"); } } }", "R5")]
    [InlineData("class A { void M() { try { } catch (Exception ex) { var s = ex.ToString(); } } }", "R3")]
    [InlineData("class A { void M() { try { } catch (Exception ex) { Log.LogErrorFromException(ex); } } }", "R2")]
    [InlineData("class A { void M() { try { } catch (Exception ex) { Warn(ex); } } }", "R5")]
    [InlineData("class A { string S => \"\"\"raw\"\"\"; }", "UNREADABLE")]
    public void The_scanner_catches_each_hostile_pattern(string source, string rule) =>
        Assert.Contains(BuildSourceScanner.Scan("x.cs", source), f => f.Rule.StartsWith(rule, StringComparison.Ordinal));

    [Fact]
    public void The_audited_sink_and_class_name_use_are_not_flagged()
    {
        const string ok = "class A { void M() { try { } catch (Exception e) { log.Error(SafeText.Describe(\"Op\", e)); var t = e.GetType(); } } }";
        Assert.Empty(BuildSourceScanner.Scan("x.cs", ok));
        Assert.Empty(BuildSourceScanner.Scan("x.cs", "class A { string M() { // .Message here is a comment\n return \".Message in a string\"; } }"));
    }
}

// KNOWN GAPS of BuildSourceScanner (same spirit as the main library's scanner): exceptions held in variables not declared
// with an ...Exception type (var, lambdas, foreach), aliases, messages routed through helpers in other files, XML (.targets)
// and shell text, the compiled assembly. The edit and upload tests cover values (tokens, file content) behaviourally.
