using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Bugsee.Playground.Core;

/// <summary>
/// An in-process stand-in for a httpbin-style service: <c>/get</c>, <c>/post</c> (echo), <c>/status/{code}</c>, <c>/delay/{seconds}</c>, <c>/bytes/{n}</c>.
/// Any host other than <see cref="DemoApi.OfflineHost"/> fails like a DNS error.
/// </summary>
public sealed class DemoMockHandler : HttpMessageHandler
{
    private const int MaxBytes = 1_048_576;
    private const int MaxDelaySeconds = 30;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new HttpRequestException("No request URI.");
        if (!string.Equals(uri.Host, DemoApi.OfflineHost, StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException($"No such host is known. ({uri.Host}:{uri.Port})", new SocketException((int)SocketError.HostNotFound));
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var first = segments.Length > 0 ? segments[0] : "";
        var arg = segments.Length > 1 ? segments[1] : null;
        switch (first)
        {
            case "get":
                return Json(HttpStatusCode.OK, new { method = request.Method.Method, url = uri.ToString() });
            case "post":
                return await EchoAsync(request, uri, cancellationToken).ConfigureAwait(false);
            case "status" when int.TryParse(arg, out var code) && code is >= 100 and <= 599:
                return Json((HttpStatusCode)code, new { status = code });
            case "delay" when int.TryParse(arg, out var seconds) && seconds >= 0:
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(seconds, MaxDelaySeconds)), cancellationToken).ConfigureAwait(false);
                return Json(HttpStatusCode.OK, new { delayed = seconds });
            case "bytes" when int.TryParse(arg, out var n) && n >= 0:
                var bytes = new byte[Math.Min(n, MaxBytes)];
                new Random(7).NextBytes(bytes);
                var content = new ByteArrayContent(bytes);
                content.Headers.ContentType = new("application/octet-stream");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content, RequestMessage = request };
            default:
                return Json(HttpStatusCode.NotFound, new { error = "not found", path = uri.AbsolutePath });
        }
    }

    private static async Task<HttpResponseMessage> EchoAsync(HttpRequestMessage request, Uri uri, CancellationToken ct)
    {
        var bytes = request.Content == null ? Array.Empty<byte>() : await request.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        var contentType = request.Content?.Headers.ContentType?.ToString();
        var text = contentType != null && (contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            ? Encoding.UTF8.GetString(bytes)
            : null;
        return Json(HttpStatusCode.OK, new
        {
            method = request.Method.Method,
            url = uri.ToString(),
            contentType = request.Content?.Headers.ContentType?.MediaType,
            length = bytes.Length,
            data = text,
        });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
    };
}
