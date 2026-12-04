using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>Public capture types to wrapper records and back (design rule 7: values cross by name).</summary>
public class CaptureConversionsTests
{
    [Theory]
    [InlineData(BugseeLogLevel.Error, "Error")]
    [InlineData(BugseeLogLevel.Warning, "Warning")]
    [InlineData(BugseeLogLevel.Info, "Info")]
    [InlineData(BugseeLogLevel.Debug, "Debug")]
    [InlineData(BugseeLogLevel.Verbose, "Verbose")]
    public void LevelsMapByNameBothWays(BugseeLogLevel pub, string channelName)
    {
        var channel = System.Enum.Parse<LogLevel>(channelName);
        Assert.Equal(channel, CaptureConversions.ToChannelLevel(pub));
        Assert.Equal(pub, CaptureConversions.FromChannelLevel(channel));
    }

    [Fact]
    public void AnInvalidOrUnknownLevelIsAbsentAndAbsentIsInvalid()
    {
        Assert.Null(CaptureConversions.ToChannelLevel(BugseeLogLevel.Invalid));
        Assert.Null(CaptureConversions.ToChannelLevel((BugseeLogLevel)99));
        Assert.Equal(BugseeLogLevel.Invalid, CaptureConversions.FromChannelLevel(null));
    }

    [Fact]
    public void ALogLineBecomesAPublicEvent()
    {
        var line = new LogEvent("tag", "hello", LogLevel.Warning, LogSource.Custom, 5);
        var pub = CaptureConversions.ToPublic(line);
        Assert.Equal("hello", pub.Text);
        Assert.Equal(BugseeLogLevel.Warning, pub.Level);
    }

    [Fact]
    public void ALogLineWithNoTextBecomesAnEmptyText()
    {
        var pub = CaptureConversions.ToPublic(new LogEvent(null, null, null, LogSource.Custom, -1));
        Assert.Equal(string.Empty, pub.Text);
        Assert.Equal(BugseeLogLevel.Invalid, pub.Level);
    }

    [Fact]
    public void ADroppedLogDecisionIsNull()
    {
        var line = new LogEvent("t", "x", LogLevel.Info, LogSource.StdOut, 5);
        Assert.Null(CaptureConversions.ApplyLog(line, null));
    }

    [Fact]
    public void AFilteredLogKeepsTagSourceAndStampButTakesTextAndLevel()
    {
        var line = new LogEvent("tag", "secret", LogLevel.Info, LogSource.StdErr, 77, 12);
        var result = CaptureConversions.ApplyLog(line, new BugseeLogEvent("redacted", BugseeLogLevel.Error));
        Assert.NotNull(result);
        Assert.Equal("redacted", result!.Text);
        Assert.Equal(LogLevel.Error, result.Level);
        Assert.Equal("tag", result.Tag);
        Assert.Equal(LogSource.StdErr, result.Source);
        Assert.Equal(77, result.TimestampMillis);
        Assert.Equal(12, result.ProducedAtMs);
    }

    [Fact]
    public void AnInvalidLevelFromTheFilterKeepsTheOriginalLevel()
    {
        var line = new LogEvent("tag", "x", LogLevel.Debug, LogSource.Custom, 1);
        var result = CaptureConversions.ApplyLog(line, new BugseeLogEvent("y", BugseeLogLevel.Invalid));
        Assert.Equal(LogLevel.Debug, result!.Level);
    }

