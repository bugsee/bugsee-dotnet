using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class BuildTimeConfigTests
{
    private const string Ios = "00000000-0000-4000-8000-0000000000A1";
    private const string Droid = "00000000-0000-4000-8000-0000000000B2";

    [Fact]
    public void Valid_tokens_are_normalised_and_the_endpoint_is_kept()
    {
        var c = BuildTimeConfig.Parse($"{{\"iosToken\":\"{Ios}\",\"androidToken\":\" {Droid} \",\"endpoint\":\"https://bugsee.example.com\"}}");
        Assert.Equal(Ios.ToLowerInvariant(), c.IosToken);
        Assert.Equal(Droid.ToLowerInvariant(), c.AndroidToken);
        Assert.Equal("https://bugsee.example.com", c.Endpoint);
        Assert.Equal(c.IosToken, c.TokenFor(PlaygroundPlatform.Ios));
        Assert.Equal(c.AndroidToken, c.TokenFor(PlaygroundPlatform.Android));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("{\"iosToken\":5,\"androidToken\":\"nope\",\"endpoint\":false}")]
    public void Garbage_yields_an_empty_config_and_never_throws(string? json)
    {
        var c = BuildTimeConfig.Parse(json);
        Assert.Equal(string.Empty, c.IosToken);
        Assert.Equal(string.Empty, c.AndroidToken);
        Assert.Equal(string.Empty, c.Endpoint);
        Assert.False(c.HasAnything);
    }

    [Fact]
    public void HasAnything_is_true_when_any_field_is_set() =>
        Assert.True(BuildTimeConfig.Parse($"{{\"iosToken\":\"{Ios}\"}}").HasAnything);
}
