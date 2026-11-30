using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>docs/facade/p1-bindings.md, iOS half: every row names a selector that is really bound, every addition has a row.</summary>
public class FacadeConsumptionDocTests
{
    private static string DocPath => Path.Combine(Paths.NextRoot, "docs", "facade", "p1-bindings.md");

    // | Module | Plan row | ObjC type | Selector | C# access | Group |
    private static string[][] IosRows()
    {
        var text = File.ReadAllText(DocPath);
        var start = text.IndexOf("## iOS", StringComparison.Ordinal);
        Assert.True(start >= 0, "section '## iOS' missing from docs/facade/p1-bindings.md");
        var next = text.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        var section = next < 0 ? text[start..] : text[start..next];
        return section.Split('\n').Where(l => Regex.IsMatch(l, @"^\| P\d "))
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries).Skip(1).SkipLast(1).ToArray()).ToArray();
    }

    private static bool Bound(string objcType, string selector)
    {
        if (objcType == "BGSNetFeedback")
        {
            var api = File.ReadAllText(Path.Combine(Paths.NextRoot, "src", "Bugsee.Feedback.iOS.Bindings", "ApiDefinition.cs"));
            return Regex.IsMatch(api, "Export\\s*\\(\\s*\"" + Regex.Escape(selector) + "\"");
        }
        var type = ApiModel.Types().SingleOrDefault(t => t.ObjcName == objcType);
        if (type == null) return false;
        var (cls, inst) = ApiModel.Selectors(type);
        return cls.Contains(selector) || inst.Contains(selector);
    }

    [Fact]
    public void EveryRowNamesASelectorThatIsReallyBound()
    {
        var rows = IosRows();
        Assert.NotEmpty(rows);
        foreach (var r in rows)
        {
            Assert.Equal(6, r.Length);
            Assert.True(Bound(r[2].Trim('`'), r[3].Trim('`')), $"{r[2]} {r[3]} is documented but not bound");
            Assert.Matches(@"^[12]$", r[5]);
            Assert.True(r[4].Length > 3, "C# access missing: " + string.Join("|", r));
        }
    }

    public static readonly (string Type, string Selector)[] Additions =
    {
        ("Bugsee", "event:params:"), ("Bugsee", "trace:value:"), ("Bugsee", "notifyWithTitle:body:severity:fields:urgent:"), ("Bugsee", "log:level:"),
        ("Bugsee", "addBreadcrumb:"), ("Bugsee", "logException:reason:domain:skipFrames:completion:"), ("Bugsee", "logUnhandledException:reason:completion:"),
        ("Bugsee", "startBlackout"), ("Bugsee", "endBlackout"), ("Bugsee", "isBlackout"), ("Bugsee", "getLaunchOptions"), ("Bugsee", "getHostLaunchOptions"),
        ("BGSNetBridge", "relaunchWithOptions:crashSignals:started:"),
        ("Bugsee", "startTransactionWithName:operation:"), ("Bugsee", "startTransactionWithName:operation:attributes:"),
        ("Bugsee", "startSpanWithOperation:description:"), ("Bugsee", "getActiveSpan"),
        ("BGSSpan", "setStatus:"), ("BGSSpan", "finishWithStatus:"), ("BGSTransaction", "isSampled"),
        ("BGSNetBridge", "captureViewHierarchy"), ("BGSNetBridge", "addSecureView:"), ("BGSNetBridge", "removeSecureView:"), ("BGSNetBridge", "addSecureWebView:"),
        ("BGSNetBridge", "setAppearanceValue:forName:"), ("BGSNetBridge", "appearanceValueForName:"),
        ("BGSNetFeedback", "ensureRegistered"), ("BGSNetFeedback", "isAvailable"), ("BGSNetFeedback", "show"), ("BGSNetFeedback", "setGreeting:"),
        ("BGSNetFeedback", "setHandlersReceived:sent:"),
    };

    [Fact]
    public void EveryFacadeAdditionHasARow()
    {
        var rows = IosRows().Select(r => (r[2].Trim('`'), r[3].Trim('`'))).ToHashSet();
        var missing = Additions.Where(a => !rows.Contains(a)).Select(a => a.Type + " " + a.Selector).ToList();
        Assert.True(missing.Count == 0, "no row for: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheDocListsTheThemePropertiesAndTheOpenItems()
    {
        var text = File.ReadAllText(DocPath);
        Assert.Contains("native-surface.json", text);
        Assert.Contains("Not verified", text);
        Assert.Contains("p1-requests.md", text);
    }
}
