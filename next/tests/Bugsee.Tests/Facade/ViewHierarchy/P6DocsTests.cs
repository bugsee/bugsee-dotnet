using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>docs/facade/p6-ui.md must say what the code is: the phase, the state of every row, the evidence and each deferred item with its reason.</summary>
public class P6DocsTests
{
    private static string Doc(string name) => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "docs", "facade", name));

    [Fact]
    public void TheDocumentIsPhaseB() => Assert.DoesNotContain("phase (a)", Doc("p6-ui.md").Split('\n')[0] + Doc("p6-ui.md").Split('\n')[2]);

    [Theory]
    [InlineData("| K3 |")]
    [InlineData("| M1 |")]
    public void NoRowDoneInPhaseBIsMarkedNotStarted(string row)
    {
        foreach (var line in Doc("p6-ui.md").Split('\n'))
        {
            if (line.StartsWith(row)) Assert.DoesNotContain("not started", line);
        }
    }

    [Theory]
    [InlineData("p6-ui.md", "needs an iOS equivalent")]
    [InlineData("p6-ui.md", "`BugseeFeedback.MessageSent` is not written")]
    [InlineData("p6-ui.md", "`UseBugsee()` should call it")]
    [InlineData("p6-ui.md", "`Bugsee.Maui.Tests` 3 passed")]
    [InlineData("p6-ui-requests.md", "iOS still answers nil in production")]
    public void NoStaleStatement(string file, string stale) => Assert.DoesNotContain(stale, Doc(file));

    [Theory]
    [InlineData("bfaa171")]
    [InlineData("0fdba92")]
    [InlineData("e6c6787")]
    [InlineData("7ef9a01")]
    [InlineData("311bed6")]
    [InlineData("a8d5120")]
    public void TheEvidenceHasTheRedGreenPairs(string sha) => Assert.Contains(sha, Doc("p6-ui.md"));

    [Theory]
    [InlineData("ViewProbe")]
    [InlineData("BugseeSecureView")]
    [InlineData("RegisterRoot")]
    [InlineData("BugseeFeedback.Register()")]
    public void EveryDeferredItemIsListedWithAReason(string item)
    {
        var doc = Doc("p6-ui.md");
        var at = doc.IndexOf("## Deferred", System.StringComparison.Ordinal);
        Assert.True(at >= 0, "no Deferred section");
        var section = doc.Substring(at);
        var next = section.IndexOf("\n## ", 3, System.StringComparison.Ordinal);
        if (next > 0) section = section.Substring(0, next);
        Assert.Contains(item, section);
        Assert.Contains("Reason", section);
    }

    [Fact]
    public void TheProbeRequestIsExplicit() => Assert.Contains("ViewProbe", Doc("p6-ui-requests.md").Replace("Java `ViewProbe`", "").Replace("p6-ui.md", ""));
}
