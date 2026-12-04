using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Phase (b) is implemented but nothing is verified on a device: the docs and XML docs must say exactly that.</summary>
public class PhaseBDocTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, Path.Combine(parts)));

    private static readonly string Doc = Read("docs", "facade", "p3-data.md");

    [Theory]
    [InlineData("Platforms/Android/Facade/Data/AndroidNativeData.cs")]
    [InlineData("Platforms/Android/Facade/Privacy/AndroidNativePrivacy.cs")]
    [InlineData("Platforms/Android/Facade/Performance/AndroidNativePerformance.cs")]
    [InlineData("Platforms/iOS/Facade/Data/IosNativeData.cs")]
    [InlineData("Platforms/iOS/Facade/Privacy/IosNativePrivacy.cs")]
    [InlineData("Platforms/iOS/Facade/Performance/IosNativePerformance.cs")]
    [InlineData("Internal/Facade/Data/NativeDataMarshal.cs")]
    [InlineData("Internal/Facade/Performance/SpanSessionTracker.cs")]
    public void EveryPhaseBFileIsNamedInTheDocAndExists(string path)
    {
        Assert.Contains(path, Doc);
        Assert.True(File.Exists(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", path)), path);
    }

    [Fact]
    public void TheDocNoLongerSaysPhaseAOnly()
    {
        Assert.DoesNotContain("**Phase (a) only**", Doc);
        Assert.DoesNotContain("wait for the bindings (module P1)", Doc);
    }

    [Fact]
    public void TheDocStatesThatNothingIsVerifiedOnADevice()
    {
        Assert.Contains("## Not verified", Doc);
        Assert.Contains("Nothing in phase (b) has been run on a device or an emulator", Doc);
        Assert.DoesNotContain("verified on a device.", Doc.Replace("not verified on a device.", "").Replace("Not verified on a device.", "").Replace("Nothing in phase (b) has been run on a device or an emulator", ""));
    }

    [Fact]
    public void TheBreadcrumbFactoryOrderIsTheOneTheAdapterUses()
    {
        Assert.DoesNotContain("(factory signature to confirm)", Doc);
        Assert.Contains("createBreadcrumb(long ts, String category, String message, Breadcrumb.Level, String type, Map data)", Doc);
    }

    [Theory]
    [InlineData("Platforms/Android/Facade/Privacy/BugseeSecureViews.Android.cs")]
    [InlineData("Platforms/iOS/Facade/Privacy/BugseeSecureViews.iOS.cs")]
    public void TheSecureViewForwardersDoNotClaimToBeUnwired(string path)
    {
        var text = Read("src", "Bugsee", path);
        Assert.DoesNotContain("Until the native seam is wired", text);
        Assert.DoesNotContain("these return <c>false</c> and do nothing", text);
    }

    [Fact]
    public void TheNotVerifiedListNamesTheAssumptionsOfPhaseB()
    {
        Assert.Contains("default notify severity", Doc);
        Assert.Contains("breadcrumb type `manual`", Doc);
        Assert.Contains("IosPlatformHost.EnsureStarted", Doc);
        Assert.Contains("NSNull", Doc);
    }
}
