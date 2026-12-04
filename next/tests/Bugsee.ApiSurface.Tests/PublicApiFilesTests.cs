using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// Facade plan 4.1 and 5.2.1. Microsoft.CodeAnalysis.PublicApiAnalyzers makes the build fail (RS0016, warnings are errors) when a
/// public member is not declared, and (RS0017) when a declared one is gone. These tests guard the wiring the analyzer
/// needs, per package and per target framework, so the check cannot silently turn itself off:
/// the files exist where the project looks, they are sorted and free of duplicates (concurrent additions then merge
/// line by line), and the project really references the analyzer.
/// </summary>
public class PublicApiFilesTests
{
    public static TheoryData<string, string> PackageTfms() => PublicSurfaceTests.PackageTfms();

    private static string Dir(string package, string tfm) =>
        Path.Combine(ShippedPackages.NextRoot, "src", package, "PublicAPI", tfm);

    [Theory]
    [MemberData(nameof(PackageTfms))]
    public void ShippedAndUnshippedFilesExistForEveryTargetFramework(string package, string tfm)
    {
        Assert.True(File.Exists(Path.Combine(Dir(package, tfm), "PublicAPI.Shipped.txt")), "missing PublicAPI.Shipped.txt for " + tfm);
        Assert.True(File.Exists(Path.Combine(Dir(package, tfm), "PublicAPI.Unshipped.txt")), "missing PublicAPI.Unshipped.txt for " + tfm);
    }

    [Theory]
    [MemberData(nameof(PackageTfms))]
    public void FilesAreNullableEnabledSortedAndWithoutDuplicates(string package, string tfm)
    {
        foreach (var name in new[] { "PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt" })
        {
            var lines = File.ReadAllLines(Path.Combine(Dir(package, tfm), name));
            Assert.True(lines.Length > 0 && lines[0] == "#nullable enable", name + " must start with '#nullable enable'");
            var entries = lines.Skip(1).Where(l => l.Length > 0).ToList();
            Assert.Equal(entries.OrderBy(l => l, StringComparer.Ordinal).ToList(), entries);
            Assert.Equal(entries.Count, entries.Distinct().Count());
        }
    }

    public static TheoryData<string> Packages() => new(ShippedPackages.All.Select(p => p.Name));

    [Theory]
    [MemberData(nameof(Packages))]
    public void TheProjectReferencesTheAnalyzerAndFeedsItTheFilesOfItsTargetFramework(string package)
    {
        var csproj = File.ReadAllText(Path.Combine(ShippedPackages.NextRoot, "src", package, package + ".csproj"));
        csproj = Regex.Replace(csproj, "<!--.*?-->", string.Empty, RegexOptions.Singleline);
        Assert.Contains("Microsoft.CodeAnalysis.PublicApiAnalyzers", csproj);
        Assert.Contains("PublicAPI/$(TargetFramework)/PublicAPI.Shipped.txt", csproj);
        Assert.Contains("PublicAPI/$(TargetFramework)/PublicAPI.Unshipped.txt", csproj);
    }
}
