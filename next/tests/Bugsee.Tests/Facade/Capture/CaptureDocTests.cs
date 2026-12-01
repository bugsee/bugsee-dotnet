using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The module document must describe phase (b) as built and keep an honest list of what no device has run.</summary>
public class CaptureDocTests
{
    private static string Doc() => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "docs", "facade", "capture.md"));

    [Fact]
    public void TheDocNoLongerSaysTheSeamImplementationsDoNotExist()
    {
        var doc = Doc();
        Assert.DoesNotContain("intentionally empty", doc);
        Assert.DoesNotContain("the seam implementations do not exist yet", doc);
    }

    [Theory]
    [InlineData("## Phase (b): the Android and iOS seam implementations")]
    [InlineData("AndroidCapture")]
    [InlineData("IosCapture")]
    [InlineData("NativeLogGlue")]
    [InlineData("NativeNetworkGlue")]
    [InlineData("NativeBreadcrumbGlue")]
    [InlineData("SubmitScope")]
    [InlineData("defaultNetworkSanitizer")]
    [InlineData("## HttpClient default decision")]
    public void TheDocDescribesWhatPhaseBBuilt(string needle) => Assert.Contains(needle, Doc());

    [Theory]
    [InlineData("Nothing in phase (b) has run on a device or a simulator")]
    [InlineData("Callback1")]
    [InlineData("fromWrapper")]
    [InlineData("breadcrumb data")]
    [InlineData("iOS short error")]
    [InlineData("NSUrlSessionHandler")]
    [InlineData("AndroidMessageHandler")]
    public void TheDocKeepsTheUnverifiedList(string needle) => Assert.Contains(needle, Doc());

    [Fact]
    public void TheDocNeverClaimsDeviceVerification()
    {
        var doc = Doc();
        Assert.DoesNotContain("verified on a device", doc.Replace("not verified on a device", "").Replace("Not verified on a device", ""));
        Assert.DoesNotContain("verified on device", doc.Replace("not verified on device", "").Replace("Not verified on device", ""));
    }

    [Fact]
    public void TheDocNoLongerSaysTheIosReasonIsPassedThroughUnchecked() =>
        Assert.DoesNotContain("passed through unchecked", Doc());

    [Fact]
    public void TheIosEntryCommentNoLongerSaysTheReasonPassesThrough()
    {
        var src = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "Facade", "Capture", "IosEntries.cs"));
        Assert.DoesNotContain("passes through as the SDK wrote it", src);
        Assert.DoesNotContain("are not mapped", src);
    }

    [Theory]
    [InlineData("`tests/Bugsee.Tests` 967")]
    [InlineData("`NativeCaptureNamesTests` (56)")]
    [InlineData("`NativeLogGlueTests` (20)")]
    [InlineData("`NativeNetworkGlueTests` (22)")]
    [InlineData("`NativeBreadcrumbGlueTests` (12)")]
    [InlineData("`tests/Bugsee.iOS.Bindings.Tests` 122 (0 skipped)")]
    public void TheDocTestEvidenceMatchesTheTree(string needle) => Assert.Contains(needle, Doc());

    [Fact]
    public void TheDocSaysThePlatformKeepAndDropLambdasAreUnguarded()
    {
        var doc = Doc();
        Assert.Contains("guarded by no test", doc);
        Assert.Contains("IosCapture.SetLogFilter", doc);
        Assert.Contains("callback.Run(entry)", doc);
    }
}
