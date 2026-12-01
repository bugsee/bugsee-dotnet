using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The part of the native network filter adapter that can run on the host (plan phase (b), row D2).</summary>
public class NativeNetworkGlueTests
{
    private sealed class Entry : INativeNetworkEntry
    {
        public string Id { get; set; } = "id-1";
        public string? Method { get; set; } = "GET";
        public string? Url { get; set; } = "https://example.invalid/a";
        public string? StageName { get; set; } = "Complete";
        public int ResponseCode { get; set; } = 200;
        public string? StatusText { get; set; } = "OK";
        public IReadOnlyDictionary<string, string>? Headers { get; set; } = new Dictionary<string, string> { ["a"] = "1" };
        public string? Body { get; set; } = "body";
        public long Size { get; set; } = 4;
        public string? ShortError { get; set; }
        public string? NoBodyReasonName { get; set; }
        public List<string> Calls { get; } = new();
        public bool ThrowOnWrite { get; set; }

        private void Rec(string call)
        {
            if (ThrowOnWrite) throw new InvalidOperationException("native says SECRET-VALUE-123");
            Calls.Add(call);
        }

        public void SetUrl(string? url) => Rec("url:" + url);
        public void SetHeaders(IReadOnlyDictionary<string, string>? headers) => Rec("headers:" + (headers == null ? "null" : string.Join(",", headers.Keys)));
        public void SetBody(string? body) => Rec("body:" + body);
        public void SetShortError(string? error) => Rec("error:" + error);
        public void SetNoBodyReason(string? reason) => Rec("nobody:" + reason);
    }

    private sealed class Outcome
    {
        public int Kept;
        public int Dropped;
    }

    private static Outcome Run(Entry e, ManagedFilter<NetworkEventRecord> filter, Action? sanitize = null)
    {
        var o = new Outcome();
        NativeNetworkGlue.Run(e, filter, sanitize, () => o.Kept++, () => o.Dropped++);
        return o;
    }

    [Theory]
    [InlineData("size_too_large")]
    [InlineData("unsupported_content_type")]
    [InlineData("no_content_type")]
    [InlineData("cant_read_data")]
    public void AnIdentityFilterWritesNothingBackForAnIosNoBodyReason(string native)
    {
        var e = new Entry { NoBodyReasonName = NativeCaptureNames.IosBodyReason(native) };
        Run(e, (r, d) => d(r));
        Assert.Empty(e.Calls);
    }

    [Fact]
    public void TheFilterSeesEveryFieldOfTheNativeEvent()
    {
        NetworkEventRecord? seen = null;
        var e = new Entry { ShortError = "boom", NoBodyReasonName = "SizeTooLarge" };
        var o = Run(e, (r, d) => { seen = r; d(r); });
        Assert.Equal("id-1", seen!.Id);
        Assert.Equal("GET", seen.Method);
        Assert.Equal("https://example.invalid/a", seen.Url);
        Assert.Equal("Complete", seen.Stage);
        Assert.Equal(200, seen.ResponseCode);
        Assert.Equal("OK", seen.StatusText);
        Assert.Equal("1", seen.Headers!["a"]);
        Assert.Equal("body", seen.Body);
        Assert.Equal(4, seen.Size);
        Assert.Equal("boom", seen.ShortError);
        Assert.Equal("SizeTooLarge", seen.NoBodyReason);
        Assert.Equal(1, o.Kept);
        Assert.Empty(e.Calls);
    }

