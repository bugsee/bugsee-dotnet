using System;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Options;

public class EndpointOptionTests
{
    [Theory]
    [InlineData("https://example.invalid", "https://example.invalid")]
    [InlineData("https://example.invalid/", "https://example.invalid")]
    [InlineData("http://127.0.0.1:9/api", "http://127.0.0.1:9/api")]
    [InlineData("  https://example.invalid/base/  ", "https://example.invalid/base")]
    [InlineData("https://example.invalid//", "https://example.invalid")]
    [InlineData("https://example.invalid/base//", "https://example.invalid/base")]
    public void AcceptsEndpointWithoutApiVersion(string input, string expected)
    {
        Assert.Equal(expected, EndpointOption.Normalize(input));
    }

    [Theory]
    [InlineData("https://example.invalid/v1")]
    [InlineData("https://example.invalid/api/v2/")]
    [InlineData("https://example.invalid/V10")]
    public void RefusesAnEndpointThatIncludesTheApiVersion(string input)
    {
        Assert.Throws<ArgumentException>(() => EndpointOption.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://example.invalid")]
    [InlineData("https://user:pass@example.invalid")]
    [InlineData("https://example.invalid/?token=abc")]
    [InlineData("https://example.invalid?")]
    [InlineData("https://example.invalid/#")]
    [InlineData("https://example.invalid/base#frag")]
    public void RefusesBadEndpointsWithoutEchoingThem(string input)
    {
        var ex = Assert.Throws<ArgumentException>(() => EndpointOption.Normalize(input));
        Assert.DoesNotContain("pass", ex.Message);
        Assert.DoesNotContain("token=abc", ex.Message);
    }

    [Fact]
    public void ItemsThatMerelyStartWithVAreNotVersions()
    {
        Assert.Equal("https://example.invalid/vault", EndpointOption.Normalize("https://example.invalid/vault"));
        Assert.Equal("https://example.invalid/v", EndpointOption.Normalize("https://example.invalid/v"));
    }
}
