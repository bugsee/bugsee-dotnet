using System.IO;
using System.Linq;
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

    private static string Section(string doc, string heading)
    {
        var at = doc.IndexOf(heading, System.StringComparison.Ordinal);
        Assert.True(at >= 0, "no section " + heading);
        var rest = doc.Substring(at + heading.Length);
        var next = rest.IndexOf("\n## ", System.StringComparison.Ordinal);
        return next < 0 ? rest : rest.Substring(0, next);
    }

    [Theory]
    [InlineData("Bugsee.ext(Feedback.class)")]
    [InlineData("showFeedbackActivity")]
    [InlineData("setDefaultFeedbackGreeting")]
    [InlineData("setOnNewFeedbackListener")]
    [InlineData("+register")]
    [InlineData("+shared")]
    [InlineData("-setListener:")]
    [InlineData("BugseeTheme.shared")]
    [InlineData("KVC-free")]
    [InlineData("+[Bugsee captureViewHierarchy]")]
    public void TheNativeListsDoNotNameMembersTheCodeDoesNotUse(string stale)
    {
        var doc = Doc("p6-ui.md");
        Assert.DoesNotContain(stale, Section(doc, "## Native mapping"));
        Assert.DoesNotContain(stale, Section(doc, "## What phase (b) needs from P1"));
    }

    [Theory]
    [InlineData("FeedbackAccess.Show")]
    [InlineData("FeedbackAccess.SetGreeting")]
    [InlineData("FeedbackAccess.SetListener")]
    [InlineData("BGSNetFeedbackBridge.EnsureRegistered")]
    [InlineData("BGSNetFeedbackBridge.Show")]
    [InlineData("BGSNetFeedbackBridge.SetGreeting")]
    [InlineData("BGSNetFeedbackBridge.SetHandlers")]
    [InlineData("BGSNetBridge.SetAppearanceValue")]
    [InlineData("BGSNetBridge.GetAppearanceValue")]
    [InlineData("BGSNetBridge.CaptureViewHierarchy")]
    [InlineData("Bugsee.AddSecureView")]
    [InlineData("BGSNetBridge.AddSecureView")]
    public void TheNativeListsNameTheP1RowsThatWereUsed(string member)
    {
        var doc = Doc("p6-ui.md");
        Assert.Contains(member, Section(doc, "## Native mapping") + Section(doc, "## What phase (b) needs from P1"));
    }

    [Fact]
    public void TheSecureViewDeferralDoesNotClaimTheNativeCallIsMissing()
    {
        var doc = Doc("p6-ui.md");
        var deferred = Section(doc, "## Deferred");
        var line = deferred.Split('\n').First(l => l.Contains("BugseeSecureView"));
        Assert.DoesNotContain("not available", line);
        Assert.Contains("already bound", line);
    }

    [Theory]
    [InlineData("| L1 |")]
    [InlineData("| L3 |")]
    public void NoReaderRowPointsAtPhaseBWork(string row)
    {
        foreach (var line in Doc("p6-ui.md").Split('\n'))
        {
            if (line.StartsWith(row)) Assert.DoesNotContain("phase (b)", line);
        }
    }

    [Fact]
    public void NoDocumentNamesATypeThatDoesNotExist()
    {
        Assert.DoesNotContain("MauiTreeReader", Doc("p6-ui.md"));
        Assert.DoesNotContain("MauiTreeReader", Doc("p6-ui-requests.md"));
    }

    [Fact]
    public void TheIosHostWiringIsDescribedAsDone()
    {
        var requests = Doc("p6-ui-requests.md");
        Assert.DoesNotContain("iOS answers nil in production", requests);
        Assert.DoesNotContain("only this host-side call is missing", requests);
        Assert.Contains("IosViewHierarchySlot", requests);
    }

    [Fact]
    public void TheTestEvidenceMatchesACleanRun()
    {
        var evidence = Section(Doc("p6-ui.md"), "## Test evidence");
        Assert.Contains("`Bugsee.Tests` 1130 passed", evidence);
        Assert.DoesNotContain("1113", evidence);
        Assert.DoesNotContain("1108", evidence);
        Assert.Contains("`Bugsee.Maui.Tests` 40 passed", evidence);
        Assert.Contains("`Bugsee.ApiSurface.Tests` 149 passed", evidence);
        Assert.DoesNotContain("135 passed, 4 failed", evidence);
    }

    [Fact]
    public void TheMauiWorkloadParagraphCountsTheRunsTests()
    {
        var unverified = Section(Doc("p6-ui.md"), "## Unverified and open");
        Assert.Contains("`Bugsee.Maui.Tests` (40)", unverified);
        Assert.DoesNotContain("(37)", unverified);
    }

    [Fact]
    public void TheSurfaceResolverIsCarriedOnThisBranchSoTheSolutionRunIsGreen()
    {
        var doc = Doc("p6-ui.md");
        var line = Section(doc, "## Unverified and open").Split('\n').First(l => l.Contains("request 11"));
        Assert.Contains("df88679", line);
        Assert.Contains("b094bef", line);
        Assert.DoesNotContain("57e33d4", doc);
        Assert.DoesNotContain("aa1b010", doc);
        Assert.Contains("out-of-scope edit", line);
        Assert.Contains("carried", line);
        Assert.DoesNotContain("fail", line);
        Assert.DoesNotContain("until G0 resolves request 11", Section(doc, "## Test evidence"));
        Assert.Contains("11.", Doc("p6-ui-requests.md"));
    }

    [Fact]
    public void TheDebugStackOverflowIsFixedNotDeferred()
    {
        var doc = Doc("p6-ui.md");
        Assert.DoesNotContain("Not investigated in this change", doc);
        Assert.DoesNotContain("Debug-build stack overflow", doc);
        Assert.DoesNotContain("can also overflow its stack", doc);
        Assert.Contains("explicit stack", doc);
    }

    [Fact]
    public void TheFeedbackAvailabilityCheckIsDescribedAsWired()
    {
        var doc = Doc("p6-ui.md");
        var bullet = Section(doc, "## Unverified and open").Split('\n').First(l => l.Contains("Feedback registration"));
        Assert.Contains("IsAvailable", bullet);
        Assert.Contains("returns `false`", bullet);
    }

    [Fact]
    public void TheMauiPublicApiBulletNamesEachMemberOnce()
    {
        var bullet = Doc("p6-ui.md").Split('\n').First(l => l.StartsWith("- **MAUI package**"));
        var text = bullet + "\n" + Doc("p6-ui.md").Split('\n').SkipWhile(l => !l.StartsWith("- **MAUI package**")).Skip(1).First();
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "`UseBugsee`"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "`BugseeSecure`"));
    }

    [Fact]
    public void TheIosBlackoutInferenceIsListedAsUnverified()
    {
        var unverified = Section(Doc("p6-ui.md"), "## Unverified and open");
        Assert.Contains("IsBlackout", unverified);
        Assert.Contains("blackout", unverified);
    }

    [Theory]
    [InlineData("a3c0392")]
    [InlineData("bec8cef")]
    [InlineData("fce2fd6")]
    [InlineData("31664ba")]
    [InlineData("df88679")]
    [InlineData("b094bef")]
    [InlineData("08f6278")]
    [InlineData("2bb5f9a")]
    [InlineData("4c6ec9a")]
    [InlineData("a814a7b")]
    public void TheRedGreenTableListsEveryPair(string sha) => Assert.Contains(sha, Section(Doc("p6-ui.md"), "## Test evidence"));

    [Fact]
    public void TheRequestsDocRecordsTheOutOfScopeEditInsteadOfClaimingNothingWasTouched()
    {
        var requests = Doc("p6-ui-requests.md");
        Assert.DoesNotContain("P6 does not change this folder", requests);
        var item = requests.Split('\n').SkipWhile(l => !l.StartsWith("11.")).TakeWhile((l, i) => i == 0 || l.StartsWith("    ")).Aggregate((a, b) => a + b);
        Assert.Contains("out-of-scope edit", item);
        Assert.Contains("df88679", item);
        Assert.Contains("b094bef", item);
        Assert.DoesNotContain("Nothing below was changed by P6", requests);
        var header = requests.Split('\n')[2];
        Assert.Contains("items 4 and 11", header);
    }

    [Fact]
    public void AndroidFeedbackIsAvailableIsDocumentedAsAStaticPropertyNeverAMethod()
    {
        var doc = Doc("p6-ui.md");
        Assert.DoesNotContain("FeedbackAccess.IsAvailable()", doc);
        Assert.DoesNotContain("`IsAvailable()`, `Show()` (false when absent", doc);
        var row = doc.Split('\n').First(l => l.StartsWith("| `IFeedbackExtension`"));
        Assert.Contains("`FeedbackAccess.IsAvailable`", row.Split('|')[2]);
    }

    [Theory]
    [InlineData("p6-ui.md")]
    [InlineData("p6-ui-requests.md")]
    public void EveryCommitHashCitedIsAnAncestorOfHead(string file)
    {
        var hashes = System.Text.RegularExpressions.Regex.Matches(Doc(file), @"(?<![0-9A-Za-z.])(?=[0-9a-f]*[0-9])(?=[0-9a-f]*[a-f])[0-9a-f]{7}(?![0-9A-Za-z])")
            .Select(m => m.Value).Distinct().ToList();
        Assert.NotEmpty(hashes);
        var bad = hashes.Where(h => !IsAncestorOfHead(h)).ToList();
        Assert.True(bad.Count == 0, "not ancestors of HEAD: " + string.Join(", ", bad));
    }

    private static bool IsAncestorOfHead(string hash)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("git", $"merge-base --is-ancestor {hash} HEAD")
        {
            WorkingDirectory = RepoPaths.NextRoot, RedirectStandardError = true, RedirectStandardOutput = true,
        };
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode == 0;
    }

    [Fact]
    public void NoForeignCommitNoteRemains()
    {
        var doc = Doc("p6-ui.md");
        Assert.DoesNotContain("LogException", doc);
        Assert.DoesNotContain("19c74da", doc);
    }
}
