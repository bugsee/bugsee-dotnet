using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Tests.Channel;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>Submission through the wrapper channel and the user filter slots (plan D1, D2, D3, D5).</summary>
public class CaptureEngineTests
{
    private static (CaptureEngine Engine, FakeNativeCapture Native, ManualTime Time) Make(bool launched = true)
    {
        var native = new FakeNativeCapture(launched);
        var time = new ManualTime();
        return (new CaptureEngine(native, time, time), native, time);
    }

    private static LogEvent Line(string text, LogSource source = LogSource.StdOut)
        => new LogEvent("tag", text, LogLevel.Info, source, 5);

    [Fact]
    public void WithoutANativeSdkNothingIsAvailableAndNothingIsSubmitted()
    {
        var engine = new CaptureEngine(NeutralCapture.Instance, new ManualTime(), new ManualTime());
        Assert.False(engine.IsAvailable);
        Assert.False(engine.AddLog("t", "x", LogLevel.Info, LogSource.Custom));
        Assert.False(engine.AddNetworkEvent(T.Net("a")));
        Assert.False(engine.AddBreadcrumb(T.Crumb("c")));
    }

    [Fact]
    public void ALogReachesTheChannelWithTagLevelAndSource()
    {
        var (engine, native, _) = Make();
        Assert.True(engine.IsAvailable);
        Assert.True(engine.AddLog("cat", "hello", LogLevel.Warning, LogSource.Custom));
        var sent = Assert.Single(native.Channel_.Logs5);
        Assert.Equal("cat", sent.Tag);
        Assert.Equal("hello", sent.Text);
        Assert.Equal(LogLevel.Warning, sent.Level);
        Assert.Equal(LogSource.Custom, sent.Source);
    }

    [Fact]
    public void ALogWithoutTextIsRefused()
    {
        var (engine, native, _) = Make();
        Assert.False(engine.AddLog("t", null, LogLevel.Info, LogSource.Custom));
        Assert.Empty(native.Channel_.Calls);
    }

    [Fact]
    public void ANetworkEventAlwaysRequiresFiltering()
    {
        var (engine, native, _) = Make();
        Assert.True(engine.AddNetworkEvent(T.Net("n1")));
        var (e, requiresFiltering) = Assert.Single(native.Channel_.Network);
        Assert.Equal("n1", e.Id);
        Assert.True(requiresFiltering);
    }

    [Fact]
    public void ABreadcrumbReachesTheChannel()
    {
        var (engine, native, _) = Make();
        Assert.True(engine.AddBreadcrumb(T.Crumb("hello")));
        Assert.Equal("hello", Assert.Single(native.Channel_.Crumbs).Crumb.Message);
    }

    [Fact]
    public void ABreadcrumbWithAnUnknownLevelIsRefused()
    {
        var (engine, native, _) = Make();
        Assert.False(engine.AddBreadcrumb(T.Crumb("hello", level: "loud")));
        Assert.Empty(native.Channel_.Crumbs);
    }

    [Fact]
    public void SubmissionsBeforeLaunchAreKeptAndSentAfter()
    {
        var (engine, native, _) = Make(launched: false);
        Assert.True(engine.AddLog("t", "early", LogLevel.Info, LogSource.Custom));
        Assert.Empty(native.Channel_.Calls);
        native.Holder.SetStatus(BugseePlugin.Internal.Lifecycle.SdkStatus.Launched);
        Assert.Single(native.Channel_.Logs5);
    }

    // ---- pre-submit (wrapper) filters coexist with the native user filter ----

    [Fact]
    public void APreSubmitFilterRunsBeforeTheChannelAndCanRedactOrDrop()
    {
        var (engine, native, _) = Make();
        engine.SetPreSubmitLogFilter(ManagedFilters.FromSync<LogEvent>(l => l.Text == "drop me" ? null : l.With("[redacted]", l.TimestampMillis)));
        engine.AddLog("t", "drop me", LogLevel.Info, LogSource.Custom);
        engine.AddLog("t", "token=abc", LogLevel.Info, LogSource.Custom);
        Assert.Equal("[redacted]", Assert.Single(native.Channel_.Logs5).Text);
    }

