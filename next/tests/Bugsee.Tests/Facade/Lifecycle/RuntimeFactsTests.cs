using System.Linq;
using BugseePlugin.Internal.Facade.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>Facade plan A13 and A10: what the facade tells the identity, and the wrapper version.</summary>
public class RuntimeFactsTests
{
    [Fact]
    public void TheFactsAreStringsKeyedByNameAndMauiIsOmittedWhenAbsent()
    {
        var facts = RuntimeFacts.Collect(new FakeProbe { DotNetDescription = ".NET 8.0.1", MauiVersion = null, IsAot = true, IsDebug = false });
        Assert.Equal(".NET 8.0.1", facts["dotnet"]);
        Assert.Equal("aot", facts["runtime"]);
        Assert.Equal("release", facts["configuration"]);
        Assert.False(facts.ContainsKey("maui"));
    }

    [Fact]
    public void AMissingFactIsOmittedNotWrittenAsEmpty()
    {
        var facts = RuntimeFacts.Collect(new FakeProbe { DotNetDescription = null, IsAot = null, IsDebug = null });
        Assert.Empty(facts);
        Assert.DoesNotContain(RuntimeFacts.Collect(new FakeProbe { DotNetDescription = "  " }), p => string.IsNullOrWhiteSpace(p.Value));
    }

    [Fact]
    public void TheRealProbeKnowsTheDotNetVersionAndJitOnTheTestHost()
    {
        var facts = RuntimeFacts.Collect(SystemRuntimeProbe.Instance);
        Assert.Contains(".NET", facts["dotnet"]);
        Assert.Equal("jit", facts["runtime"]);
        Assert.All(facts, p => Assert.False(string.IsNullOrWhiteSpace(p.Value)));
    }

    [Theory]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("1.2.3+abcdef0", "1.2.3")]
    [InlineData("1.2.3-beta.1+abcdef0", "1.2.3-beta.1")]
    [InlineData("  2.0.0  ", "2.0.0")]
    [InlineData("", "unknown")]
    [InlineData("   ", "unknown")]
    [InlineData(null, "unknown")]
    public void TheWrapperVersionDropsTheBuildMetadata(string? raw, string expected)
    {
        Assert.Equal(expected, WrapperVersion.Normalize(raw));
    }

    [Fact]
    public void TheCurrentWrapperVersionIsNeverEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(WrapperVersion.Current));
    }
}
