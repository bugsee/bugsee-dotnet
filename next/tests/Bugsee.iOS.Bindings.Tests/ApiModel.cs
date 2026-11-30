using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BugseePlugin.Bindings.iOS.Tests;

internal sealed record ApiMember(string Selector, bool IsStatic, bool IsProperty, bool HasSetter);

internal sealed record ApiType(string CSharpName, string ObjcName, bool IsInternal, IReadOnlyList<ApiMember> Members, IReadOnlyList<string> Fields);

internal sealed record ApiEnum(string Name, string Underlying, bool IsNative, bool IsFlags, IReadOnlyDictionary<string, long> Members);

/// <summary>A deliberately small reader for ApiDefinition*.cs / StructsAndEnums.cs: the files are hand-formatted
/// binding contracts, and what the tests need is the set of interfaces, their ObjC names and [Export] selectors.</summary>
internal static class ApiModel
{
    private static readonly string[] ApiFiles = { "ApiDefinition.cs", "ApiDefinition.OptionKeys.cs" };

    public static string[] ApiSources() => ApiFiles.Select(Paths.ReadBinding).ToArray();

    public static string StripComments(string text) => ObjcSource.StripComments(text);

    public static List<ApiType> Types()
    {
        var result = new List<ApiType>();
        foreach (var raw in ApiSources())
        {
            var text = StripComments(raw);
            foreach (Match m in Regex.Matches(text, @"(?<![\w.])interface\s+(\w+)\s*(?::\s*[\w,\s]+)?\{"))
            {
                var name = m.Groups[1].Value;
                var attrStart = LastIndexOfAny(text, m.Index, ';', '}', '{') + 1;
                var attrs = text.Substring(attrStart, m.Index - attrStart);
                var body = BraceBody(text, m.Index + m.Length);
                // Forward declaration of a bgen-generated I<Protocol> (no attributes, empty body): not a bound type.
                if (string.IsNullOrWhiteSpace(attrs) && string.IsNullOrWhiteSpace(body) && Regex.IsMatch(name, @"^I[A-Z]")) continue;
                var objc = Regex.Match(attrs, "Name\\s*=\\s*\"(\\w+)\"");
                result.Add(new ApiType(
                    name,
                    objc.Success ? objc.Groups[1].Value : name,
                    Regex.IsMatch(attrs, @"\[Internal\]"),
                    Members(body),
                    Regex.Matches(body, "Field\\s*\\(\\s*\"(\\w+)\"").Select(f => f.Groups[1].Value).ToList()));
            }
        }
        return result;
    }

    /// <summary>Names of the block (delegate) types declared in ApiDefinition.cs, with whether each is [Internal].</summary>
    public static Dictionary<string, bool> Delegates()
    {
        var text = StripComments(Paths.ReadBinding("ApiDefinition.cs"));
        return Regex.Matches(text, @"^(?<attrs>(?:\[[^\]]*\]\s*)*)delegate\s+\S+\s+(?<name>\w+)\s*\(", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["attrs"].Value.Contains("Internal"));
    }

    public static List<ApiEnum> Enums()
    {
        var text = StripComments(Paths.ReadBinding("StructsAndEnums.cs"));
        var list = new List<ApiEnum>();
        foreach (Match m in Regex.Matches(text, @"(?<attrs>(?:\[[^\]]*\]\s*)*)(?:internal|public)\s+enum\s+(?<name>\w+)\s*:\s*(?<type>\w+)\s*\{(?<body>[^}]*)\}"))
        {
            var members = new Dictionary<string, long>();
            foreach (var item in m.Groups["body"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = item.Split('=', 2, StringSplitOptions.TrimEntries);
                members[parts[0]] = Convert.ToInt64(parts[1]);
            }
            var attrs = m.Groups["attrs"].Value;
            list.Add(new ApiEnum(m.Groups["name"].Value, m.Groups["type"].Value, attrs.Contains("[Native]"), attrs.Contains("[Flags]"), members));
        }
        return list;
    }

    private static List<ApiMember> Members(string body)
    {
        var members = new List<ApiMember>();
        foreach (Match m in Regex.Matches(body, "Export\\s*\\(\\s*\"([^\"]+)\""))
        {
            var attrStart = LastIndexOfAny(body, m.Index, ';', '}', '{') + 1;
            var attrs = body.Substring(attrStart, m.Index - attrStart);
            var tail = body.Substring(m.Index + m.Length);
            // A property declaration reads: <type> <Name> { get; [set;] } before any ';' or '('.
            var prop = Regex.Match(tail, @"^[^;{(]*?\{\s*get;\s*(?<set>set;)?\s*\}");
            members.Add(new ApiMember(m.Groups[1].Value, attrs.Contains("[Static]"), prop.Success, prop.Success && prop.Groups["set"].Success));
        }
        return members;
    }

    /// <summary>Selectors an interface exposes, as the ObjC side names them (property setters included).</summary>
    public static (HashSet<string> Class, HashSet<string> Instance) Selectors(ApiType type)
    {
        var cls = new HashSet<string>();
        var inst = new HashSet<string>();
        foreach (var member in type.Members)
        {
            var set = member.IsStatic ? cls : inst;
            set.Add(member.Selector);
            if (member.HasSetter)
            {
                set.Add("set" + char.ToUpperInvariant(member.Selector[0]) + member.Selector.Substring(1) + ":");
            }
        }
        return (cls, inst);
    }

    public static JsonDocument Fixture() => JsonDocument.Parse(File.ReadAllText(Paths.BindingFile("native-surface.json")));

    private static int LastIndexOfAny(string text, int before, params char[] chars)
    {
        var i = text.LastIndexOfAny(chars, Math.Max(0, before - 1));
        return i;
    }

    private static string BraceBody(string text, int start)
    {
        var depth = 1;
        var i = start;
        for (; i < text.Length && depth > 0; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}') depth--;
        }
        return text.Substring(start, i - start - 1);
    }
}
