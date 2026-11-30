using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>
/// docs/facade/p1-bindings.md, iOS half, the C# column: the owner, member name, argument count, argument types that are
/// written as types, and the stated return type must match the signature declared in ApiDefinition (so a doc that says
/// "IBGSSpan.SetName" while the binding returns the throwing class, or names a member that is not there, fails). The
/// selector test cannot see C# at all. Code spans must be balanced (no stray backtick glued to the dot).
/// </summary>
public class FacadeDocCSharpAccessTests
{
    private sealed record Sig(string Name, string Return, bool IsProperty, string[] ParamTypes);

    private sealed record Decl(string Csharp, string Objc, bool IsProtocol, Dictionary<string, Sig> BySelector);

    private static readonly string[] ApiFiles =
    {
        Path.Combine("src", "Bugsee.iOS.Bindings", "ApiDefinition.cs"),
        Path.Combine("src", "Bugsee.Feedback.iOS.Bindings", "ApiDefinition.cs"),
    };

    private static string Norm(string t) => Regex.Replace(t.Replace("?", "").Trim(), @"\s+", " ");

    private static List<Decl> Declarations()
    {
        var list = new List<Decl>();
        foreach (var file in ApiFiles)
        {
            var text = ApiModel.StripComments(File.ReadAllText(Path.Combine(Paths.NextRoot, file)));
            foreach (Match m in Regex.Matches(text, @"(?<attrs>(?:\[[^\]]*\]\s*)*)interface\s+(?<name>\w+)\s*(?::\s*[\w,\s]+)?\{"))
            {
                var bodyStart = m.Index + m.Length;
                var depth = 1;
                var i = bodyStart;
                for (; i < text.Length && depth > 0; i++) { if (text[i] == '{') depth++; else if (text[i] == '}') depth--; }
                var body = text[bodyStart..(i - 1)];
                var attrs = m.Groups["attrs"].Value;
                var objc = Regex.Match(attrs, "Name\\s*=\\s*\"(\\w+)\"");
                var d = new Decl(m.Groups["name"].Value, objc.Success ? objc.Groups[1].Value : m.Groups["name"].Value,
                    Regex.IsMatch(attrs, @"\[Protocol") && !Regex.IsMatch(attrs, @"\bModel\b"), new Dictionary<string, Sig>());
                foreach (Match e in Regex.Matches(body, "Export\\s*\\(\\s*\"([^\"]+)\"[^\\]]*\\]"))
                {
                    var rest = body[(e.Index + e.Length)..];
                    var decl = Regex.Match(rest, @"^\s*(?:\[[^\]]+\]\s*)*(?<ret>[\w<>,\s\[\]?]+?)\s+(?<name>\w+)\s*(?:\((?<ps>[^;]*)\)\s*;|\{\s*get;)");
                    if (!decl.Success) continue;
                    var isProp = !decl.Groups["ps"].Success;
                    var ps = isProp ? Array.Empty<string>() : SplitTop(decl.Groups["ps"].Value)
                        .Select(p => Regex.Replace(p, @"\[[^\]]*\]\s*", "").Trim()).Where(p => p.Length > 0)
                        .Select(p => Norm(p.Contains(' ') ? p[..p.LastIndexOf(' ')] : "<" + p + ">")).ToArray();
                    d.BySelector[e.Groups[1].Value] = new Sig(decl.Groups["name"].Value, Norm(decl.Groups["ret"].Value), isProp, ps);
                }
                list.Add(d);
            }
        }
        return list;
    }

