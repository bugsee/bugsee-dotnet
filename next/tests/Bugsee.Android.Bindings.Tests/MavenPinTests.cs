using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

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
        Assert.Contains("BugseeVerifyAar", text);
        Assert.True(File.Exists(BuildProducts.CoreAar() + ".sha1"));
        Assert.True(File.Exists(BuildProducts.NdkAar() + ".sha1"));
    }

    // ---- independent pin (maven-pins.json): the build does not trust the origin to vouch for itself

    private static string PinsPath => Path.Combine(Paths.BindingDir, "maven-pins.json");

    private static JsonElement Pins() => JsonDocument.Parse(File.ReadAllText(PinsPath)).RootElement;

    [Fact]
    public void PinFileHasAnEntryForExactlyThePinnedVersionAndBothArtefacts()
    {
        var version = BuildProducts.PinnedSdkVersion();
        var versions = Pins().EnumerateObject().Where(p => !p.Name.StartsWith("_", StringComparison.Ordinal)).ToArray();
        Assert.True(versions.Any(v => v.Name == version),
            $"maven-pins.json has no entry for the pinned version {version} (versions.json android.sdk): download both AARs once and pin their SHA-256");
        Assert.True(versions.Length == 1, "maven-pins.json carries stale versions: " + string.Join(", ", versions.Select(v => v.Name)));
        var entry = versions.Single().Value;
        foreach (var coordinate in new[] { "core", "ndk" })
        {
            var artefact = BuildProducts.Coordinate(coordinate).Split(':')[1];
            Assert.True(entry.TryGetProperty(artefact, out var hash), $"no pin for {artefact} {version}");
            Assert.Matches("^[0-9a-f]{64}$", hash.GetString()!);
        }
        Assert.Equal(DeclaredArtefacts().OrderBy(x => x), entry.EnumerateObject().Select(p => p.Name).OrderBy(x => x));
    }

    [Fact]
    public void TheDownloadedArtefactsMatchThePins()
    {
        var version = BuildProducts.PinnedSdkVersion();
        foreach (var (name, path) in new[] { ("bugsee-android", BuildProducts.CoreAar()), ("bugsee-android-ndk", BuildProducts.NdkAar()) })
        {
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            Assert.Equal(Pins().GetProperty(version).GetProperty(name).GetString(), actual);
        }
    }

    [Fact]
    public void ADownloadIsOnlyMovedIntoPlaceAfterVerification()
    {
        var text = File.ReadAllText(Paths.Csproj);
        Assert.Contains("DestinationFileName=\"%(BugseeMavenAar.Identity)-$(_BugseeV).aar.partial\"", text);
        Assert.True(text.IndexOf("<BugseeVerifyAar", StringComparison.Ordinal) < text.IndexOf("<Move ", StringComparison.Ordinal),
            "the verification must come before the move into place");
        Assert.Contains("maven-pins.json", text);
    }

    private static (int exit, string output) FetchTarget(string cache, string? extraArgs = null)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet";
        var psi = new ProcessStartInfo(dotnet,
            $"msbuild \"{Paths.Csproj}\" -t:_BugseeFetchMaven -nologo -v:m -p:BugseeMavenCache=\"{cache}/\" {extraArgs}")
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = Paths.BindingDir,
        };
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(180_000), "msbuild timed out");
        return (p.ExitCode, stdout.Result + stderr.Result);
    }

    [Fact]
    public void ATruncatedCachedArtefactFailsWithARecoveryHintAndIsDeletedSoTheNextBuildHeals()
    {
        // Offline: the cache already holds both files at their final names, so the build never reaches the network.
        var cache = Path.Combine(Path.GetTempPath(), "bugsee-pin-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(cache);
        try
        {
            var version = BuildProducts.PinnedSdkVersion();
            var core = Path.Combine(cache, $"bugsee-android-{version}.aar");
            File.WriteAllBytes(core, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(cache, $"bugsee-android-ndk-{version}.aar"), new byte[] { 4 });
            var (exit, output) = FetchTarget(cache);
            Assert.NotEqual(0, exit);
            Assert.Contains("SHA-256 mismatch", output);
            Assert.Contains("run the build again", output);
            Assert.False(File.Exists(core), "the bad file must be deleted so the next build downloads afresh");
        }
        finally
        {
            try { Directory.Delete(cache, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void AVersionWithoutAPinIsRejectedEvenWhenTheFileIsCached()
    {
        var cache = Path.Combine(Path.GetTempPath(), "bugsee-pin-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(cache);
        try
        {
            File.WriteAllBytes(Path.Combine(cache, "bugsee-android-9.9.9.aar"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(cache, "bugsee-android-ndk-9.9.9.aar"), new byte[] { 2 });
            var (exit, output) = FetchTarget(cache, "-p:BugseeAndroidSdkVersion=9.9.9");
            Assert.NotEqual(0, exit);
            Assert.Contains("no SHA-256 pin", output);
        }
        finally
        {
            try { Directory.Delete(cache, true); } catch (IOException) { }
        }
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
