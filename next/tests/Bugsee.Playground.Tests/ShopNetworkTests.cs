using System.Net;
using System.Text;
using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ShopFiltersTests
{
    [Fact]
    public void Password_in_a_json_body_is_replaced_by_stars()
    {
        var e = new BugseeNetworkEventInfo("1") { Body = "{\"email\":\"jane@example.com\",\"password\":\"hunter2\"}" };
        var result = ShopFilters.RedactPassword(e)!;
        Assert.Equal("{\"email\":\"jane@example.com\",\"password\":\"***\"}", result.Body);
    }

    [Fact]
    public void The_echoed_response_is_redacted_too_including_escaped_quotes()
    {
        var e = new BugseeNetworkEventInfo("1") { Body = "{\"data\":\"{\\\"password\\\":\\\"hunter2\\\"}\"}" };
        var text = (string)ShopFilters.RedactPassword(e)!.Body!;
        Assert.DoesNotContain("hunter2", text);
        Assert.Contains("***", text);
    }

    [Fact]
    public void A_byte_body_is_decoded_and_redacted()
    {
        var e = new BugseeNetworkEventInfo("1") { Body = Encoding.UTF8.GetBytes("{\"password\":\"hunter2\"}") };
        var text = Assert.IsType<string>(ShopFilters.RedactPassword(e)!.Body);
        Assert.Equal("{\"password\":\"***\"}", text);
    }

    [Fact]
    public void Bodies_without_a_password_and_events_without_a_body_pass_unchanged()
    {
        var plain = new BugseeNetworkEventInfo("1") { Body = "{\"id\":\"p1\"}" };
        Assert.Equal("{\"id\":\"p1\"}", ShopFilters.RedactPassword(plain)!.Body);
        Assert.Null(ShopFilters.RedactPassword(new BugseeNetworkEventInfo("2"))!.Body);
    }
}

public class ShopMockHandlerTests
{
    private static HttpClient Client() => new(new ShopMockHandler(new DemoMockHandler()));

    [Fact]
    public async Task Products_come_from_the_mock_catalog()
    {
        using var http = Client();
        var products = await ShopApi.LoadProductsAsync(http, new DemoApi());
        Assert.True(products.Count >= 4);
        Assert.All(products, p => Assert.False(string.IsNullOrEmpty(p.Image)));
        Assert.Equal(products.Count, products.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public async Task A_failing_load_throws_with_the_status_code()
    {
        using var http = Client();
        var e = await Assert.ThrowsAsync<ShopHttpException>(() => ShopApi.LoadProductsAsync(http, new DemoApi(), fail: true));
        Assert.Equal(500, e.StatusCode);
        Assert.Contains("500", e.Message);
    }

    [Fact]
    public async Task Sign_in_posts_the_password_in_the_body_and_the_echo_returns_ok()
    {
        using var http = Client();
        var body = await ShopApi.SignInAsync(http, new DemoApi(), "jane@example.com", "hunter2");
        Assert.Contains("hunter2", body); // the mock echoes it; the Bugsee filter is what redacts it
    }

    [Fact]
    public async Task Pay_declined_is_a_402_and_success_a_200()
    {
        using var http = Client();
        Assert.Equal(HttpStatusCode.OK, await ShopApi.PayAsync(http, new DemoApi(), ShopPayment.Success));
        Assert.Equal((HttpStatusCode)402, await ShopApi.PayAsync(http, new DemoApi(), ShopPayment.Declined));
    }

    [Fact]
    public async Task Other_requests_fall_through_to_the_demo_mock()
    {
        using var http = Client();
        using var r = await http.GetAsync(new DemoApi().Url("/get"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }
}
