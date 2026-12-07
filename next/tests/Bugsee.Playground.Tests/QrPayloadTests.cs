using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class QrPayloadTests
{
    private const string T = "1A2B3C4D-0000-4000-8000-000000000001";
    private const string Lower = "1a2b3c4d-0000-4000-8000-000000000001";

    [Theory]
    [InlineData("BGSAPT:" + T)]
    [InlineData("  BGSAPT:" + T + "\n")]
    [InlineData("BGSAPT:" + Lower)]
    [InlineData("BGSAPT:" + T + " ")]
    public void A_payload_with_the_BGSAPT_prefix_and_a_uuid_yields_the_lower_case_token(string raw)
    {
        var r = QrPayload.Parse(raw);
        Assert.True(r.Ok);
        Assert.Equal(Lower, r.Token);
        Assert.Null(r.Error);
    }

    [Theory]
    [InlineData(T)]
    [InlineData("bgsapt:" + T)]
    [InlineData("BGSAPT:" + T + "x")]
    [InlineData("https://x/?BGSAPT:" + T)]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("BGSAPT: " + T)]
    [InlineData("BGSAPT:1A2B3C4D\t0000-4000-8000-000000000001")]
    [InlineData("BGSAPT:")]
    [InlineData("BGSAPT:nope")]
    [InlineData("BGSAPT:" + T + "\nBGSAPT:" + T)]
    public void Everything_else_is_a_typed_failure_with_the_fixed_message(string? raw)
    {
        var r = QrPayload.Parse(raw);
        Assert.False(r.Ok);
        Assert.Null(r.Token);
        Assert.Equal(QrError.NotAppToken, r.Error);
        Assert.Equal("Not a Bugsee app token", r.Message);
        Assert.Equal("Not a Bugsee app token", QrPayload.NotAppTokenMessage);
    }

    [Fact]
    public void A_success_has_no_message() => Assert.Null(QrPayload.Parse("BGSAPT:" + T).Message);
}
