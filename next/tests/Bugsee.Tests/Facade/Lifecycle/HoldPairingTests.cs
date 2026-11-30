using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>
/// The manifest half of the Android startup hold pairing. The behavioral half (launch releases the hold on every path) is
/// StartupHoldTests. Together: the shipped manifest asks for the hold, the facade releases it on every launch path, and the
/// platform class makes the real native call (a throw or a comment there would leave recordings black forever).
/// </summary>
public class HoldPairingTests
{
    private const string HoldKey = "com.bugsee.wrapper-hold";
    private static readonly XNamespace A = "http://schemas.android.com/apk/res/android";

    private static string Manifest => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.Android.Bindings", "Native", "AndroidManifest.xml");

    private static string NativeSource => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "Android", "AndroidWrapperNative.cs"));

    [Fact(Skip = "The hold stays OFF in the shipped manifest until phase (b) adds the Android CreateLifecycleNative seam that releases it; unskip together with PhaseB_TheAndroidRuntimeSeamIsAvailableAndForwardsTheRelease.")]
    public void TheShippedManifestAsksForTheHold()
    {
        var on = XDocument.Parse(File.ReadAllText(Manifest)).Descendants("meta-data").Any(e =>
            (string?)e.Attribute(A + "name") == HoldKey && (string?)e.Attribute(A + "value") == "true");
        Assert.True(on, "the facade releases the hold on every launch path, so the manifest must carry " + HoldKey + "=true");
    }

    [Fact]
    public void TheManifestCommentKeepsTheExampleMetaDataLine()
    {
        var comments = string.Join("\n", XDocument.Parse(File.ReadAllText(Manifest)).DescendantNodes().OfType<XComment>().Select(c => c.Value));
        Assert.Contains("<meta-data android:name=\"" + HoldKey + "\" android:value=\"true\" />", comments);
        Assert.DoesNotContain("shipping\n", comments.Replace("\r", ""));
    }

    [Fact]
    public void TheNativeSourceCommentDoesNotClaimTheHoldIsOn()
    {
        Assert.DoesNotContain("hold is ON", NativeSource);
        Assert.Contains("hold is OFF", NativeSource);
    }

    [Fact]
    public void TheReadmeDecisionsTableIsOwnedByG0()
    {
        var readme = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "README.md"));
        Assert.DoesNotContain("no production Android lifecycle seam (phase b)", readme);
    }

    [Fact]
    public void TheAndroidPlatformClassReallyCallsNotifyWrapperReady()
    {
        var src = NativeSource;
        Assert.Contains("DotNetWrapper.NotifyWrapperReady()", src);
        Assert.DoesNotContain("NotSupportedException", src);
    }

    // ---- the production half: the Android runtime must really release (guard + phase b contract)

    private static string AndroidFacadeDir => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "Android", "Facade");

    /// <summary>
    /// True when the sources contain an Android lifecycle seam: a CreateLifecycleNative implementation whose class reports
    /// IsAvailable => true and whose ReleaseStartupHold forwards to AndroidPlatformHost. Comments and strings do not count.
    /// </summary>
    internal static bool AndroidSeamReleasesTheHold(string dir) =>
        Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(s => s is "obj" or "bin"))
            .Select(f => Strip(File.ReadAllText(f)))
            .Any(t => Regex.IsMatch(t, @"CreateLifecycleNative\s*\(")
                && Regex.IsMatch(t, @"IsAvailable\s*=>\s*true")
                && Regex.IsMatch(t, @"ReleaseStartupHold\s*\(\s*\)\s*=>\s*AndroidPlatformHost\s*\.\s*Instance\s*\.\s*ReleaseStartupHold\s*\(\s*\)"));

    private static string Strip(string src) =>
        Regex.Replace(src, @"//[^\n]*|/\*.*?\*/|""(?:[^""\\\n]|\\.)*""", " ", RegexOptions.Singleline);

    [Fact]
    public void TheHoldIsNeverOnWhileNoAndroidSeamReleasesIt()
    {
        var on = XDocument.Parse(File.ReadAllText(Manifest)).Descendants("meta-data").Any(e =>
            (string?)e.Attribute(A + "name") == HoldKey && (string?)e.Attribute(A + "value") == "true");
        Assert.True(!on || AndroidSeamReleasesTheHold(AndroidFacadeDir),
            "the manifest carries " + HoldKey + "=true but no Android lifecycle seam releases it: every recording would be black forever");
    }

    [Fact]
    public void TheSeamGuardCanFail()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.False(AndroidSeamReleasesTheHold(dir));
            var good = "partial class R { partial void CreateLifecycleNative(ref INativeLifecycle? n) { n = new L(); } }\n"
                + "class L { public bool IsAvailable => true; public bool ReleaseStartupHold() => AndroidPlatformHost.Instance.ReleaseStartupHold(); }";
            File.WriteAllText(Path.Combine(dir, "A.cs"), good);
            Assert.True(AndroidSeamReleasesTheHold(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), good.Replace("IsAvailable => true", "IsAvailable => false"));
            Assert.False(AndroidSeamReleasesTheHold(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), good.Replace("AndroidPlatformHost.Instance.ReleaseStartupHold()", "true"));
            Assert.False(AndroidSeamReleasesTheHold(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), "// " + good.Replace("\n", "\n// "));
            Assert.False(AndroidSeamReleasesTheHold(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact(Skip = "Phase (b) has not started: no Android CreateLifecycleNative implementation exists, so the Android runtime gets NeutralLifecycle (IsAvailable=false, release is a no-op). Unskip when Platforms/Android/Facade/Lifecycle adds the seam.")]
    public void PhaseB_TheAndroidRuntimeSeamIsAvailableAndForwardsTheRelease()
    {
        Assert.True(AndroidSeamReleasesTheHold(AndroidFacadeDir),
            "an Android CreateLifecycleNative seam with IsAvailable => true and ReleaseStartupHold() => AndroidPlatformHost.Instance.ReleaseStartupHold() must exist");
    }
}