    [Fact]
    public void APreSubmitFilterThatThrowsDropsTheLine()
    {
        var (engine, native, _) = Make();
        engine.SetPreSubmitLogFilter((l, d) => throw new InvalidOperationException("boom"));
        Assert.True(engine.AddLog("t", "x", LogLevel.Info, LogSource.Custom));
        Assert.Empty(native.Channel_.Calls);
    }

    [Fact]
    public void ThePreSubmitNetworkFilterRunsAndTheSubmitStillRequiresFiltering()
    {
        var (engine, native, _) = Make();
        engine.SetPreSubmitNetworkFilter(ManagedFilters.FromSync<NetworkEventRecord>(e =>
            new NetworkEventRecord(e.Id, e.Method, "https://x.invalid/", e.Stage, e.ResponseCode, e.StatusText, e.Headers, e.Body, e.Size)));
        engine.AddNetworkEvent(new NetworkEventRecord("a", "GET", "https://x.invalid/?token=1", "Before", 0, null, null, null, 0));
        var (e2, requiresFiltering) = Assert.Single(native.Channel_.Network);
        Assert.Equal("https://x.invalid/", e2.Url);
        Assert.True(requiresFiltering);
    }

    [Fact]
    public void ThePreSubmitBreadcrumbFilterRuns()
    {
        var (engine, native, _) = Make();
        engine.SetPreSubmitBreadcrumbFilter(ManagedFilters.FromSync<BreadcrumbRecord>(c => c.Message == "drop" ? null : c));
        engine.AddBreadcrumb(T.Crumb("drop"));
        engine.AddBreadcrumb(T.Crumb("keep"));
        Assert.Equal("keep", Assert.Single(native.Channel_.Crumbs).Crumb.Message);
    }

    [Fact]
    public void WrapperAndUserLogFiltersCoexist()
    {
        var (engine, native, _) = Make();
        var seenByUser = new List<string?>();
        engine.SetPreSubmitLogFilter(ManagedFilters.FromSync<LogEvent>(l => l.With("[wrapper]", l.TimestampMillis)));
        engine.SetUserLogFilter((l, d) => { seenByUser.Add(l.Text); d(l); });

        engine.AddLog("t", "secret", LogLevel.Info, LogSource.Custom);
        var channelLine = Assert.Single(native.Channel_.Logs5);
        Assert.Equal("[wrapper]", channelLine.Text);

        // The SDK now runs its native filter on what came through the channel: the user's filter sees the wrapper's result.
        var decisions = native.RunNativeLog(channelLine);
        Assert.Equal(new[] { "[wrapper]" }, seenByUser);
        Assert.Equal("[wrapper]", Assert.Single(decisions)!.Text);
    }

    // ---- user log filter: installation ----

    [Fact]
    public void SettingTheUserLogFilterInstallsTheNativeFilterBeforeReturning()
    {
        var (engine, native, _) = Make();
        Assert.Null(native.LogFilter);
        engine.SetUserLogFilter((l, d) => d(l));
        Assert.NotNull(native.LogFilter);
        Assert.Equal(new[] { "log:set" }, native.Calls);
    }

