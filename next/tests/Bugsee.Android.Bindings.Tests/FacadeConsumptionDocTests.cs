using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>
/// docs/facade/p1-bindings.md is what P2-P6 phase (b) reads to know what they may call. Every row must name a member that is
/// really bound (read from the generator's trimmed api.xml.fixed), and every facade addition must have a row.
/// </summary>
public class FacadeConsumptionDocTests
{
    private static string DocPath => Path.Combine(Paths.NextRoot, "docs", "facade", "p1-bindings.md");

    private static string[][] AndroidRows()
    {
        var text = File.ReadAllText(DocPath);
        var start = text.IndexOf("## Android", StringComparison.Ordinal);
        Assert.True(start >= 0, "section '## Android' missing from docs/facade/p1-bindings.md");
        var next = text.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        var section = next < 0 ? text[start..] : text[start..next];
        return section.Split('\n').Where(l => Regex.IsMatch(l, @"^\| P\d "))
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries).Skip(1).SkipLast(1).ToArray()).ToArray();
    }

    // | Module | Plan row | Java type | Member | C# access | Group |
    private static XElement? Find(string fullType)
    {
        foreach (var project in new[] { Path.Combine(Paths.BindingDir, "obj"), Path.Combine(Paths.NextRoot, "src", "Bugsee.Feedback.Android.Bindings", "obj") })
        {
            var api = Directory.GetFiles(project, "api.xml.fixed", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (api == null) continue;
            var i = fullType.LastIndexOf('.');
            var t = XDocument.Load(api).Root!.Elements("package").Where(p => (string)p.Attribute("name")! == fullType[..i])
                .SelectMany(p => p.Elements()).FirstOrDefault(e => (e.Name == "class" || e.Name == "interface") && (string)e.Attribute("name")! == fullType[(i + 1)..]);
            if (t != null) return t;
        }
        return null;
    }

    [Fact]
    public void EveryRowNamesAMemberThatIsReallyBound()
    {
        var rows = AndroidRows();
        Assert.NotEmpty(rows);
        foreach (var r in rows)
        {
            Assert.Equal(6, r.Length);
            var type = Find(r[2].Trim('`'));
            Assert.True(type != null, "type not bound: " + r[2]);
            var member = r[3].Trim('`');
            var ok = member == "<init>"
                ? type!.Elements("constructor").Any()
                : type!.Elements("method").Concat(type.Elements("field")).Any(m => (string)m.Attribute("name")! == member);
            Assert.True(ok, $"{r[2]}.{member} is documented but not bound");
            Assert.Matches(@"^[12]$", r[5]);
            Assert.True(r[4].Length > 3, "C# access missing: " + string.Join("|", r));
        }
    }

    public static readonly (string Type, string Member)[] Additions =
    {
        ("com.bugsee.library.Bugsee", "event"), ("com.bugsee.library.Bugsee", "trace"), ("com.bugsee.library.Bugsee", "notify"),
        ("com.bugsee.library.Bugsee", "getLaunchOptions"), ("com.bugsee.library.contracts.options.OptionsContainer", "toMap"),
        ("com.bugsee.library.DotnetManagedException", "<init>"),
        ("com.bugsee.library.Bugsee", "startTransaction"), ("com.bugsee.library.Bugsee", "startSpan"), ("com.bugsee.library.Bugsee", "getActiveSpan"),
        ("com.bugsee.library.contracts.performance.Span", "finish"), ("com.bugsee.library.contracts.performance.Span", "setStatus"),
        ("com.bugsee.library.contracts.performance.Transaction", "getName"), ("com.bugsee.library.contracts.performance.SpanStatus", "OK"),
        ("com.bugsee.library.Bugsee", "getAppearance"), ("com.bugsee.library.contracts.appearance.Appearance", "setColor"),
        ("com.bugsee.library.contracts.appearance.ReportAppearance", "TextColor"),
        ("com.bugsee.library.Bugsee", "captureViewHierarchy"), ("com.bugsee.library.Bugsee", "addSecureView"), ("com.bugsee.library.Bugsee", "removeSecureView"),
        ("com.bugsee.library.Bugsee", "addSecureWebView"), ("com.bugsee.library.Bugsee", "addSecureActivity"),
        ("com.bugsee.dotnet.feedback.FeedbackAccess", "show"), ("com.bugsee.dotnet.feedback.FeedbackAccess", "setListener"),
        ("com.bugsee.library.contracts.feedback.FeedbackListener", "onNewMessageSent"),
        ("com.bugsee.library.contracts.appearance.FeedbackAppearance", "BackgroundColor"),
        ("com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents", "BeforeFeedbackShown"),
    };

    [Fact]
    public void EveryFacadeAdditionHasARow()
    {
        var rows = AndroidRows().Select(r => (r[2].Trim('`'), r[3].Trim('`'))).ToHashSet();
        var missing = Additions.Where(a => !rows.Contains(a)).Select(a => a.Type + "." + a.Member).ToList();
        Assert.True(missing.Count == 0, "no row for: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheDocSaysWhichModuleConsumesWhatAndNamesTheHoldItems()
    {
        var text = File.ReadAllText(DocPath);
        foreach (var module in new[] { "P2", "P3", "P5", "P6" }) Assert.Contains("| " + module + " ", text);
        Assert.Contains("com.bugsee.wrapper-hold", text);
        Assert.Contains("notifyWrapperReady", text);
        Assert.Contains("Commit groups", text);
    }
}
