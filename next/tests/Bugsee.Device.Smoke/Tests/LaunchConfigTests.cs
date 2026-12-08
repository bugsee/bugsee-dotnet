using System.Collections.Generic;
using SampleApp;
using Xunit;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>The sample's launch-argument parser (linked source). The harness must never be able to point the app at a real endpoint or hand it a token.</summary>
public class LaunchConfigTests
{
    [Fact]
    public void Parses_ios_style_arguments()
    {
        var c = LaunchConfig.FromArgs(new[] { "--scenario", "smoke", "--endpoint", "http://127.0.0.1:9000", "--nonce", "abc" });
        Assert.Equal("smoke", c.Scenario);
        Assert.Equal("http://127.0.0.1:9000", c.Endpoint);
        Assert.Equal("abc", c.Nonce);
        Assert.False(c.EndpointRejected);
    }

    [Theory]
    [InlineData("https://api.bugsee.com")]
    [InlineData("http://8.8.8.8:8196")]
    [InlineData("http://192.168.1.5.evil.example:8196")]
    [InlineData("http://172.32.0.1:8196")]
    [InlineData("http://0.0.0.0:8196")]
    [InlineData("http://127.0.0.1.evil.example:80")]
    [InlineData("not a url")]
    public void Non_loopback_endpoint_is_ignored_and_flagged(string endpoint)
    {
        var c = LaunchConfig.FromArgs(new[] { "--scenario", "smoke", "--endpoint", endpoint });
        Assert.Equal("http://127.0.0.1:8196", c.Endpoint);
        Assert.True(c.EndpointRejected);
    }

    [Theory]
    [InlineData("http://10.0.2.2:8196")]
    [InlineData("http://localhost:8196")]
    public void Loopback_aliases_are_accepted(string endpoint) =>
        Assert.Equal(endpoint, LaunchConfig.FromArgs(new[] { "--endpoint", endpoint }).Endpoint);

    [Theory]
    [InlineData("http://192.168.1.5:8196")]
    [InlineData("http://10.20.30.40:8231")]
    [InlineData("http://172.16.0.9:8231")]
    public void A_private_lan_ipv4_endpoint_is_accepted_for_the_physical_iphone(string endpoint) =>
        Assert.Equal(endpoint, LaunchConfig.FromArgs(new[] { "--endpoint", endpoint }).Endpoint);

    [Fact]
    public void A_token_argument_is_never_read()
    {
        var c = LaunchConfig.FromPairs(new[] { new KeyValuePair<string, string?>("token", "5e0d1a52-1111-4222-8333-444455556666"), new KeyValuePair<string, string?>("scenario", "smoke") });
        Assert.Equal(LaunchConfig.PlaceholderToken, "00000000-0000-0000-0000-000000000000");
        Assert.Equal("smoke", c.Scenario);
        Assert.DoesNotContain("5e0d1a52", System.Text.Json.JsonSerializer.Serialize(c));
    }

    [Fact]
    public void Unknown_and_empty_values_are_ignored()
    {
        var c = LaunchConfig.FromArgs(new[] { "--bogus", "x", "--scenario", "" });
        Assert.Null(c.Scenario);
    }

    [Theory]
    [InlineData("http://127.0.0.1:8196/__event", true)]
    [InlineData("http://127.0.0.1:8196/v2/sessions", true)]
    [InlineData("http://127.0.0.1:9/facade-dead-port", false)]
    [InlineData("http://127.0.0.1:81960/__event", false)]
    [InlineData("https://api.example.invalid/", false)]
    [InlineData(null, false)]
    public void The_harness_endpoint_is_recognised_so_the_app_can_keep_its_own_evidence_out_of_capture(string? url, bool expected) =>
        Assert.Equal(expected, LaunchConfig.FromArgs(new[] { "--endpoint", "http://127.0.0.1:8196" }).IsHarnessUrl(url));
}
