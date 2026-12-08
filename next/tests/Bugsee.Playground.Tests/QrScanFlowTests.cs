using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class QrScanFlowTests
{
    private const string Token = "1a2b3c4d-0000-4000-8000-000000000001";
    private const string Payload = "BGSAPT:" + Token;

    private static Func<Task<QrScanAttempt>> Script(List<QrScanAttempt> attempts, out Func<int> calls)
    {
        var n = 0;
        calls = () => n;
        return () => Task.FromResult(attempts[n++]);
    }

    [Fact]
    public async Task A_valid_payload_is_returned_as_scanned()
    {
        var f = Script(new() { QrScanAttempt.Read(Payload) }, out var calls);
        var r = await QrScanFlow.RunAsync(f, _ => Assert.Fail("no message expected"));
        Assert.Equal(Payload, r.Payload);
        Assert.Null(r.Reason);
        Assert.Equal(1, calls());
    }

    [Fact]
    public async Task A_foreign_code_shows_the_fixed_message_and_scans_again()
    {
        var shown = new List<string>();
        var f = Script(new() { QrScanAttempt.Read("https://example.com"), QrScanAttempt.Read("BGSAPT:not-a-uuid"), QrScanAttempt.Read(Payload) }, out var calls);
        var r = await QrScanFlow.RunAsync(f, shown.Add);
        Assert.Equal(Payload, r.Payload);
        Assert.Equal(new[] { QrPayload.NotAppTokenMessage, QrPayload.NotAppTokenMessage }, shown);
        Assert.Equal(3, calls());
    }

    [Fact]
    public async Task An_empty_read_scans_again_without_a_message()
    {
        var f = Script(new() { QrScanAttempt.Read(null), QrScanAttempt.Read(" "), QrScanAttempt.Read(Payload) }, out _);
        var r = await QrScanFlow.RunAsync(f, _ => Assert.Fail("no message expected"));
        Assert.Equal(Payload, r.Payload);
    }

    [Fact]
    public async Task Cancel_ends_with_neither_payload_nor_reason()
    {
        var f = Script(new() { QrScanAttempt.Read("junk"), QrScanAttempt.Cancel }, out _);
        var r = await QrScanFlow.RunAsync(f, _ => { });
        Assert.Null(r.Payload);
        Assert.Null(r.Reason);
    }

    [Theory]
    [InlineData(QrScanFailure.NoScanner)]
    [InlineData(QrScanFailure.PermissionDenied)]
    [InlineData(QrScanFailure.Failed)]
    public async Task A_failure_ends_with_its_paste_hint_reason(QrScanFailure failure)
    {
        var f = Script(new() { QrScanAttempt.Fail(failure) }, out _);
        var r = await QrScanFlow.RunAsync(f, _ => { });
        Assert.Null(r.Payload);
        Assert.Equal(QrScanFlow.MessageFor(failure), r.Reason);
        Assert.Contains("Paste", r.Reason);
    }

    [Fact]
    public async Task A_scanner_that_throws_is_a_failed_scan_not_an_exception()
    {
        var r = await QrScanFlow.RunAsync(() => throw new InvalidOperationException("boom"), _ => { });
        Assert.Equal(QrScanFlow.MessageFor(QrScanFailure.Failed), r.Reason);
    }
}
