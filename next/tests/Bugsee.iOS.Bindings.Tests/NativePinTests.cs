using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>The native binary is pinned in native.json. These tests tie that pin to the version pin
/// (build/Versions.props) and to the real github.com/bugsee/spm Package.swift of the tag.</summary>
public class NativePinTests
{
    private static JsonElement Pin() => JsonDocument.Parse(File.ReadAllText(Paths.BindingFile("native.json"))).RootElement;

    private static string PinString(string name) => Pin().GetProperty(name).GetString()!;

    private static string FixturePackageSwift() => File.ReadAllText(Path.Combine(Paths.Fixtures, "spm-Package.swift.7.2.0"));

    [Fact]
    public void NativeJsonVersionIsTheVersionPin()
    {
        var props = File.ReadAllText(Path.Combine(Paths.NextRoot, "build", "Versions.props"));
        var pinned = Regex.Match(props, "<BugseeIosSdkVersion>([^<]+)</BugseeIosSdkVersion>").Groups[1].Value;
        Assert.NotEmpty(pinned);
        Assert.Equal(pinned, PinString("sdkVersion"));
        Assert.Equal(pinned, PinString("packageSwiftTag"));
        Assert.EndsWith("/Bugsee-" + pinned + ".zip", PinString("zipUrl"));
    }

    [Fact]
    public void ChecksumIsTheOneInPackageSwiftOfThePinnedTag()
    {
        var swift = FixturePackageSwift();
        // The binaryTarget of the pinned tag: url and checksum together, so neither can drift alone.
        var m = Regex.Match(swift, "\\.binaryTarget\\(\\s*name:\\s*\"Bugsee\",\\s*url:\\s*\"([^\"]+)\",\\s*checksum:\\s*\"([0-9a-f]{64})\"", RegexOptions.Singleline);
        Assert.True(m.Success, "Package.swift fixture has no Bugsee binaryTarget");
        Assert.Equal(PinString("zipUrl"), m.Groups[1].Value);
        Assert.Equal(PinString("zipSha256"), m.Groups[2].Value);
    }

    [Fact]
    public void PackageSwiftFixtureIsTheFileOfTheTag()
    {
        // The fixture is a verbatim copy of Package.swift at tag 7.2.0. Its git blob id was read from the tag
        // (git rev-parse 7.2.0:Package.swift in a clone of github.com/bugsee/spm) and is recorded in native.json,
        // so an edited fixture no longer hashes to it.
        var bytes = File.ReadAllBytes(Path.Combine(Paths.Fixtures, "spm-Package.swift.7.2.0"));
        var header = Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0");
        var all = new byte[header.Length + bytes.Length];
        header.CopyTo(all, 0);
        bytes.CopyTo(all, header.Length);
        var blob = Convert.ToHexString(SHA1.HashData(all)).ToLowerInvariant();
        Assert.Equal(PinString("packageSwiftBlob"), blob);
    }

    [Fact]
    public void FetchScriptVerifiesTheChecksumBeforeUnpacking()
    {
        var script = Paths.ReadBinding("scripts/fetch-native.sh");
        var sha = script.IndexOf("shasum -a 256", StringComparison.Ordinal);
        var compare = script.IndexOf("checksum mismatch", StringComparison.Ordinal);
        var unzip = script.IndexOf("unzip ", StringComparison.Ordinal);
        Assert.True(sha > 0 && compare > sha && unzip > compare, "fetch-native.sh must hash, compare, and only then unzip");
        Assert.Contains("native.json", script);
        Assert.DoesNotContain("zipSha256=", script.Replace(" ", ""));
        Assert.DoesNotMatch("[0-9a-f]{64}", script);
    }

    [Fact]
    public void FetchScriptRejectsAZipWithTheWrongChecksum()
    {
        var bash = "/bin/bash";
        if (!File.Exists(bash))
        {
            return;
        }
        var dir = Directory.CreateTempSubdirectory("bugsee-fetch-test").FullName;
        try
        {
            var bogus = Path.Combine(dir, "bogus.zip");
            File.WriteAllText(bogus, "not the Bugsee zip");
            var psi = new ProcessStartInfo(bash) { RedirectStandardError = true, RedirectStandardOutput = true };
            psi.ArgumentList.Add(Paths.BindingFile("scripts/fetch-native.sh"));
            psi.ArgumentList.Add("--zip");
            psi.ArgumentList.Add(bogus);
            using var p = Process.Start(psi)!;
            var err = p.StandardError.ReadToEnd();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            Assert.NotEqual(0, p.ExitCode);
            Assert.Contains("checksum mismatch", err);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void NoNativeBinaryIsCommittedAndNativeIsIgnored()
    {
        Assert.Contains("native/", File.ReadAllLines(Paths.BindingFile(".gitignore")));
        var binary = new[] { ".a", ".dylib", ".so", ".zip", ".o", ".framework", ".xcframework" };
        foreach (var file in Directory.EnumerateFiles(Paths.Binding, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(Paths.Binding, file).Replace('\\', '/');
            if (rel.StartsWith("native/") || rel.StartsWith("bin/") || rel.StartsWith("obj/"))
            {
                continue; // git-ignored build/fetch output
            }
            Assert.DoesNotContain(binary, ext => rel.EndsWith(ext, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void CsprojReferencesBothNativeBinariesAndOnlyTheIosTarget()
    {
        var csproj = Regex.Replace(Paths.ReadBinding("Bugsee.iOS.Bindings.csproj"), "<!--.*?-->", string.Empty, RegexOptions.Singleline);
        Assert.Contains("<TargetFramework>net8.0-ios</TargetFramework>", csproj);
        Assert.DoesNotContain("TargetFrameworks", csproj);
        Assert.DoesNotContain("netstandard", csproj, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Xamarin", csproj, StringComparison.OrdinalIgnoreCase);
        Assert.Matches("<NativeReference Include=\"native/Bugsee.xcframework\">\\s*<Kind>Framework</Kind>", csproj);
        Assert.Matches("<NativeReference Include=\"native/BugseeGlue.xcframework\">\\s*<Kind>Static</Kind>\\s*<ForceLoad>true</ForceLoad>", csproj);
        Assert.Contains("$(BugseeIosDeploymentTarget)", csproj);
        // The pinned deployment target is never retyped here.
        Assert.DoesNotMatch("<SupportedOSPlatformVersion>\\d", csproj);
    }
}
