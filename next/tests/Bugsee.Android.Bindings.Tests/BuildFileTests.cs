using System.IO;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>The wrapper compile in the csproj must work from a checkout path with spaces and on a Windows build host.</summary>
public class BuildFileTests
{
    private static string Csproj() => File.ReadAllText(Paths.Csproj);

    [Fact]
    public void EveryEntryOfTheJavacSourceListIsQuoted()
    {
        // javac splits @argfile contents on whitespace; quoting @"file" does not protect the entries inside it
        Assert.Contains("->'&quot;%(Identity)&quot;')", Csproj());
    }

    [Fact]
    public void TheJavacClasspathUsesTheHostPathSeparator()
    {
        var text = Csproj();
        Assert.Contains("[System.IO.Path]::PathSeparator", text);
        Assert.DoesNotContain("$(_AndroidJar):$(_CoreDir)", text);
    }
}
