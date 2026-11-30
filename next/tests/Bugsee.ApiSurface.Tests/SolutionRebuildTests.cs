using System.IO;
using System.Text.RegularExpressions;
using BugseePlugin.ApiSurface.Tests.Rules;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// The shipped android and ios assemblies must be ordered through ProjectReference items, which the solution build
/// de-duplicates with its own project instances. An in-project MSBuild task builds the same obj folders a second time
/// and collides with the solution's clean-and-build under Rebuild Solution (no-incremental): "Could not find a part of
/// the path .../obj/Release/net8.0-ios/Bugsee.GeneratedMSBuildEditorConfig.editorconfig".
/// </summary>
public class SolutionRebuildTests
{
    private static string Csproj => File.ReadAllText(Path.Combine(ShippedPackages.NextRoot, "tests", "Bugsee.ApiSurface.Tests", "Bugsee.ApiSurface.Tests.csproj"));

    [Fact]
    public void TheTestProjectDoesNotRunTheMsBuildTaskOverTheShippedProjects()
    {
        Assert.DoesNotMatch(new Regex(@"<MSBuild\s"), Csproj);
    }

    [Theory]
    [InlineData("Bugsee/Bugsee.csproj", "net8.0-android")]
    [InlineData("Bugsee/Bugsee.csproj", "net8.0-ios")]
    [InlineData("Bugsee.Maui/Bugsee.Maui.csproj", "net8.0-android")]
    [InlineData("Bugsee.Maui/Bugsee.Maui.csproj", "net8.0-ios")]
    [InlineData("Bugsee.Feedback/Bugsee.Feedback.csproj", "net8.0-android")]
    [InlineData("Bugsee.Feedback/Bugsee.Feedback.csproj", "net8.0-ios")]
    public void EveryMobileBuildIsAProjectReference(string project, string tfm)
    {
        var pattern = @"<ProjectReference Include=""\.\./\.\./src/" + Regex.Escape(project) + @"""[^>]*SetTargetFramework=""TargetFramework=" + Regex.Escape(tfm) + @"""[^>]*ReferenceOutputAssembly=""false""";
        Assert.Matches(new Regex(pattern), Csproj);
    }
}
