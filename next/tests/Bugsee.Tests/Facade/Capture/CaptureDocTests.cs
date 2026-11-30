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
}
