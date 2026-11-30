using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The HttpClient capture (plan D4, section 6 question 2): events, bounds, never changing the exchange.</summary>
public class HttpCaptureTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;
        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) => _send = send;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => _send(request, cancellationToken);
    }

    private sealed class Scope : IDisposable
    {
        private readonly IDisposable _override;

        public Scope(bool launched = true, bool neutral = false)
        {
            Native = new FakeNativeCapture(launched);
            var time = new ManualTime();
            INativeCapture seam = neutral ? NeutralCapture.Instance : Native;
            _override = FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(neutral ? null : NativePlatform.Android)).UseCapture(seam, time, time));
        }

        public FakeNativeCapture Native { get; }
        public void Dispose() => _override.Dispose();
    }

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        => new(new BugseeHttpMessageHandler(new StubHandler(send)));

    private static Task<HttpResponseMessage> Ok(HttpRequestMessage r, CancellationToken c, string body = "{\"ok\":true}", string type = "application/json")
        => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, type), ReasonPhrase = "OK" });

    [Fact]
    public async Task ARequestProducesABeforeAndACompleteEventWithOneIdAndAlwaysRequiresFiltering()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Ok(r, c));
        var response = await client.GetAsync("https://api.example.invalid/v1/items?x=1");
        Assert.Equal("{\"ok\":true}", await response.Content.ReadAsStringAsync());

        var events = s.Native.Channel_.Network;
        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.True(e.RequiresFiltering));
        Assert.Equal("Before", events[0].Event.Stage);
        Assert.Equal("Complete", events[1].Event.Stage);
        Assert.Equal(events[0].Event.Id, events[1].Event.Id);
        Assert.False(string.IsNullOrEmpty(events[0].Event.Id));
        Assert.Equal("GET", events[0].Event.Method);
        Assert.Equal("https://api.example.invalid/v1/items?x=1", events[0].Event.Url);
        Assert.Equal(200, events[1].Event.ResponseCode);
        Assert.Equal("OK", events[1].Event.StatusText);
    }

    [Fact]
    public async Task DifferentRequestsGetDifferentIds()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Ok(r, c));
        await client.GetAsync("https://a.example.invalid/");
        await client.GetAsync("https://b.example.invalid/");
        var ids = s.Native.Channel_.Network.Select(n => n.Event.Id).Distinct().ToList();
        Assert.Equal(2, ids.Count);
    }

    [Fact]
    public async Task ARequestBodyAndHeadersAreCaptured()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Ok(r, c));
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.example.invalid/")
        {
            Content = new StringContent("{\"a\":1}", Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer token");
        request.Headers.TryAddWithoutValidation("X-One", "1");
        await client.SendAsync(request);

        var before = s.Native.Channel_.Network[0].Event;
        Assert.Equal("POST", before.Method);
        Assert.Equal("{\"a\":1}", before.Body);
        Assert.Equal(7, before.Size);
        Assert.Equal("1", before.Headers!["X-One"]);
        Assert.Contains("Authorization", before.Headers.Keys);
        Assert.Contains("application/json", before.Headers["Content-Type"]);
    }

    [Fact]
    public async Task ARequestBodyIsStillSentIntact()
    {
        using var s = new Scope();
        string? received = null;
        using var client = Client(async (r, c) =>
        {
            received = await r.Content!.ReadAsStringAsync(c);
            return await Ok(r, c);
        });
        await client.PostAsync("https://api.example.invalid/", new StringContent("payload", Encoding.UTF8, "text/plain"));
        Assert.Equal("payload", received);
    }

    [Fact]
    public async Task AResponseBodyIsCapturedAndStillReadableByTheApp()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Ok(r, c, "hello body", "text/plain"));
        var response = await client.GetAsync("https://api.example.invalid/");
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Equal("hello body", complete.Body);
        Assert.Equal(10, complete.Size);
        Assert.Equal("hello body", await response.Content.ReadAsStringAsync());
        Assert.Equal("hello body", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ABodyOverTheLimitIsNotCapturedAndSaysWhy()
    {
        using var s = new Scope();
        s.Native.MaxBytes = 8;
        using var client = Client((r, c) => Ok(r, c, "0123456789ABCDEF", "text/plain"));
        await client.GetAsync("https://api.example.invalid/");
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Null(complete.Body);
        Assert.Equal("SizeTooLarge", complete.NoBodyReason);
        Assert.Equal(16, complete.Size);
    }

    [Fact]
    public async Task ABodyAtTheLimitIsCaptured()
    {
        using var s = new Scope();
        s.Native.MaxBytes = 8;
        using var client = Client((r, c) => Ok(r, c, "01234567", "text/plain"));
        await client.GetAsync("https://api.example.invalid/");
        Assert.Equal("01234567", s.Native.Channel_.Network[1].Event.Body);
    }

    [Fact]
    public async Task ABinaryBodyIsNotCaptured()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2, 3 }) { Headers = { { "Content-Type", "image/png" } } } }));
        await client.GetAsync("https://api.example.invalid/");
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Null(complete.Body);
        Assert.Equal("UnsupportedContentType", complete.NoBodyReason);
        Assert.Equal(3, complete.Size);
    }

    [Fact]
    public async Task ABodyWithoutAContentTypeIsNotCaptured()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes("abc")) }));
        await client.GetAsync("https://api.example.invalid/");
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Null(complete.Body);
        Assert.Equal("NoContentType", complete.NoBodyReason);
    }

    [Fact]
    public async Task AStreamedBodyOfUnknownLengthIsNeverConsumedByTheCapture()
    {
        using var s = new Scope();
        var stream = new UnknownLengthStream(Encoding.UTF8.GetBytes("streamed"));
        using var client = Client((r, c) =>
        {
            var content = new StreamContent(stream);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        var response = await client.GetAsync("https://api.example.invalid/", HttpCompletionOption.ResponseHeadersRead);
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Null(complete.Body);
        Assert.Equal("CantReadData", complete.NoBodyReason);
        Assert.Equal(0, stream.BytesRead);
        Assert.Equal("streamed", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ARequestWithNoContentCarriesNoBodyAndNoReason()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Ok(r, c));
        await client.GetAsync("https://api.example.invalid/");
        var before = s.Native.Channel_.Network[0].Event;
        Assert.Null(before.Body);
        Assert.Null(before.NoBodyReason);
    }

    [Fact]
    public async Task AFailedRequestProducesAnErrorEventNamingTheClassOnlyAndTheExceptionPropagatesUnchanged()
    {
        using var s = new Scope();
        var boom = new HttpRequestException("SECRET-VALUE-123 connection refused");
        using var client = Client((r, c) => throw boom);
        var thrown = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://api.example.invalid/"));
        Assert.Same(boom, thrown);

        var events = s.Native.Channel_.Network;
        Assert.Equal(2, events.Count);
        Assert.Equal("Error", events[1].Event.Stage);
        Assert.Equal(events[0].Event.Id, events[1].Event.Id);
        Assert.Equal("System.Net.Http.HttpRequestException", events[1].Event.ShortError);
        Assert.DoesNotContain("SECRET", events[1].Event.ShortError);
    }

    [Fact]
    public async Task ACanceledRequestProducesACancelEventAndTheCancellationPropagates()
    {
        using var s = new Scope();
        using var cts = new CancellationTokenSource();
        using var client = Client(async (r, c) =>
        {
            cts.Cancel();
            c.ThrowIfCancellationRequested();
            return await Ok(r, c);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("https://api.example.invalid/", cts.Token));
        var events = s.Native.Channel_.Network;
        Assert.Equal("Cancel", events[^1].Event.Stage);
        Assert.Equal(events[0].Event.Id, events[^1].Event.Id);
    }

    [Fact]
    public async Task AFailureStatusIsACompleteEventWithItsCode()
    {
        using var s = new Scope();
        using var client = Client((r, c) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        var response = await client.GetAsync("https://api.example.invalid/");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var complete = s.Native.Channel_.Network[1].Event;
        Assert.Equal("Complete", complete.Stage);
        Assert.Equal(500, complete.ResponseCode);
    }

    [Fact]
    public async Task AnUnlaunchedSdkKeepsTheEventsAndSendsThemAfterLaunch()
    {
        using var s = new Scope(launched: false);
        using var client = Client((r, c) => Ok(r, c));
        await client.GetAsync("https://api.example.invalid/");
        Assert.Empty(s.Native.Channel_.Network);
        s.Native.Holder.SetStatus(BugseePlugin.Internal.Lifecycle.SdkStatus.Launched);
        Assert.Equal(2, s.Native.Channel_.Network.Count);
    }

    [Fact]
    public async Task ASeamThatThrowsNeverBreaksTheRequest()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = new Scope();
        s.Native.ThrowOnRead = true;
        using var client = Client((r, c) => Ok(r, c));
        var response = await client.GetAsync("https://api.example.invalid/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public async Task WithoutANativeSdkTheHandlerPassesThroughAndNeverTouchesTheContent()
    {
        using var s = new Scope(neutral: true);
        var content = new TouchDetectingContent();
        using var client = Client((r, c) => Ok(r, c));
        var response = await client.PostAsync("https://api.example.invalid/", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, content.LengthReads);
        Assert.Empty(s.Native.Channel_.Network);
    }

    [Fact]
    public async Task TheFactoryReturnsAHandlerThatCapturesAndWrapsTheGivenHandler()
    {
        using var s = new Scope();
        var inner = new StubHandler((r, c) => Ok(r, c));
        using var client = new HttpClient(Bugsee.GetHttpMessageHandler(inner));
        await client.GetAsync("https://api.example.invalid/");
        Assert.Equal(2, s.Native.Channel_.Network.Count);
    }

    [Fact]
    public void TheFactoriesNeverReturnNull()
    {
        using var s = new Scope();
        Assert.IsType<BugseeHttpMessageHandler>(Bugsee.GetHttpMessageHandler());
        Assert.IsType<BugseeHttpMessageHandler>(Bugsee.GetHttpMessageHandler(null));
        Assert.IsType<BugseeHttpMessageHandler>(Bugsee.GetInstance().GetHttpMessageHandler());
    }

    [Fact]
    public async Task APreSubmitNetworkFilterAppliesToCapturedEvents()
    {
        using var s = new Scope();
        FacadeRuntime.Current.CaptureEngine.SetPreSubmitNetworkFilter(ManagedFilters.FromSync<NetworkEventRecord>(e => e.Stage == "Before" ? null : e));
        using var client = Client((r, c) => Ok(r, c));
        await client.GetAsync("https://api.example.invalid/");
        Assert.Equal("Complete", Assert.Single(s.Native.Channel_.Network).Event.Stage);
    }

    private sealed class UnknownLengthStream : System.IO.MemoryStream
    {
        public UnknownLengthStream(byte[] data) : base(data) { }
        public int BytesRead { get; private set; }
        public override int Read(byte[] buffer, int offset, int count) { var n = base.Read(buffer, offset, count); BytesRead += n; return n; }
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) { var n = await base.ReadAsync(buffer, offset, count, cancellationToken); BytesRead += n; return n; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) { var n = await base.ReadAsync(buffer, cancellationToken); BytesRead += n; return n; }
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }

    private sealed class TouchDetectingContent : HttpContent
    {
        public int LengthReads { get; private set; }
        protected override Task SerializeToStreamAsync(System.IO.Stream stream, TransportContext? context) => Task.CompletedTask;
        protected override bool TryComputeLength(out long length) { LengthReads++; length = 0; return true; }
    }

    private sealed class StalledStream : System.IO.Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, System.IO.SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        // Never yields and ignores the token, like a socket read that is stuck.
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => new ValueTask<int>(new TaskCompletionSource<int>().Task);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => new TaskCompletionSource<int>().Task;
    }

    [Fact]
    public async Task AStalledResponseBodyDoesNotHoldTheCallPastTheClientTimeout()
    {
        using var s = new Scope();
        using var client = new HttpClient(new BugseeHttpMessageHandler(new StubHandler((r, c) =>
        {
            var content = new StreamContent(new StalledStream());
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            content.Headers.ContentLength = 10;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        })))
        { Timeout = TimeSpan.FromMilliseconds(300) };

        var call = client.GetAsync("https://api.example.invalid/", HttpCompletionOption.ResponseHeadersRead);
        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(3)));
        Assert.True(finished == call, "request did not finish within 3s despite 300ms timeout");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.Equal("Cancel", s.Native.Channel_.Network[^1].Event.Stage);
    }

    [Fact]
    public async Task AStalledRequestBodyDoesNotHoldTheCallPastTheCallersToken()
    {
        using var s = new Scope();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        using var client = Client((r, c) => Ok(r, c));
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.example.invalid/") { Content = new StreamContent(new StalledStream()) };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        request.Content.Headers.ContentLength = 10;

        var call = client.SendAsync(request, cts.Token);
        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(3)));
        Assert.True(finished == call, "request did not finish within 3s despite a 300ms token");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }
}