    [Theory]
    [InlineData(BugseeNetworkEventType.Before, "Before")]
    [InlineData(BugseeNetworkEventType.Complete, "Complete")]
    [InlineData(BugseeNetworkEventType.Cancel, "Cancel")]
    [InlineData(BugseeNetworkEventType.Error, "Error")]
    public void StagesCrossAsNames(BugseeNetworkEventType type, string name)
    {
        Assert.Equal(name, CaptureConversions.StageName(type));
        Assert.Equal(type, CaptureConversions.ParseStage(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    public void AnUnknownStageIsBefore(string? name)
    {
        Assert.Equal(BugseeNetworkEventType.Before, CaptureConversions.ParseStage(name));
    }

    [Theory]
    [InlineData(BugseeNetworkEventNoBodyReason.SizeTooLarge, "SizeTooLarge")]
    [InlineData(BugseeNetworkEventNoBodyReason.UnsupportedContentType, "UnsupportedContentType")]
    [InlineData(BugseeNetworkEventNoBodyReason.NoContentType, "NoContentType")]
    [InlineData(BugseeNetworkEventNoBodyReason.CantReadData, "CantReadData")]
    public void NoBodyReasonsCrossAsNames(BugseeNetworkEventNoBodyReason reason, string name)
    {
        Assert.Equal(name, CaptureConversions.NoBodyReasonName(reason));
        Assert.Equal(reason, CaptureConversions.ParseNoBodyReason(name));
    }

    [Fact]
    public void NoReasonIsNullAndUnknownNamesAreNone()
    {
        Assert.Null(CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.None));
        Assert.Null(CaptureConversions.NoBodyReasonName((BugseeNetworkEventNoBodyReason)42));
        Assert.Equal(BugseeNetworkEventNoBodyReason.None, CaptureConversions.ParseNoBodyReason(null));
        Assert.Equal(BugseeNetworkEventNoBodyReason.None, CaptureConversions.ParseNoBodyReason("x"));
    }

    [Fact]
    public void TheRecordKeepsTheOptionalFields()
    {
        var r = new NetworkEventRecord("id", "GET", "https://x.invalid/", "Error", 0, null, null, null, 3, "boom", "SizeTooLarge", 99);
        Assert.Equal("boom", r.ShortError);
        Assert.Equal("SizeTooLarge", r.NoBodyReason);
        Assert.Equal(99, r.TimestampMillis);
    }

    [Fact]
    public void ARecordBecomesAPublicNetworkEvent()
    {
        var headers = new Dictionary<string, string> { ["a"] = "b" };
        var r = new NetworkEventRecord("id1", "POST", "https://x.invalid/p", "Complete", 201, "Created", headers, "body", 4, "short", "NoContentType", 55);
        var e = CaptureConversions.ToPublic(r);
        Assert.Equal("id1", e.Id);
        Assert.Equal("POST", e.Method);
        Assert.Equal("https://x.invalid/p", e.Url);
        Assert.Equal(BugseeNetworkEventType.Complete, e.BugseeNetworkEventType);
        Assert.Equal(201, e.ResponseCode);
        Assert.Equal("body", e.Body);
        Assert.Equal(4, e.ByteSize);
        Assert.Equal("short", e.ShortError);
        Assert.Equal(BugseeNetworkEventNoBodyReason.NoContentType, e.NoBodyReason);
        Assert.Equal(55, e.Timestamp);
        Assert.Equal("b", e.Headers!["a"]);
    }

    [Fact]
    public void ThePublicHeadersAreACopy()
    {
        var headers = new Dictionary<string, string> { ["a"] = "b" };
        var e = CaptureConversions.ToPublic(new NetworkEventRecord("i", null, null, null, 0, null, headers, null, 0));
        e.Headers!["a"] = "changed";
        Assert.Equal("b", headers["a"]);
    }

    [Fact]
    public void ADroppedNetworkDecisionIsNull()
    {
        var r = new NetworkEventRecord("i", "GET", "u", "Before", 0, null, null, null, 0);
        Assert.Null(CaptureConversions.ApplyNetwork(r, null));
    }

    [Fact]
    public void AFilteredNetworkEventTakesTheFilterFieldsButKeepsTheIdAndStatusText()
    {
        var r = new NetworkEventRecord("orig", "GET", "https://x.invalid/?token=1", "Complete", 200, "OK", null, "secret", 6);
        var e = CaptureConversions.ToPublic(r);
        e.Url = "https://x.invalid/";
        e.Body = "[redacted]";
        e.Headers = new Dictionary<string, string> { ["h"] = "v" };
        var result = CaptureConversions.ApplyNetwork(r, e);
        Assert.NotNull(result);
        Assert.Equal("orig", result!.Id);
        Assert.Equal("https://x.invalid/", result.Url);
        Assert.Equal("[redacted]", result.Body);
        Assert.Equal("v", result.Headers!["h"]);
        Assert.Equal("OK", result.StatusText);
    }

    [Fact]
    public void AFilterCannotReKeyAnEventEvenWithItsOwnImplementation()
    {
        var r = new NetworkEventRecord("orig", "GET", "u", "Before", 0, null, null, null, 0);
        var result = CaptureConversions.ApplyNetwork(r, new BugseeNetworkEventInfo("other") { Url = "u2" });
        Assert.Equal("orig", result!.Id);
        Assert.Equal("u2", result.Url);
    }

    [Fact]
    public void AnEventToRecordUsesTheEventStageAndBodyText()
    {
        var e = new BugseeNetworkEventInfo("e1")
        {
            Method = "PUT",
            Url = "u",
            BugseeNetworkEventType = BugseeNetworkEventType.Error,
            ResponseCode = 500,
            Body = 12345,
            ByteSize = 5,
            ShortError = "err",
            NoBodyReason = BugseeNetworkEventNoBodyReason.CantReadData,
            Timestamp = 9,
        };
        var r = CaptureConversions.ToRecord(e);
        Assert.Equal("e1", r.Id);
        Assert.Equal("Error", r.Stage);
        Assert.Equal("12345", r.Body);
        Assert.Equal("err", r.ShortError);
        Assert.Equal("CantReadData", r.NoBodyReason);
        Assert.Equal(9, r.TimestampMillis);
        Assert.Equal(500, r.ResponseCode);
    }

    [Fact]
    public void ABugseeNetworkEventWithoutAnIdHasAnEmptyId()
    {
        Assert.Equal(string.Empty, new BugseeNetworkEventInfo(null).Id);
    }

    [Fact]
    public void ABugseeLogEventDefaultsAreEmptyAndInvalid()
    {
        var e = new BugseeLogEvent();
        Assert.Equal(string.Empty, e.Text);
        Assert.Equal(BugseeLogLevel.Invalid, e.Level);
        Assert.Equal(string.Empty, new BugseeLogEvent(null, BugseeLogLevel.Info).Text);
    }
}
