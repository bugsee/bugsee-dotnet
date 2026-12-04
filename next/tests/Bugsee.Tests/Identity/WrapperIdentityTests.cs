using System.Collections.Generic;
using System.IO;
using System.Linq;
using BugseePlugin.Internal.Identity;
using Xunit;

namespace BugseePlugin.Tests.Identity;

public class WrapperIdentityTests
{
    private static IEnumerable<KeyValuePair<string, object?>> Ctx(params (string, object?)[] items)
        => items.Select(i => new KeyValuePair<string, object?>(i.Item1, i.Item2));

    [Fact]
    public void TypeIsTheWorkingValue()
    {
        // Decided: the registered wrapper type is lowercase "dotnet".
        Assert.Equal("dotnet", WrapperIdentity.TypeString);
        Assert.Equal("dotnet", WrapperIdentity.Bootstrap("1.0").Type);
    }

    [Fact]
    public void TheIosLaunchOptionKeepsTheUpperCaseSpellingTheSdkRecognises()
    {
        // iOS compares wrapper_info.type with isEqualToString:@"DOTNET" (case sensitive); lowercase would silently
        // lose the SDK's .NET crash handling. The two spellings are deliberately different constants.
        Assert.Equal("DOTNET", BugseePlugin.Internal.Options.OptionKeys.WrapperInfoTypeDotNet);
        Assert.NotEqual(WrapperIdentity.TypeString, BugseePlugin.Internal.Options.OptionKeys.WrapperInfoTypeDotNet);
    }

    [Theory]
    [InlineData("dotnet", true)]
    [InlineData("DOTNET", false)]
    [InlineData("dotnet ", false)]
    [InlineData(" dotnet", false)]
    [InlineData("DotNet", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void NativeTypeSpellingMustMatchExactly(string? nativeCopy, bool expected)
    {
        Assert.Equal(expected, WrapperIdentity.IsSameTypeSpelling(nativeCopy));
    }

    [Fact]
    public void TheTypeStringIsSpelledInOnePlaceInManagedSources()
    {
        // Scoped to this task's folders; the integrated tree adds its own checks for the other layers.
        var hits = new[] { "Channel", "Identity", "Lifecycle" }
            .SelectMany(d => Directory.GetFiles(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", d), "*.cs", SearchOption.AllDirectories))
            .Where(f => File.ReadAllText(f).Contains("\"dotnet\""))
            .Select(Path.GetFileName).ToList();
        Assert.Equal(new[] { "WrapperIdentity.cs" }, hits);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingVersionAndBuildReadAsUnknownNeverEmpty(string? missing)
    {
        var id = WrapperIdentity.Create(missing, missing, null);
        Assert.Equal("unknown", id.Version);
        Assert.Equal("unknown", id.Build);
    }

    [Fact]
    public void RealValuesAreKept()
    {
        var id = WrapperIdentity.Create("1.2.3", "77", null);
        Assert.Equal("1.2.3", id.Version);
        Assert.Equal("77", id.Build);
    }

    [Fact]
    public void ContextKeepsStringsAndDropsEverythingElse()
    {
        var id = WrapperIdentity.Create("1", "1", Ctx(
            ("runtime", ".NET 8"), ("n", 5), ("flag", true), ("nothing", null),
            ("empty", ""), ("obj", new object()), ("", "x")));
        Assert.Equal(2, id.Context.Count);
        Assert.Equal(".NET 8", id.Context["runtime"]);
        Assert.Equal("", id.Context["empty"]);
        Assert.False(id.Context.ContainsKey("n"));   // dropped, not stringified
        Assert.False(id.Context.ContainsKey("flag"));
    }

    [Fact]
    public void NullContextIsAnEmptyMap()
    {
        Assert.Empty(WrapperIdentity.Create("1", "1", null).Context);
    }

    [Fact]
    public void RefinementReplacesAndKeepsTheType()
    {
        var boot = WrapperIdentity.Bootstrap("1.0");
        var refined = boot.Refine("1.0", "9", Ctx(("engine", "mono")));
        Assert.NotSame(boot, refined);
        Assert.Equal("9", refined.Build);
        Assert.Equal("mono", refined.Context["engine"]);
        Assert.Equal(boot.Type, refined.Type);
        // the old value is untouched
        Assert.Equal("unknown", boot.Build);
        Assert.Empty(boot.Context);
    }

    [Fact]
    public void HolderReplacesAtomicallyAndReturnsThePrevious()
    {
        var a = WrapperIdentity.Bootstrap("1");
        var b = a.Refine("1", "2", null);
        var holder = new IdentityHolder(a);
        Assert.Same(a, holder.Current);
        Assert.Same(a, holder.Replace(b));
        Assert.Same(b, holder.Current);
    }
}
