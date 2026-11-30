using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Bugsee.Build.Tests;

public class PackagePinTests
{
    private static string Version(string csproj, string package)
    {
        var text = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, csproj));
        var m = Regex.Match(text, "Include=\"" + Regex.Escape(package) + "\"[^>]*Version=\"([^\"]+)\"");
        Assert.True(m.Success, package + " not referenced in " + csproj);
        return m.Groups[1].Value;
    }

    [Fact]
    public void Microsoft_Build_Utilities_Core_is_pinned_to_one_version_in_the_library_and_the_tests()
    {
        // The version lives in two project files (no shared Directory.Packages.props yet); this fails on drift.
        Assert.Equal(Version("src/Bugsee.Build/Bugsee.Build.csproj", "Microsoft.Build.Utilities.Core"),
                     Version("tests/Bugsee.Build.Tests/Bugsee.Build.Tests.csproj", "Microsoft.Build.Utilities.Core"));
    }

    [Fact]
    public void The_test_framework_packages_match_the_main_test_project()
    {
        foreach (var p in new[] { "Microsoft.NET.Test.Sdk", "xunit", "xunit.runner.visualstudio" })
        {
            Assert.Equal(Version("tests/Bugsee.Tests/Bugsee.Tests.csproj", p), Version("tests/Bugsee.Build.Tests/Bugsee.Build.Tests.csproj", p));
        }
    }
}
