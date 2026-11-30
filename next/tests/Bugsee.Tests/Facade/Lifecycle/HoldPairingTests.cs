using System.IO;
using System.Linq;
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

    [Fact]
    public void TheShippedManifestAsksForTheHold()
    {
        var on = XDocument.Parse(File.ReadAllText(Manifest)).Descendants("meta-data").Any(e =>
            (string?)e.Attribute(A + "name") == HoldKey && (string?)e.Attribute(A + "value") == "true");
        Assert.True(on, "the facade releases the hold on every launch path, so the manifest must carry " + HoldKey + "=true");
    }

    [Fact]
    public void TheAndroidPlatformClassReallyCallsNotifyWrapperReady()
    {
        var src = NativeSource;
        Assert.Contains("DotNetWrapper.NotifyWrapperReady()", src);
        Assert.DoesNotContain("NotSupportedException", src);
    }
}
