using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class DemoApiTests
{
    [Fact]
    public void Defaults_to_the_offline_mock()
    {
        var api = new DemoApi();
        Assert.Equal(DemoApiMode.Offline, api.Mode);
        Assert.Equal("https://demo.pg.example/get", api.Url("/get").ToString());
        Assert.IsType<DemoMockHandler>(api.CreateInnerHandler());
    }

    [Fact]
    public void Online_mode_uses_a_neutral_public_host_and_a_real_handler()
    {
        var api = new DemoApi(DemoApiMode.Online);
        Assert.Equal("https://httpbin.org/status/404", api.Url("status/404").ToString());
        Assert.IsNotType<DemoMockHandler>(api.CreateInnerHandler());
    }

    [Fact]
    public void The_shared_instance_is_stable_and_starts_offline()
    {
        Assert.Same(DemoApi.Shared, DemoApi.Shared);
        Assert.Equal(DemoApiMode.Offline, DemoApi.Shared.Mode);
    }

    [Fact]
    public void Toggling_the_mode_switches_the_host()
    {
        var api = new DemoApi { Mode = DemoApiMode.Online };
        Assert.Equal("httpbin.org", api.Host);
        api.Mode = DemoApiMode.Offline;
        Assert.Equal("demo.pg.example", api.Host);
    }

    [Fact]
    public void No_demo_host_is_a_Bugsee_host()
    {
        foreach (var h in new[] { DemoApi.OfflineHost, DemoApi.OnlineHost, DemoApi.DnsFailureHost })
        {
            Assert.DoesNotContain("bugsee", h, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(DemoApi.DnsFailureHost, DemoApi.DnsFailureUrl.Host);
    }
}

public class DemoMockHandlerTests
{
    private static HttpClient Client() => new(new DemoMockHandler());
    private static Uri U(string path) => new DemoApi().Url(path);

    [Fact]
    public async Task Get_returns_json_describing_the_request()
    {
        var r = await Client().GetAsync(U("/get"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("application/json", r.Content.Headers.ContentType?.MediaType);
        var doc = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("GET", doc.GetProperty("method").GetString());
        Assert.Equal("https://demo.pg.example/get", doc.GetProperty("url").GetString());
    }

    [Theory]
    [InlineData(200)]
    [InlineData(404)]
    [InlineData(418)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Status_route_returns_that_code(int code)
    {
        var r = await Client().GetAsync(U($"/status/{code}"));
        Assert.Equal(code, (int)r.StatusCode);
    }

    [Fact]
    public async Task Post_echoes_json_body_and_content_type()
    {
        var r = await Client().PostAsync(U("/post"), new StringContent("{\"a\":1}", Encoding.UTF8, "application/json"));
        var doc = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POST", doc.GetProperty("method").GetString());
        Assert.Equal("application/json", doc.GetProperty("contentType").GetString());
        Assert.Equal("{\"a\":1}", doc.GetProperty("data").GetString());
        Assert.Equal(7, doc.GetProperty("length").GetInt32());
    }

    [Fact]
    public async Task Post_echoes_form_fields()
    {
        var form = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("k", "v") });
        var doc = await (await Client().PostAsync(U("/post"), form)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("application/x-www-form-urlencoded", doc.GetProperty("contentType").GetString());
        Assert.Equal("k=v", doc.GetProperty("data").GetString());
    }

    [Fact]
    public async Task Post_without_content_type_reports_null_content_type()
    {
        var content = new ByteArrayContent(new byte[] { 1, 2, 3 });
        content.Headers.ContentType = null;
        var doc = await (await Client().PostAsync(U("/post"), content)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, doc.GetProperty("contentType").ValueKind);
        Assert.Equal(3, doc.GetProperty("length").GetInt32());
    }

    [Fact]
    public async Task A_large_post_comes_back_larger_than_the_default_capture_limit()
    {
        var big = new string('x', 200_000);
        var r = await Client().PostAsync(U("/post"), new StringContent(big, Encoding.UTF8, "text/plain"));
        Assert.True(r.Content.Headers.ContentLength > 100 * 1024);
    }

    [Fact]
    public async Task Bytes_route_returns_octet_stream_of_the_requested_size_capped()
    {
        var r = await Client().GetAsync(U("/bytes/2048"));
        Assert.Equal("application/octet-stream", r.Content.Headers.ContentType?.MediaType);
        Assert.Equal(2048, (await r.Content.ReadAsByteArrayAsync()).Length);
        var capped = await Client().GetAsync(U("/bytes/99999999"));
        Assert.Equal(1_048_576, (await capped.Content.ReadAsByteArrayAsync()).Length);
    }

    [Fact]
    public async Task Delay_route_honours_the_client_timeout()
    {
        var http = new HttpClient(new DemoMockHandler()) { Timeout = TimeSpan.FromMilliseconds(100) };
        await Assert.ThrowsAnyAsync<TaskCanceledException>(() => http.GetAsync(U("/delay/10")));
    }

    [Fact]
    public async Task Delay_route_answers_after_the_delay()
    {
        var r = await Client().GetAsync(U("/delay/0"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task Unknown_path_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync(U("/nope"))).StatusCode);
    }

    [Fact]
    public async Task Another_host_fails_like_a_dns_error()
    {
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => Client().GetAsync(DemoApi.DnsFailureUrl));
        Assert.IsType<System.Net.Sockets.SocketException>(ex.InnerException);
    }
}
