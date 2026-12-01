using System.IO;
using System.Linq;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// Source guards for the thin platform files (design rules 1, 6 and the privacy rule). The platform code only compiles for its
/// own target, so the host cannot run it; what the host can pin is its SHAPE: it exists, it hands every decision to the
/// Internal glue, it never posts work and never names a native message.
/// </summary>
public class PlatformCaptureFilesTests
{
    private static string Dir(string platform) => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", platform, "Facade", "Capture");

    private static string All(string platform)
        => string.Join("\n", Directory.Exists(Dir(platform)) ? Directory.GetFiles(Dir(platform), "*.cs").Select(File.ReadAllText) : new string[0]);

    [Theory]
    [InlineData("Android")]
    [InlineData("iOS")]
    public void ThePlatformFolderImplementsTheSeam(string platform)
    {
        var text = All(platform);
        Assert.Contains("partial void CreateCaptureNative", text);
        Assert.Contains(": INativeCapture", text);
        Assert.Contains("NativeLogGlue.Run", text);
        Assert.Contains("NativeNetworkGlue.Run", text);
        Assert.Contains("NativeBreadcrumbGlue.Run", text);
        Assert.Contains("NativeCaptureNames.BodyLimit", text);
    }

    [Theory]
    [InlineData("Android")]
    [InlineData("iOS")]
    public void ThePlatformFilesNeverPostWork(string platform)
    {
        var text = All(platform);
        Assert.NotEmpty(text);
        foreach (var token in new[] { "Task.Run", "ThreadPool", "new Thread", "new Handler", "RunOnUiThread", "InvokeOnMainThread", "BeginInvokeOnMainThread", "DispatchQueue", ".Post(", "Task.Delay", "Thread.Sleep", ".Wait(", ".Result" })
        {
            Assert.DoesNotContain(token, text);
        }
    }

    [Theory]
    [InlineData("Android")]
    [InlineData("iOS")]
    public void ThePlatformFilesNeverReadANativeMessage(string platform)
    {
        var text = All(platform);
        Assert.NotEmpty(text);
        Assert.DoesNotContain(".Message", text);
    }

    [Fact]
    public void TheIosNetworkFilterKeepsTheBuiltInRedactionFirst()
    {
        var text = All("iOS");
        Assert.Contains("DefaultNetworkSanitizer", text);
        Assert.Contains(".Sanitize(", text);
    }

    [Fact]
    public void TheAndroidNetworkFilterKeepsTheBuiltInRedactionFirst()
    {
        // Measured on a device: a native network filter replaces the SDK's redaction (Authorization reached the bundle unredacted).
        // Every Android network filter, the user's and the wrapper's own composite, must run the default sanitizer first.
        var text = All("Android");
        Assert.Contains("DefaultNetworkSanitizer", text);
        Assert.DoesNotContain("filter, null,", text);
    }

    [Fact]
    public void TheAndroidEntryWrappersCastLazilyInsideTheGlueGuard()
    {
        // `new AndroidXEntry(native)` runs as an ARGUMENT, before the glue's try. A cast there (a type-erased EventFilter handing over
        // an unexpected type) would throw out of a Java-invoked Filter and leave the event neither kept nor dropped. The cast must
        // happen on first property access, which is inside the glue.
        var text = File.ReadAllText(Path.Combine(Dir("Android"), "AndroidEntries.cs"));
        var ctors = System.Text.RegularExpressions.Regex.Matches(text, @"public Android\w+Entry\(Java\.Lang\.Object native\)\s*\{(?<body>[^}]*)\}");
        Assert.Equal(3, ctors.Count);
        foreach (System.Text.RegularExpressions.Match ctor in ctors)
        {
            Assert.DoesNotContain("JavaCast", ctor.Groups["body"].Value);
        }
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(text, "JavaCast<").Count);
    }
}
