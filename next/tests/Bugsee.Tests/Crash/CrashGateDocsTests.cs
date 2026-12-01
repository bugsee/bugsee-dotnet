using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class CrashGateDocsTests
{
    private static string Doc()
    {
        var path = Path.Combine(RepoPaths.NextRoot, "docs", "facade", "p7-crashgate.md");
        Assert.True(File.Exists(path), "docs/facade/p7-crashgate.md must exist: the design is documented first");
        return File.ReadAllText(path);
    }

    [Theory]
    [InlineData("CrashGateHook.Resolve")]
    [InlineData("CrashGateController")]
    [InlineData("BeforeLaunch")]
    [InlineData("AfterLaunch")]
    [InlineData("CrashGateEvidence.DeviceVerified")]
    [InlineData("libbugseecrashgate.so")]
    [InlineData("Verification status")]
    [InlineData("Not verified on any device")]
    public void TheDesignDocNamesTheHookAndTheVerificationStatus(string needle)
    {
        Assert.Contains(needle, Doc().Replace("**", ""));
    }

    [Theory]
    [InlineData("BGSCrashGate")]
    [InlineData("build-crashgate.sh")]
    [InlineData("a test keeps both in step")]
    [InlineData("xcrun clang")]
    public void TheDocDoesNotClaimIosNativeCodeThatDoesNotExist(string claim)
    {
        Assert.False(Directory.Exists(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.iOS.Bindings", "crashgate")), "the iOS native half exists now: update this test and the doc");
        Assert.DoesNotContain(claim, Doc().Replace("**", ""));
    }

    [Theory]
    [InlineData("iOS native half is deferred")]
    [InlineData("no native code behind it yet")]
    [InlineData("Linux x86_64 was not run natively")]
    [InlineData("scripts/test-crashgate-ndk.sh")]
    [InlineData("scripts/test-crashgate-linux-docker.sh")]
    [InlineData("FPE_INTDIV")]
    public void TheDocRecordsWhatWasRunAndHowToReproduceIt(string needle)
    {
        Assert.Contains(needle, Doc().Replace("**", ""));
    }

    [Fact]
    public void EveryScriptTheDocNamesExists()
    {
        foreach (var name in new[] { "test-crashgate-host.sh", "test-crashgate-linux-docker.sh", "test-crashgate-ndk.sh" })
        {
            Assert.True(File.Exists(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.Android.Bindings", "crashgate", "scripts", name)), name + " is missing");
        }
    }

    [Fact]
    public void NoBgcgPInvokeIsBoundToInternalWithoutAnIosNativeHalf()
    {
        var iosHalf = Directory.Exists(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.iOS.Bindings", "crashgate"));
        var src = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", "Crash", "CrashGateInterop.cs"));
        Assert.True(iosHalf || !src.Contains("__Internal"), "a __Internal bgcg_ import is resolved at iOS link time and fails the app link without native code");
    }

    [Theory]
    [InlineData("link time")]
    [InlineData("install-after-launch window")]
    public void TheDocStatesTheIosLinkRiskAndTheInstallWindow(string needle)
    {
        Assert.Contains(needle, Doc().Replace("**", ""));
    }

    [Fact]
    public void TheDocNoLongerClaimsTheMaskPolicyKeysOnThePlanAlone()
    {
        Assert.DoesNotContain("only adds them when the gate reports Active", Doc().Replace("**", ""));
    }
}
