namespace Bugsee.Playground.Core;

/// <summary>
/// An in-process stand-in for a httpbin-style service: <c>/get</c>, <c>/post</c> (echo), <c>/status/{code}</c>, <c>/delay/{seconds}</c>, <c>/bytes/{n}</c>.
/// Any host other than <see cref="DemoApi.OfflineHost"/> fails like a DNS error.
/// </summary>
public sealed class DemoMockHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
