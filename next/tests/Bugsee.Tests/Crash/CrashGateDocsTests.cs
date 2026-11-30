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
}
