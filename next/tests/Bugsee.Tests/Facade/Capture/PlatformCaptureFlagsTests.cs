using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// Pins the measured per-platform capture capability flags. The Android file only compiles for its own target, so the host
/// reads its source: flipping a flag silently reverts the P4 fixes (double log lines, duplicate HTTP records, doubled traces)
/// while every behavioural test, which runs against fakes, stays green. iOS must keep the seam defaults.
/// </summary>
public class PlatformCaptureFlagsTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, Path.Combine(parts)));

    private static string AndroidSource() => Read("src", "Bugsee", "Platforms", "Android", "Facade", "Capture", "AndroidCapture.cs");

    private static bool? Flag(string source, string name)
    {
        var m = Regex.Match(source, @"public\s+bool\s+" + name + @"\s*=>\s*(true|false)\s*;");
        return m.Success ? m.Groups[1].Value == "true" : (bool?)null;
    }

    [Theory]
    [InlineData("NativeFiltersExplicitLog", false)]
    [InlineData("NativeCapturesHttpClientTraffic", true)]
    [InlineData("NativeEchoesTraceToProcessLog", true)]
    public void TheAndroidCaptureFlagsKeepTheirMeasuredValues(string name, bool expected)
    {
        Assert.Equal(expected, Flag(AndroidSource(), name));
    }

    [Theory]
    [InlineData("NativeFiltersExplicitLog", "true")]
    [InlineData("NativeCapturesHttpClientTraffic", "false")]
    [InlineData("NativeEchoesTraceToProcessLog", "false")]
    public void TheSeamDefaultsAreTheIosValues(string name, string expected)
    {
        Assert.Matches(@"bool\s+" + name + @"\s*=>\s*" + expected + @"\s*;", Read("src", "Bugsee", "Internal", "Facade", "Capture", "INativeCapture.cs"));
    }

    [Theory]
    [InlineData("NativeFiltersExplicitLog")]
    [InlineData("NativeCapturesHttpClientTraffic")]
    [InlineData("NativeEchoesTraceToProcessLog")]
    public void TheIosCaptureDoesNotOverrideTheSeamDefaults(string name)
    {
        var dir = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "Facade", "Capture");
        foreach (var file in Directory.GetFiles(dir, "*.cs"))
        {
            Assert.DoesNotContain(name, File.ReadAllText(file));
        }
    }
}