    [Fact]
    public void OnlyChangedFieldsAreWrittenBack()
    {
        var e = new Entry();
        var o = Run(e, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, "https://example.invalid/redacted", r.Stage, r.ResponseCode, r.StatusText, r.Headers, "[x]", r.Size, r.ShortError, r.NoBodyReason)));
        Assert.Equal(new[] { "url:https://example.invalid/redacted", "body:[x]" }, e.Calls);
        Assert.Equal(1, o.Kept);
    }

    [Fact]
    public void ChangedHeadersShortErrorAndNoBodyReasonAreWritten()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, r.Url, r.Stage, r.ResponseCode, r.StatusText, new Dictionary<string, string> { ["b"] = "2" }, r.Body, r.Size, "short", "NoContentType")));
        Assert.Equal(new[] { "headers:b", "error:short", "nobody:NoContentType" }, e.Calls);
    }

    [Fact]
    public void RemovedHeadersAreWrittenAsNull()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, r.Url, r.Stage, r.ResponseCode, r.StatusText, null, r.Body, r.Size)));
        Assert.Equal(new[] { "headers:null" }, e.Calls);
    }

    [Fact]
    public void EqualHeadersAreNotRewritten()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, r.Url, r.Stage, r.ResponseCode, r.StatusText, new Dictionary<string, string> { ["a"] = "1" }, r.Body, r.Size)));
        Assert.Empty(e.Calls);
    }

    [Fact]
    public void ANullDecisionDropsAndWritesNothing()
    {
        var e = new Entry();
        var o = Run(e, (r, d) => d(null));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
        Assert.Empty(e.Calls);
    }

    [Fact]
    public void AThrowingFilterDrops()
    {
        var o = Run(new Entry(), (r, d) => throw new InvalidOperationException("SECRET-VALUE-123"));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void AFailingWriteBackDrops()
    {
        var o = Run(new Entry { ThrowOnWrite = true }, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, "https://example.invalid/z", r.Stage, r.ResponseCode, r.StatusText, r.Headers, r.Body, r.Size)));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void TheSanitizerRunsBeforeTheFilterSeesTheEvent()
    {
        var order = new List<string>();
        var e = new Entry();
        Run(e, (r, d) => { order.Add("filter:" + r.Url); d(r); }, () => { order.Add("sanitize"); e.Url = "https://example.invalid/clean"; });
        Assert.Equal(new[] { "sanitize", "filter:https://example.invalid/clean" }, order);
    }

    [Fact]
    public void AFailingSanitizerDropsWithoutRunningTheFilter()
    {
        var ran = false;
        var o = Run(new Entry(), (r, d) => { ran = true; d(r); }, () => throw new InvalidOperationException("x"));
        Assert.False(ran);
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void TheDecisionCountsOnce()
    {
        var o = new Outcome();
        NativeNetworkGlue.Run(new Entry(), (r, d) => { d(r); d(null); d(r); }, null, () => o.Kept++, () => o.Dropped++);
        Assert.Equal(1, o.Kept);
        Assert.Equal(0, o.Dropped);
    }

    [Fact]
    public void AReplyAfterTheDecisionHasFinishedNeverWritesTheEvent()
    {
        var e = new Entry();
        var o = new Outcome();
        NativeNetworkGlue.Run(e, (r, d) => { d(null); d(new NetworkEventRecord(r.Id, r.Method, "https://example.invalid/late", r.Stage, r.ResponseCode, r.StatusText, r.Headers, r.Body, r.Size, r.ShortError, r.NoBodyReason)); }, null, () => o.Kept++, () => o.Dropped++);
        Assert.Empty(e.Calls);
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void AHeaderTheFilterAddsIsWrittenBack()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new NetworkEventRecord(r.Id, r.Method, r.Url, r.Stage, r.ResponseCode, r.StatusText, new Dictionary<string, string> { ["a"] = "1", ["added"] = "2" }, r.Body, r.Size, r.ShortError, r.NoBodyReason)));
        Assert.Equal(new[] { "headers:a,added" }, e.Calls);
    }

    [Fact]
    public void TheFilterGetsACopyOfTheHeadersNotTheNativeMap()
    {
        var native = new Dictionary<string, string> { ["a"] = "1" };
        var e = new Entry { Headers = native };
        Run(e, (r, d) => { ((Dictionary<string, string>)r.Headers!)["added"] = "2"; d(null); });
        Assert.Single(native);
    }

    [Fact]
    public void AThrowingKeepIsContained()
    {
        NativeNetworkGlue.Run(new Entry(), (r, d) => d(r), null, () => throw new InvalidOperationException("x"), () => { });
    }

    [Fact]
    public void AThrowingKeepOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<NetworkEventRecord?>? later = null;
        var e = new Entry();
        NativeNetworkGlue.Run(e, (r, d) => later = d, null, () => throw new InvalidOperationException("x"), () => { });
        Assert.Null(Record.Exception(() => later!(new NetworkEventRecord(e.Id, e.Method, e.Url, e.StageName, e.ResponseCode, e.StatusText, e.Headers, e.Body, e.Size, e.ShortError, e.NoBodyReasonName))));
    }

    [Fact]
    public void AThrowingDropOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<NetworkEventRecord?>? later = null;
        NativeNetworkGlue.Run(new Entry(), (r, d) => later = d, null, () => { }, () => throw new InvalidOperationException("x"));
        Assert.Null(Record.Exception(() => later!(null)));
    }

    [Fact]
    public void AThrowingFilterWithAThrowingDropDoesNotThrowOutOfRun()
    {
        var ex = Record.Exception(() => NativeNetworkGlue.Run(new Entry(), (r, d) => throw new InvalidOperationException("f"), null, () => { }, () => throw new InvalidOperationException("x")));
        Assert.Null(ex);
    }
}
