using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Tests;

/// <summary>Workbook 1.1: one pin file, and a test that fails when a copy drifts.</summary>
public class VersionPinsTests
{
    private static readonly JsonElement Pins = JsonDocument
        .Parse(File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "versions.json"))).RootElement;

    private static string Prop(string name)
    {
        var props = XDocument.Load(Path.Combine(RepoPaths.NextRoot, "build", "Versions.props"));
        var el = props.Descendants(name).SingleOrDefault();
        Assert.True(el != null, $"{name} missing from build/Versions.props");
        return el!.Value.Trim();
    }

    [Fact]
    public void VersionsProps_matches_versions_json()
    {
        Assert.Equal(Pins.GetProperty("android").GetProperty("sdk").GetString(), Prop("BugseeAndroidSdkVersion"));
        Assert.Equal(Pins.GetProperty("android").GetProperty("gradlePlugin").GetString(), Prop("BugseeAndroidGradlePluginVersion"));
        Assert.Equal(Pins.GetProperty("android").GetProperty("minSdkVersion").GetInt32().ToString(), Prop("BugseeAndroidMinSdkVersion"));
        Assert.Equal(Pins.GetProperty("ios").GetProperty("sdk").GetString(), Prop("BugseeIosSdkVersion"));
        Assert.Equal(Pins.GetProperty("ios").GetProperty("deploymentTarget").GetString(), Prop("BugseeIosDeploymentTarget"));
    }

    [Fact]
    public void GlobalJson_sdk_matches_pin()
    {
        var global = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "global.json"))).RootElement;
        Assert.Equal(Pins.GetProperty("dotnet").GetProperty("sdk").GetString(), global.GetProperty("sdk").GetProperty("version").GetString());
    }

    [Fact]
    public void Library_target_frameworks_match_pin()
    {
        var csproj = XDocument.Load(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Bugsee.csproj"));
        var tfms = csproj.Descendants("TargetFrameworks").Single().Value.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var expected = Pins.GetProperty("dotnet").GetProperty("targetFrameworks").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expected, tfms);
    }

    /// <summary>The adopted native releases (docs/sdk-upgrade/7.7.0-7.2.0.md). A pin move edits this test together with the pins.</summary>
    [Fact]
    public void Pins_are_the_adopted_releases_Android_7_7_0_and_iOS_7_2_0()
    {
        var android = Pins.GetProperty("android");
        var ios = Pins.GetProperty("ios");
        Assert.Equal("7.7.0", android.GetProperty("sdk").GetString());
        Assert.Equal("7.7.0", android.GetProperty("feedbackSdk").GetString());
        Assert.Equal("7.7.0", Prop("BugseeAndroidSdkVersion"));
        Assert.Equal("7.7.0", Prop("BugseeAndroidFeedbackSdkVersion"));
        Assert.Equal("7.2.0", ios.GetProperty("sdk").GetString());
        Assert.Equal("7.2.0", ios.GetProperty("feedbackSdk").GetString());
        Assert.Equal("7.2.0", ios.GetProperty("feedbackSource").GetProperty("tag").GetString());
        Assert.Equal("7.2.0", Prop("BugseeIosSdkVersion"));
        Assert.Equal("7.2.0", Prop("BugseeIosFeedbackSdkVersion"));
    }

    [Fact]
    public void Pins_are_released_versions_at_or_above_the_floor()
    {
        foreach (var platform in new[] { "android", "ios" })
        {
            var p = Pins.GetProperty(platform);
            var pin = Version.Parse(p.GetProperty("sdk").GetString()!);
            var floor = Version.Parse(p.GetProperty("minimumSdk").GetString()!);
            Assert.True(pin >= floor, $"{platform} pin is below its floor");
            Assert.DoesNotMatch("SNAPSHOT|beta|-", p.GetProperty("sdk").GetString()!);
        }
    }

    /// <summary>Workbook 1.1.4: a released pin must never resolve from a local package repository.</summary>
    [Fact]
    public void No_tracked_build_file_enables_a_local_repository()
    {
        var pattern = new Regex(@"mavenLocal\s*\(|\.m2[/\\]repository|SNAPSHOT", RegexOptions.IgnoreCase);
        var exts = new[] { ".gradle", ".kts", ".csproj", ".props", ".targets", ".xml", ".json", ".properties", ".toml" };
        var offenders = Directory.EnumerateFiles(RepoPaths.NextRoot, "*", SearchOption.AllDirectories)
            .Where(f => exts.Contains(Path.GetExtension(f)))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.EndsWith("VersionPinsTests.cs"))
            .Where(f => pattern.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(RepoPaths.NextRoot, f))
            .ToList();
        Assert.True(offenders.Count == 0, "local repository or SNAPSHOT in: " + string.Join(", ", offenders));
    }
}
