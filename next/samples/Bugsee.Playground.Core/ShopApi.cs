using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>How the Pay button ends: the segmented control of the checkout screen.</summary>
public enum ShopPayment
{
    Success,
    Declined,
    Bug,
}

/// <summary>A shop request that came back with a non-success status.</summary>
public sealed class ShopHttpException : Exception
{
    public ShopHttpException(string what, int statusCode) : base($"{what} failed: HTTP {statusCode}") => StatusCode = statusCode;

    public int StatusCode { get; }
}

/// <summary>The shop's handler: serves the catalog at <c>/shop/products</c> and hands everything else to the demo mock, so the shop works fully offline.</summary>
public sealed class ShopMockHandler : DelegatingHandler
{
    public const string ProductsPath = "/shop/products";

    public static IReadOnlyList<ShopProduct> Catalog { get; } = new[]
    {
        new ShopProduct("p1", "Debug Mug", 9.50m, "product_mug"),
        new ShopProduct("p2", "Crash Cap", 14.00m, "product_cap"),
        new ShopProduct("p3", "Stack Trace Tee", 21.00m, "product_tee"),
        new ShopProduct("p4", "Breadcrumb Bag", 32.50m, "product_bag"),
    };

    public ShopMockHandler(HttpMessageHandler inner) : base(inner)
    {
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri != null && request.Method == HttpMethod.Get && uri.AbsolutePath == ProductsPath
            && string.Equals(uri.Host, DemoApi.OfflineHost, StringComparison.OrdinalIgnoreCase))
        {
            var json = JsonSerializer.Serialize(Catalog.Select(p => new { id = p.Id, name = p.Name, price = p.Price, image = p.Image }));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json"), RequestMessage = request });
        }
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>The shop's HTTP calls. Every one goes to <see cref="DemoApi"/> URLs, so Bugsee's network capture sees them.</summary>
public static class ShopApi
{
    public static async Task<IReadOnlyList<ShopProduct>> LoadProductsAsync(HttpClient http, DemoApi api, bool fail = false)
    {
        using var r = await http.GetAsync(fail ? api.Url("/status/500") : api.Url(ShopMockHandler.ProductsPath)).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode)
        {
            throw new ShopHttpException("Loading products", (int)r.StatusCode);
        }
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
        return doc.RootElement.EnumerateArray()
            .Select(e => new ShopProduct(e.GetProperty("id").GetString()!, e.GetProperty("name").GetString()!, e.GetProperty("price").GetDecimal(), e.GetProperty("image").GetString()!))
            .ToList();
    }

    /// <summary>POSTs the credentials (password in the body, on purpose: the shop's network filter redacts it) and returns the echoed body.</summary>
    public static async Task<string> SignInAsync(HttpClient http, DemoApi api, string email, string password)
    {
        var body = JsonSerializer.Serialize(new { email, password });
        using var r = await http.PostAsync(api.Url("/post"), new StringContent(body, Encoding.UTF8, "application/json")).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode)
        {
            throw new ShopHttpException("Sign in", (int)r.StatusCode);
        }
        return await r.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    /// <summary>The payment call: 200 for <see cref="ShopPayment.Success"/>, 402 for <see cref="ShopPayment.Declined"/>. Returns the status; the caller decides what it means.</summary>
    public static async Task<HttpStatusCode> PayAsync(HttpClient http, DemoApi api, ShopPayment outcome)
    {
        if (outcome == ShopPayment.Bug)
        {
            throw new ArgumentException("The bug outcome makes no payment request.", nameof(outcome));
        }
        var url = outcome == ShopPayment.Declined ? api.Url("/status/402") : api.Url("/post");
        using var r = await http.PostAsync(url, new StringContent("{\"amount\":1}", Encoding.UTF8, "application/json")).ConfigureAwait(false);
        return r.StatusCode;
    }
}

/// <summary>The shop's network filter.</summary>
public static class ShopFilters
{
    private static readonly Regex Password = new("(?<key>\\\\*\"password\\\\*\"\\s*:\\s*\\\\*\")(?<value>(?:[^\"\\\\]|\\\\(?!\"))*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Replaces the value of any <c>"password"</c> JSON field in the body (string or UTF-8 bytes, request or echoed response) by <c>***</c>.</summary>
    public static BugseeNetworkEventInfo? RedactPassword(BugseeNetworkEventInfo e)
    {
        var text = e.Body switch
        {
            string s => s,
            byte[] b => Encoding.UTF8.GetString(b),
            _ => null,
        };
        if (text != null && Password.IsMatch(text))
        {
            e.Body = Password.Replace(text, m => m.Groups["key"].Value + PlaygroundFilters.RedactedHeaderValue);
        }
        return e;
    }
}