    private static List<string> SplitTop(string s)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '<' || s[i] == '(') depth++;
            else if (s[i] == '>' || s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) { parts.Add(s[start..i]); start = i + 1; }
        }
        if (s[start..].Trim().Length > 0) parts.Add(s[start..]);
        return parts;
    }

    private static IEnumerable<string[]> Rows()
    {
        var text = File.ReadAllText(Path.Combine(Paths.NextRoot, "docs", "facade", "p1-bindings.md"));
        var start = text.IndexOf("## iOS", StringComparison.Ordinal);
        var next = text.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        var section = next < 0 ? text[start..] : text[start..next];
        return section.Split('\n').Where(l => Regex.IsMatch(l, @"^\| P\d "))
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries).Skip(1).SkipLast(1).ToArray());
    }

    private static readonly HashSet<string> Keywords = new() { "string", "bool", "int", "long", "double", "nint", "float" };

    private static IEnumerable<string> Problems(string[] row, List<Decl> decls)
    {
        var objc = row[2].Trim('`');
        var selector = row[3].Trim('`');
        var cell = row[4];
        if (cell.Count(c => c == '`') % 2 != 0) { yield return $"{objc} {selector}: unbalanced backticks in `{cell}`"; yield break; }
        var access = Regex.Match(cell, @"^`(?<owner>\w+)\.(?<member>\w+)(?:\((?<args>[^`]*)\))?`(?:\s*\(`(?<ret>[^`]+)`)?");
        if (!access.Success) { yield return $"{objc} {selector}: C# access does not start with a clean `Owner.Member(args)` span: {cell}"; yield break; }
        var decl = decls.FirstOrDefault(d => d.Objc == objc && d.BySelector.ContainsKey(selector));
        if (decl == null) { yield return $"{objc} {selector}: no generated signature"; yield break; }
        var sig = decl.BySelector[selector];
        var owner = access.Groups["owner"].Value;
        var expectedOwner = decl.IsProtocol ? "I" + decl.Objc : decl.Csharp;
        if (owner != expectedOwner) yield return $"{objc} {selector}: documented owner {owner}, generated owner is {expectedOwner}";
        if (access.Groups["member"].Value != sig.Name) yield return $"{objc} {selector}: documented member {access.Groups["member"].Value}, generated {sig.Name}";
        if (sig.IsProperty != !access.Groups["args"].Success) yield return $"{objc} {selector}: documented as {(access.Groups["args"].Success ? "method" : "property")}, generated as {(sig.IsProperty ? "property" : "method")}";
        if (access.Groups["args"].Success && !sig.IsProperty)
        {
            var args = SplitTop(access.Groups["args"].Value).Select(a => a.Trim()).ToList();
            if (args.Count != sig.ParamTypes.Length) yield return $"{objc} {selector}: documented {args.Count} argument(s), generated {sig.ParamTypes.Length}";
            else
            {
                for (var i = 0; i < args.Count; i++)
                {
                    var typeToken = Norm(args[i].Contains(' ') && !args[i].Contains('<') ? args[i][..args[i].IndexOf(' ')] : args[i]);
                    var isType = Keywords.Contains(typeToken) || (typeToken.Length > 0 && char.IsUpper(typeToken[0]) && !typeToken.Contains('"'));
                    if (isType && typeToken != sig.ParamTypes[i]) yield return $"{objc} {selector}: argument {i + 1} documented as {typeToken}, generated {sig.ParamTypes[i]}";
                }
            }
        }
        if (access.Groups["ret"].Success && Norm(access.Groups["ret"].Value) != sig.Return)
            yield return $"{objc} {selector}: documented type {access.Groups["ret"].Value}, generated {sig.Return}";
    }

    [Fact]
    public void EveryDocumentedCSharpAccessMatchesAGeneratedSignature()
    {
        var decls = Declarations();
        var rows = Rows().ToList();
        Assert.NotEmpty(rows);
        var problems = rows.SelectMany(r => Problems(r, decls)).ToList();
        Assert.True(problems.Count == 0, "doc C# access does not match the binding:\n" + string.Join("\n", problems));
    }

    [Fact]
    public void TheDocStatesTheGeneratedTypeOfEverySpanEntryPoint()
    {
        var text = File.ReadAllText(Path.Combine(Paths.NextRoot, "docs", "facade", "p1-bindings.md"));
        Assert.Contains("(`IBGSTransaction`)", text);
        Assert.Contains("(`IBGSSpan`)", text);
        Assert.Contains("(`IBGSSpan?`", text);
        Assert.Contains("(`IBGSBugseeExchangeFactory`)", text);
        Assert.DoesNotContain("(`BGSTransaction`)", text);
        Assert.DoesNotContain("(`BGSSpan`)", text);
    }
}
