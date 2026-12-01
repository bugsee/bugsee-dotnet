using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// V finding network.dead-port-once: on Android an HttpClient call is recorded by the wrapper (mechanism dotnet) and again by the SDK
/// (AndroidMessageHandler uses URLConnection). The wrapper's record wins; the SDK's copy of the same exchange is dropped.
/// </summary>
public class HttpOnceTests
{
    private sealed class Throwing : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("connection refused");
    }

    private sealed class Scope : IDisposable
    {
        private readonly IDisposable _override;

        public Scope(bool nativeCapturesHttp)
        {
            Native = new FakeNativeCapture { NativeCapturesHttpClientTraffic = nativeCapturesHttp };
            var time = new ManualTime();
            _override = FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Android)).UseCapture(Native, time, time));
        }

        public FakeNativeCapture Native { get; }
        public void Dispose() => _override.Dispose();
    }

    private static NetworkEventRecord Native(string id, string stage, string url = "http://127.0.0.1:9/facade-dead-port")
        => new(id, "GET", url, stage, 0, null, null, null, 0);

    private static NetworkEventRecord? Run(Scope s, NetworkEventRecord record)
    {
        var decisions = new List<NetworkEventRecord?>();
        s.Native.NetworkFilter!(record, decisions.Add);
        return Assert.Single(decisions);
    }

    private static async Task Call(string url)
    {
        using var client = new HttpClient(new BugseeHttpMessageHandler(new Throwing()));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(url));
    }

    [Fact]
    public async Task TheSdkCopyOfAnHttpClientExchangeIsDroppedAtEveryStage()
    {
        using var s = new Scope(nativeCapturesHttp: true);
        await Call("http://127.0.0.1:9/facade-dead-port");
        Assert.Null(Run(s, Native("urlconn-1", "Before")));
        Assert.Null(Run(s, Native("urlconn-1", "Error")));
    }

    [Fact]
    public async Task TheWrappersOwnEventsAndOtherUrlsAreKept()
    {
        using var s = new Scope(nativeCapturesHttp: true);
        await Call("http://127.0.0.1:9/facade-dead-port");
        var wrapperId = s.Native.Channel_.Network[0].Event.Id;
        Assert.NotNull(Run(s, Native(wrapperId, "Before")));
        Assert.NotNull(Run(s, Native("other-1", "Before", "http://127.0.0.1:9/other")));
    }

    [Fact]
    public async Task OnlyOneSdkCopyIsDroppedPerWrapperExchange()
    {
        using var s = new Scope(nativeCapturesHttp: true);
        await Call("http://127.0.0.1:9/facade-dead-port");
        Assert.Null(Run(s, Native("urlconn-1", "Before")));
        Assert.NotNull(Run(s, Native("urlconn-2", "Before")));
    }

    [Fact]
    public async Task WhereTheSdkDoesNotRecordHttpClientTrafficNothingIsInstalled()
    {
        using var s = new Scope(nativeCapturesHttp: false);
        await Call("http://127.0.0.1:9/facade-dead-port");
        Assert.Null(s.Native.NetworkFilter);
    }

    // ---- the key must survive what the native side does to a URL (escapes, userinfo, the default sanitizer's query redaction) ----

    [Theory]
    [InlineData("http://127.0.0.1:9/a%20b/c", "http://127.0.0.1:9/a%20b/c")]
    [InlineData("http://user:pw@127.0.0.1:9/facade", "http://127.0.0.1:9/facade")]
    [InlineData("http://user:pw@127.0.0.1:9/facade", "http://REDACTED@127.0.0.1:9/facade")]
    [InlineData("http://127.0.0.1:9/facade?token=SECRET-1&x=1", "http://127.0.0.1:9/facade?token=%5Bredacted%5D&x=1")]
    [InlineData("http://127.0.0.1:9/facade?api_key=SECRET-2", "http://127.0.0.1:9/facade?api_key=")]
    public async Task TheSdkCopyIsDroppedWhateverTheNativeSideDidToTheUrl(string wrapperUrl, string nativeUrl)
    {
        using var s = new Scope(nativeCapturesHttp: true);
        await Call(wrapperUrl);
        Assert.Null(Run(s, Native("urlconn-1", "Before", nativeUrl)));
        Assert.Null(Run(s, Native("urlconn-1", "Error", nativeUrl)));
    }

    [Fact]
    public async Task ADifferentPathIsStillKeptWhenTheQueryIsIgnored()
    {
        using var s = new Scope(nativeCapturesHttp: true);
        await Call("http://127.0.0.1:9/facade?token=SECRET-1");
        Assert.NotNull(Run(s, Native("other-1", "Before", "http://127.0.0.1:9/other?token=%5Bredacted%5D")));
    }
}
