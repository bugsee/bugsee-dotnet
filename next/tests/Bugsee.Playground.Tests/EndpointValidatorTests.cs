using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class EndpointValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_means_the_Bugsee_cloud(string? raw)
    {
        var r = EndpointValidator.Validate(raw);
        Assert.True(r.Ok);
        Assert.Null(r.Endpoint);
    }

    [Theory]
    [InlineData("https://bugsee.example.com", "https://bugsee.example.com")]
    [InlineData("  https://bugsee.example.com/  ", "https://bugsee.example.com")]
    [InlineData("https://bugsee.example.com:8443", "https://bugsee.example.com:8443")]
    [InlineData("https://bugsee.example.com/proxy/", "https://bugsee.example.com/proxy")]
    [InlineData("http://localhost:8196", "http://localhost:8196")]
    [InlineData("http://127.0.0.1:8196", "http://127.0.0.1:8196")]
    [InlineData("http://127.0.0.2", "http://127.0.0.2")]
    [InlineData("http://[::1]:8196", "http://[::1]:8196")]
    [InlineData("http://10.0.2.2:8196", "http://10.0.2.2:8196")] // the Android emulator's alias of the host's loopback
    public void Accepted_endpoints_are_returned_trimmed_without_a_trailing_slash(string raw, string expected)
    {
        var r = EndpointValidator.Validate(raw);
        Assert.True(r.Ok, r.Message);
        Assert.Equal(expected, r.Endpoint);
        Assert.Null(r.Error);
    }

    [Theory]
    [InlineData("bugsee.example.com", EndpointError.NotAbsoluteUrl)]
    [InlineData("/just/a/path", EndpointError.NotAbsoluteUrl)]
    [InlineData("ftp://bugsee.example.com", EndpointError.UnsupportedScheme)]
    [InlineData("ws://bugsee.example.com", EndpointError.UnsupportedScheme)]
    [InlineData("http://bugsee.example.com", EndpointError.InsecureHttp)]
    [InlineData("http://192.168.1.5:8196", EndpointError.InsecureHttp)]
    [InlineData("http://localhost.example.com", EndpointError.InsecureHttp)]
    [InlineData("https://user:secret@bugsee.example.com", EndpointError.HasCredentials)]
    [InlineData("https://user@bugsee.example.com", EndpointError.HasCredentials)]
    [InlineData("http://user:secret@bugsee.example.com", EndpointError.HasCredentials)]
    [InlineData("https://bugsee.example.com?token=x", EndpointError.HasQueryOrFragment)]
    [InlineData("https://bugsee.example.com/#x", EndpointError.HasQueryOrFragment)]
    [InlineData("https://bugsee.example.com/v2", EndpointError.HasApiVersion)]
    [InlineData("https://bugsee.example.com/v2/", EndpointError.HasApiVersion)]
    [InlineData("https://bugsee.example.com/proxy/v1", EndpointError.HasApiVersion)]
    public void Rejected_endpoints_are_a_typed_failure_with_a_message(string raw, EndpointError error)
    {
        var r = EndpointValidator.Validate(raw);
        Assert.False(r.Ok);
        Assert.Null(r.Endpoint);
        Assert.Equal(error, r.Error);
        Assert.False(string.IsNullOrWhiteSpace(r.Message));
    }

    [Fact]
    public void A_credentials_failure_never_echoes_the_secret()
    {
        var r = EndpointValidator.Validate("https://user:secret@bugsee.example.com");
        Assert.DoesNotContain("secret", r.Message);
    }
}