    [Fact]
    public void ClearingTheUserLogFilterRemovesTheNativeFilterWhenNothingElseNeedsIt()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => d(l));
        engine.SetUserLogFilter(null);
        Assert.Null(native.LogFilter);
        Assert.Equal(new[] { "log:set", "log:clear" }, native.Calls);
    }

    [Fact]
    public void TheNativeFilterStaysWhileEchoDropIsRequired()
    {
        var (engine, native, _) = Make();
        engine.SetEchoDropRequired(true);
        Assert.NotNull(native.LogFilter);
        engine.SetUserLogFilter((l, d) => d(l));
        engine.SetUserLogFilter(null);
        Assert.NotNull(native.LogFilter);
        engine.SetEchoDropRequired(false);
        Assert.Null(native.LogFilter);
    }

    [Fact]
    public void WithoutAnythingToDoNoNativeCallIsMade()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter(null);
        engine.SetEchoDropRequired(false);
        Assert.Empty(native.Calls);
    }

    // ---- user log filter: decisions ----

    [Fact]
    public void ThePassThroughFilterKeepsTheLine()
    {
        var (engine, native, _) = Make();
        engine.SetEchoDropRequired(true);
        var decisions = native.RunNativeLog(Line("plain"));
        Assert.Equal("plain", Assert.Single(decisions)!.Text);
    }

    [Fact]
    public void TheUserFilterCanRedact()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => d(l.With("[x]", l.TimestampMillis)));
        Assert.Equal("[x]", Assert.Single(native.RunNativeLog(Line("secret")))!.Text);
    }

    [Fact]
    public void TheUserFilterCanDrop()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => d(null));
        Assert.Null(Assert.Single(native.RunNativeLog(Line("secret"))));
    }

    [Fact]
    public void AFilterThatThrowsDropsTheLineOnce()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => throw new InvalidOperationException("SECRET"));
        Assert.Null(Assert.Single(native.RunNativeLog(Line("x"))));
    }

    [Fact]
    public void AFilterThatAnswersThenThrowsKeepsItsAnswer()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => { d(l); throw new InvalidOperationException("late"); });
        Assert.Equal("x", Assert.Single(native.RunNativeLog(Line("x")))!.Text);
    }

    [Fact]
    public void ASecondDecisionIsIgnored()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => { d(l); d(null); });
        Assert.Single(native.RunNativeLog(Line("x")));
    }

    [Fact]
    public void AFilterThatNeverAnswersDropsTheLineAtTheDeadlineAndALateReplyIsIgnored()
    {
        var (engine, native, time) = Make();
        Action<LogEvent?>? reply = null;
        engine.SetUserLogFilter((l, d) => reply = d);
        var decisions = native.RunNativeLog(Line("x"));
        Assert.Empty(decisions);
        time.Advance(TimeSpan.FromSeconds(8));
        Assert.Empty(decisions);
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(Assert.Single(decisions));
        reply!(Line("late"));
        Assert.Single(decisions);
    }

    [Fact]
    public void AnAsynchronousAnswerInTimeIsDelivered()
    {
        var (engine, native, time) = Make();
        Action<LogEvent?>? reply = null;
        engine.SetUserLogFilter((l, d) => reply = d);
        var decisions = native.RunNativeLog(Line("x"));
        time.Advance(TimeSpan.FromSeconds(3));
        reply!(Line("kept"));
        Assert.Equal("kept", Assert.Single(decisions)!.Text);
        time.Advance(TimeSpan.FromSeconds(30));
        Assert.Single(decisions);
    }

    [Fact]
    public void TooManyUndecidedLinesAreDroppedImmediately()
    {
        var (engine, native, _) = Make();
        engine.SetUserLogFilter((l, d) => { });
        List<LogEvent?>? last = null;
        for (var i = 0; i < 300; i++) last = native.RunNativeLog(Line("x" + i));
        Assert.Null(Assert.Single(last!));
    }

    // ---- console echo ----

    [Fact]
    public void AnEchoOfAForwardedConsoleLineIsDroppedBeforeTheUserFilterSeesIt()
    {
        var (engine, native, _) = Make();
        var seen = new List<string?>();
        engine.SetUserLogFilter((l, d) => { seen.Add(l.Text); d(l); });
        engine.Echo.NoteForwarded("hello\n");

        Assert.Null(Assert.Single(native.RunNativeLog(Line("hello"))));
        Assert.Empty(seen);

        // The credit is spent: the next equal line is a genuine line.
        Assert.Equal("hello", Assert.Single(native.RunNativeLog(Line("hello")))!.Text);
        Assert.Equal(new[] { "hello" }, seen);
    }

    [Fact]
    public void AProtectedLineIsNeverDroppedAsAnEcho()
    {
        var (engine, native, _) = Make();
        engine.SetEchoDropRequired(true);
        engine.Echo.NoteForwarded("hello");
        Assert.Equal("hello", Assert.Single(native.RunNativeLog(Line("hello"), isProtected: true))!.Text);
    }

    [Fact]
    public void AnEchoIsDroppedEvenWithoutAUserFilterWhenEchoDropIsRequired()
    {
        var (engine, native, _) = Make();
        engine.SetEchoDropRequired(true);
        engine.Echo.NoteForwarded("hello");
        Assert.Null(Assert.Single(native.RunNativeLog(Line("hello"))));
    }

    // ---- network and breadcrumb user filters ----

    [Fact]
    public void TheUserNetworkFilterIsInstalledAndCanDrop()
    {
        var (engine, native, _) = Make();
        engine.SetUserNetworkFilter((e, d) => d(null));
        Assert.Equal(new[] { "net:set" }, native.Calls);
        var decisions = new List<NetworkEventRecord?>();
        native.NetworkFilter!(T.Net("a"), decisions.Add);
        Assert.Null(Assert.Single(decisions));
        engine.SetUserNetworkFilter(null);
        Assert.Null(native.NetworkFilter);
    }

    [Fact]
    public void AThrowingNetworkFilterDropsTheEvent()
    {
        var (engine, native, _) = Make();
        engine.SetUserNetworkFilter((e, d) => throw new InvalidOperationException("SECRET"));
        var decisions = new List<NetworkEventRecord?>();
        native.NetworkFilter!(T.Net("a"), decisions.Add);
        Assert.Null(Assert.Single(decisions));
    }

    [Fact]
    public void TheNetworkFilterDeadlineDropsTheEvent()
    {
        var (engine, native, time) = Make();
        engine.SetUserNetworkFilter((e, d) => { });
        var decisions = new List<NetworkEventRecord?>();
        native.NetworkFilter!(T.Net("a"), decisions.Add);
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Null(Assert.Single(decisions));
    }

    [Fact]
    public void TheUserBreadcrumbFilterIsInstalledAndRedacts()
    {
        var (engine, native, _) = Make();
        engine.SetUserBreadcrumbFilter((c, d) => d(c.With(1)));
        Assert.Equal(new[] { "crumb:set" }, native.Calls);
        var decisions = new List<BreadcrumbRecord?>();
        native.BreadcrumbFilter!(T.Crumb("x"), decisions.Add);
        Assert.Equal(1, Assert.Single(decisions)!.TimestampMillis);
        engine.SetUserBreadcrumbFilter(null);
        Assert.Null(native.BreadcrumbFilter);
    }

    [Fact]
    public void AnAndroidBreadcrumbFilterHasNoShortDeadline()
    {
        var (engine, native, time) = Make();
        engine.SetUserBreadcrumbFilter((c, d) => { });
        var decisions = new List<BreadcrumbRecord?>();
        native.BreadcrumbFilter!(T.Crumb("x"), decisions.Add);
        time.Advance(TimeSpan.FromSeconds(60));
        Assert.Empty(decisions);
    }

    [Fact]
    public void AnIosBreadcrumbFilterIsDroppedAtTheDeadline()
    {
        var native = new FakeNativeCapture(true, ChannelPlatformFacts.Ios);
        var time = new ManualTime();
        var engine = new CaptureEngine(native, time, time);
        engine.SetUserBreadcrumbFilter((c, d) => { });
        var decisions = new List<BreadcrumbRecord?>();
        native.BreadcrumbFilter!(T.Crumb("x"), decisions.Add);
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Null(Assert.Single(decisions));
    }

    [Fact]
    public void ADecideCallbackThatThrowsNeverEscapes()
    {
        var (engine, native, _) = Make();
        engine.SetUserNetworkFilter((e, d) => d(e));
        native.NetworkFilter!(T.Net("a"), _ => throw new InvalidOperationException("native"));
    }

    [Fact]
    public void TheNetworkBodyLimitComesFromTheSeam()
    {
        var (engine, native, _) = Make();
        native.MaxBytes = 1234;
        Assert.Equal(1234, engine.MaxNetworkBodyBytes);
    }
}
