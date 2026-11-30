using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Bugsee.Android.Bindings.Tests;

/// <summary>Workbook 1.1.4 (no local repository, no snapshot), 1.2.2 (NDK artefact declared), 1.1 (one pin).</summary>
public class MavenPinTests
{
    private static XElement Project() => XDocument.Load(Paths.Csproj).Root!;

    private static string[] DeclaredArtefacts() =>
        Project().Descendants("BugseeMavenAar").Select(e => (string)e.Attribute("Include")!).ToArray();

    [Fact]
    public void NdkArtefactIsDeclaredNextToTheCore()
    {
        var declared = DeclaredArtefacts();
        var core = BuildProducts.Coordinate("core").Split(':')[1];
        var ndk = BuildProducts.Coordinate("ndk").Split(':')[1];
        Assert.Contains(core, declared);
        Assert.Contains(ndk, declared);
    }

    [Fact]
    public void BothArtefactsWereActuallyDownloadedAtThePinnedVersion()
    {
        Assert.True(File.Exists(BuildProducts.CoreAar()), "core AAR missing: " + BuildProducts.CoreAar());
        Assert.True(File.Exists(BuildProducts.NdkAar()), "NDK AAR missing: " + BuildProducts.NdkAar());
        // The NDK AAR is what carries the crash handler: assert it by content, not by name.
        using var zip = System.IO.Compression.ZipFile.OpenRead(BuildProducts.NdkAar());
        Assert.Contains(zip.Entries, e => e.FullName.StartsWith("jni/arm64-v8a/", StringComparison.Ordinal)
                                         && e.Name.Contains("crashpad-handler", StringComparison.Ordinal));
    }

    [Fact]
    public void VersionComesFromThePropertyNeverAsALiteral()
    {
        var text = File.ReadAllText(Paths.Csproj);
        Assert.Contains("$(BugseeAndroidSdkVersion)", text);
        Assert.DoesNotContain(BuildProducts.PinnedSdkVersion(), text);
        // and the property is the one versions.json is checked against by tests/Bugsee.Tests
        var props = XDocument.Load(Path.Combine(Paths.NextRoot, "build", "Versions.props")).Root!;
        Assert.Equal(BuildProducts.PinnedSdkVersion(), props.Descendants("BugseeAndroidSdkVersion").Single().Value);
    }

    [Fact]
    public void RepositoryIsMavenCentralAndNothingElse()
    {
        var repo = Project().Descendants("BugseeMavenRepository").Single().Value;
        Assert.Equal("https://repo1.maven.org/maven2", repo);
        var hosts = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Paths.Csproj), @"https?://([A-Za-z0-9.\-]+)")
            .Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x).ToArray();
        // schemas.microsoft.com is the MSBuild namespace, nothing else may appear
        Assert.Equal(new[] { "repo1.maven.org" }, hosts.Where(h => h != "schemas.microsoft.com").ToArray());
    }

    [Fact]
    public void DownloadsAreVerifiedAgainstTheRepositoryChecksum()
    {
        var text = File.ReadAllText(Paths.Csproj);
        Assert.Contains("BugseeVerifySha1", text);
        Assert.True(File.Exists(BuildProducts.CoreAar() + ".sha1"));
        Assert.True(File.Exists(BuildProducts.NdkAar() + ".sha1"));
    }

    // The two words are assembled so that this file does not contain them.
    private static readonly string LocalRepo = "maven" + "Local";
    private static readonly string Snapshot = "SNAP" + "SHOT";
    private static readonly string FileScheme = "file:" + "//";
    private static readonly string M2Dir = "/." + "m2";

    [Fact]
    public void NoLocalRepositoryResolutionAndNoSnapshotAnywhereInOurTree()
    {
        var offenders = Paths.OwnedFiles().Where(f =>
        {
            string text;
            try { text = File.ReadAllText(f); } catch { return false; }
            return text.Contains(LocalRepo, StringComparison.OrdinalIgnoreCase)
                   || text.Contains(Snapshot, StringComparison.Ordinal)
                   || text.Contains(FileScheme, StringComparison.OrdinalIgnoreCase)
                   || text.Contains(M2Dir, StringComparison.Ordinal);
        }).Select(f => Path.GetRelativePath(Paths.NextRoot, f)).ToArray();
        Assert.True(offenders.Length == 0, "local-repository or snapshot reference in: " + string.Join(", ", offenders));
    }
}
