using System.IO;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>P1 edited next/src/Bugsee/Platforms/iOS/BindingChannelNative.cs (G0/P2 file): the docs must say so,
/// and must not claim P1 touched only its own files.</summary>
public class OwnershipDocTests
{
    private static string Doc(string name) => File.ReadAllText(Path.Combine(Paths.NextRoot, "docs", "facade", name));

    [Fact]
    public void RequestsDocDoesNotClaimNoForeignEditAndListsBindingChannelNative()
    {
        var text = Doc("p1-requests.md");
        Assert.DoesNotContain("none was made", text);
        Assert.Contains("BindingChannelNative.cs", text);
        Assert.Contains("out-of-scope", text);
    }

    [Fact]
    public void BindingsDocListsTheOutOfScopeEditAndNoFalseBuildClaim()
    {
        var text = Doc("p1-bindings.md");
        Assert.Contains("BindingChannelNative.cs", text);
        Assert.Contains("out-of-scope", text);
        Assert.DoesNotContain("(114 tests)", text);
    }
}
