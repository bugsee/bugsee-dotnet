using System.Net;
using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class PlaygroundFiltersTests
{
    [Fact]
    public void RedactSecret_rewrites_a_secret_line_and_keeps_its_level()
    {
        var r = PlaygroundFilters.RedactSecret(new BugseeLogEvent("card SECRET 1234", BugseeLogLevel.Warning));
        Assert.Equal("[redacted]", r!.Text);
        Assert.Equal(BugseeLogLevel.Warning, r.Level);
    }

    [Fact]
    public void RedactSecret_passes_other_lines_untouched()
    {
        var e = new BugseeLogEvent("hello", BugseeLogLevel.Info);
        Assert.Same(e, PlaygroundFilters.RedactSecret(e));
    }

    [Fact]
    public void DropVerbose_drops_only_verbose()
    {
        Assert.Null(PlaygroundFilters.DropVerbose(new BugseeLogEvent("v", BugseeLogLevel.Verbose)));
        var e = new BugseeLogEvent("d", BugseeLogLevel.Debug);
        Assert.Same(e, PlaygroundFilters.DropVerbose(e));
    }

    [Theory]
    [InlineData("Authorization")]
    [InlineData("authorization")]
    public void RedactAuthorization_masks_the_header_in_any_casing(string name)
    {
        var e = new BugseeNetworkEventInfo("1") { Headers = new Dictionary<string, string> { [name] = "Bearer abc", ["Accept"] = "x" } };
        var r = PlaygroundFilters.RedactAuthorization(e)!;
        Assert.Equal("***", r.Headers![name]);
        Assert.Equal("x", r.Headers["Accept"]);
    }

    [Fact]
    public void RedactAuthorization_tolerates_missing_headers()
    {
        var e = new BugseeNetworkEventInfo("1");
        Assert.Same(e, PlaygroundFilters.RedactAuthorization(e));
    }

    [Theory]
    [InlineData("https://demo.pg.example/get?secret=1", true)]
    [InlineData("https://demo.pg.example/SECRET/x", true)]
    [InlineData("https://demo.pg.example/get", false)]
    [InlineData(null, false)]
    public void DropSecretUrl_drops_urls_containing_secret(string? url, bool dropped)
    {
        var e = new BugseeNetworkEventInfo("1") { Url = url };
        Assert.Equal(dropped, PlaygroundFilters.DropSecretUrl(e) == null);
    }
}

public class LogBurstTests
{
    [Fact]
    public void Burst_is_500_ordered_unique_lines_by_default()
    {
        var lines = LogBurst.Lines().ToArray();
        Assert.Equal(500, lines.Length);
        Assert.Equal("pg-burst-0", lines[0]);
        Assert.Equal("pg-burst-499", lines[^1]);
        Assert.Equal(500, lines.Distinct().Count());
    }

    [Fact]
    public void Burst_honours_a_count() => Assert.Equal(3, LogBurst.Lines(3).Count());
}

public class NetworkScenariosTests
{
    private static NetworkScenario S(string suffix) => NetworkScenarios.All.Single(s => s.Descriptor.Id == "capture.network." + suffix);

    [Fact]
    public void Ids_are_unique_and_under_capture_network()
    {
        var ids = NetworkScenarios.All.Select(s => s.Descriptor.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.All(ids, id => Assert.StartsWith("capture.network.", id));
    }

    [Fact]
    public void The_required_scenarios_exist()
    {
        foreach (var n in new[] { "get", "post-json", "post-form", "post-binary", "post-large", "post-no-content-type", "status-404", "status-500", "timeout", "dns-failure", "get-authorization", "get-secret-url" })
        {
            Assert.Contains(NetworkScenarios.All, s => s.Descriptor.Id == "capture.network." + n);
        }
    }

    [Theory]
    [InlineData("get", "GET", null)]
    [InlineData("post-json", "POST", "application/json")]
    [InlineData("post-form", "POST", "application/x-www-form-urlencoded")]
    [InlineData("post-binary", "POST", "application/octet-stream")]
    [InlineData("post-large", "POST", "application/json")]
    [InlineData("post-no-content-type", "POST", null)]
    public async Task Requests_have_the_expected_method_and_content_type(string id, string method, string? contentType)
    {
        var req = S(id).Build(new DemoApi());
        Assert.Equal(method, req.Method.Method);
        Assert.Equal(contentType, req.Content?.Headers.ContentType?.MediaType);
        if (method == "POST")
        {
            Assert.NotNull(req.Content);
            Assert.True((await req.Content!.ReadAsByteArrayAsync()).Length > 0);
        }
    }

    [Fact]
    public async Task The_large_post_exceeds_the_default_body_capture_limit()
    {
        var bytes = await S("post-large").Build(new DemoApi()).Content!.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100 * 1024);
    }

    [Theory]
    [InlineData("get", 200)]
    [InlineData("post-json", 200)]
    [InlineData("status-404", 404)]
    [InlineData("status-500", 500)]
    [InlineData("get-authorization", 200)]
    [InlineData("get-secret-url", 200)]
    public async Task Offline_the_scenarios_get_the_expected_status(string id, int status)
    {
        var s = S(id);
        using var http = new HttpClient(new DemoMockHandler());
        var r = await http.SendAsync(s.Build(new DemoApi()));
        Assert.Equal(status, (int)r.StatusCode);
    }

    [Fact]
    public void The_authorization_scenario_sends_the_header_and_the_secret_scenario_a_secret_url()
    {
        Assert.NotNull(S("get-authorization").Build(new DemoApi()).Headers.Authorization);
        Assert.Contains("secret", S("get-secret-url").Build(new DemoApi()).RequestUri!.Query);
    }

    [Fact]
    public async Task The_timeout_scenario_times_out_and_dns_failure_fails_offline()
    {
        var t = S("timeout");
        Assert.Equal(TimeSpan.FromSeconds(2), t.Timeout);
        using var http = new HttpClient(new DemoMockHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };
        await Assert.ThrowsAnyAsync<TaskCanceledException>(() => http.SendAsync(t.Build(new DemoApi())));
        using var http2 = new HttpClient(new DemoMockHandler());
        await Assert.ThrowsAsync<HttpRequestException>(() => http2.SendAsync(S("dns-failure").Build(new DemoApi())));
    }

    [Fact]
    public void Requests_follow_the_selected_mode()
    {
        Assert.Equal("httpbin.org", S("get").Build(new DemoApi(DemoApiMode.Online)).RequestUri!.Host);
        Assert.Equal("demo.pg.example", S("get").Build(new DemoApi()).RequestUri!.Host);
    }

    [Fact]
    public void Every_descriptor_shows_a_call_and_an_expectation()
    {
        Assert.All(NetworkScenarios.All, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Descriptor.CallText));
            Assert.False(string.IsNullOrWhiteSpace(s.Descriptor.Expect));
        });
    }
}
