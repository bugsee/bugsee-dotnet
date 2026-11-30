using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The public capture members over the fake seam (plan D1, D2, D5) and on the neutral platform (rule 9).</summary>
public class BugseeCaptureTests
{
    private sealed class Scope : IDisposable
    {
        private readonly IDisposable _override;

        public Scope(FakeNativeCapture native, ManualTime time)
        {
            Native = native;
            Time = time;
            _override = FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Android)).UseCapture(native, time, time));
        }

        public FakeNativeCapture Native { get; }
        public ManualTime Time { get; }
        public void Dispose() => _override.Dispose();
    }

    private static Scope Fake(bool launched = true) => new(new FakeNativeCapture(launched), new ManualTime());

    private static LogEvent Line(string text, LogLevel level = LogLevel.Info) => new("tag", text, level, LogSource.StdOut, 5);

    // ---- log filter: handler form ----

    [Fact]
    public void ALogHandlerSeesTextAndLevelAndCanRedactThroughItsDecision()
    {
        using var s = Fake();
        BugseeLogLevel seenLevel = default;
        string? seenText = null;
        Bugsee.SetLogFilter((e, decision) =>
        {
            seenText = e.Text;
            seenLevel = e.Level;
            e.Text = "[redacted]";
            e.Level = BugseeLogLevel.Warning;
            decision(e);
        });
        var d = Assert.Single(s.Native.RunNativeLog(Line("pw=1", LogLevel.Info)));
        Assert.Equal("pw=1", seenText);
        Assert.Equal(BugseeLogLevel.Info, seenLevel);
        Assert.Equal("[redacted]", d!.Text);
        Assert.Equal(LogLevel.Warning, d.Level);
        Assert.Equal("tag", d.Tag);
    }

    [Fact]
    public void ALogHandlerCanDropThroughNull()
    {
        using var s = Fake();
        Bugsee.SetLogFilter((e, decision) => decision(null));
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("x"))));
    }

    [Fact]
    public void ALogHandlerThatThrowsDropsTheLineAndWarnsWithoutItsMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Bugsee.SetLogFilter((e, decision) => throw new InvalidOperationException("SECRET-VALUE-123"));
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("x"))));
        var warning = Assert.Single(log.Messages);
        Assert.Contains("SetLogFilter", warning);
        Assert.Contains("InvalidOperationException", warning);
        Assert.DoesNotContain("SECRET", warning);
    }

    [Fact]
    public void ALogHandlerMayAnswerLater()
    {
        using var s = Fake();
        Action<IBugseeLogEvent?>? later = null;
        Bugsee.SetLogFilter((e, decision) => later = decision);
        var decisions = s.Native.RunNativeLog(Line("x"));
        Assert.Empty(decisions);
        s.Time.Advance(TimeSpan.FromSeconds(2));
        later!(new BugseeLogEvent("kept", BugseeLogLevel.Info));
        Assert.Equal("kept", Assert.Single(decisions)!.Text);
    }

    [Fact]
    public void ANullHandlerClearsTheFilter()
    {
        using var s = Fake();
        Bugsee.SetLogFilter((e, decision) => decision(e));
        Assert.NotNull(s.Native.LogFilter);
        Bugsee.SetLogFilter((Action<IBugseeLogEvent, Action<IBugseeLogEvent?>>?)null);
        Assert.Null(s.Native.LogFilter);
    }

    [Fact]
    public void ClearLogFilterClearsTheFilter()
    {
        using var s = Fake();
        Bugsee.SetLogFilter(e => e);
        Bugsee.ClearLogFilter();
        Assert.Null(s.Native.LogFilter);
    }

    [Fact]
    public void ReplacingTheLogFilterUsesTheNewOneWithoutReinstalling()
    {
        using var s = Fake();
        Bugsee.SetLogFilter(e => { e.Text = "one"; return e; });
        Bugsee.SetLogFilter(e => { e.Text = "two"; return e; });
        Assert.Equal("two", Assert.Single(s.Native.RunNativeLog(Line("x")))!.Text);
        Assert.Equal(new[] { "log:set" }, s.Native.Calls);
    }

    // ---- log filter: function form ----

    [Fact]
    public void ALogFunctionCanRedact()
    {
        using var s = Fake();
        Bugsee.SetLogFilter(e => new BugseeLogEvent(e.Text.Replace("secret", "***"), e.Level));
        Assert.Equal("a *** b", Assert.Single(s.Native.RunNativeLog(Line("a secret b")))!.Text);
    }

    [Fact]
    public void ALogFunctionReturningNullDrops()
    {
        using var s = Fake();
        Bugsee.SetLogFilter(e => null);
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("x"))));
    }

    [Fact]
    public void ALogFunctionThatThrowsDropsAndWarnsWithoutItsMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Bugsee.SetLogFilter(e => throw new InvalidOperationException("SECRET-VALUE-123"));
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("x"))));
        Assert.DoesNotContain("SECRET", Assert.Single(log.Messages));
    }

    [Fact]
    public void ALogFilterDoesNotSeeALineTheEchoDropRemoved()
    {
        using var s = Fake();
        var calls = 0;
        Bugsee.SetLogFilter(e => { calls++; return e; });
        FacadeRuntime.Current.CaptureEngine.Echo.NoteForwarded("hello");
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("hello"))));
        Assert.Equal(0, calls);
    }

    // ---- network filter ----

    private static NetworkEventRecord Net(string id, string url = "https://x.invalid/?token=1")
        => new(id, "GET", url, "Before", 0, null, null, null, 0);

    [Fact]
    public void ANetworkHandlerCanRedactAndKeepsTheId()
    {
        using var s = Fake();
        Bugsee.SetNetworkEventFilter((e, decision) =>
        {
            e.Url = "https://x.invalid/";
            decision(e);
        });
        var decisions = new List<NetworkEventRecord?>();
        s.Native.NetworkFilter!(Net("n1"), decisions.Add);
        var kept = Assert.Single(decisions);
        Assert.Equal("n1", kept!.Id);
        Assert.Equal("https://x.invalid/", kept.Url);
    }

    [Fact]
    public void ANetworkHandlerCanDropAndThrowingDrops()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Bugsee.SetNetworkEventFilter((e, decision) => decision(null));
        var decisions = new List<NetworkEventRecord?>();
        s.Native.NetworkFilter!(Net("a"), decisions.Add);
        Assert.Null(Assert.Single(decisions));

        Bugsee.SetNetworkEventFilter((Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>>)((e, decision) => throw new InvalidOperationException("SECRET-VALUE-123")));
        decisions.Clear();
        s.Native.NetworkFilter!(Net("b"), decisions.Add);
        Assert.Null(Assert.Single(decisions));
        Assert.DoesNotContain("SECRET", Assert.Single(log.Messages));
    }

    [Fact]
    public void ANetworkFunctionRedactsDropsAndFailsClosed()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Bugsee.SetNetworkEventFilter(e => { e.Url = "https://x.invalid/"; return e; });
        var decisions = new List<NetworkEventRecord?>();
        s.Native.NetworkFilter!(Net("a"), decisions.Add);
        Assert.Equal("https://x.invalid/", Assert.Single(decisions)!.Url);

        Bugsee.SetNetworkEventFilter(e => null);
        decisions.Clear();
        s.Native.NetworkFilter!(Net("a"), decisions.Add);
        Assert.Null(Assert.Single(decisions));

        Bugsee.SetNetworkEventFilter(e => throw new InvalidOperationException("SECRET-VALUE-123"));
        decisions.Clear();
        s.Native.NetworkFilter!(Net("a"), decisions.Add);
        Assert.Null(Assert.Single(decisions));
        Assert.DoesNotContain("SECRET", Assert.Single(log.Messages));
    }

    [Fact]
    public void ClearNetworkEventFilterRemovesIt()
    {
        using var s = Fake();
        Bugsee.SetNetworkEventFilter(e => e);
        Assert.NotNull(s.Native.NetworkFilter);
        Bugsee.ClearNetworkEventFilter();
        Assert.Null(s.Native.NetworkFilter);
        Bugsee.SetNetworkEventFilter(e => e);
        Bugsee.SetNetworkEventFilter((Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>>?)null);
        Assert.Null(s.Native.NetworkFilter);
    }

    // ---- AddLogEntry / AddNetworkEvent ----

    [Fact]
    public void AddLogEntryReachesTheChannelAsACustomLine()
    {
        using var s = Fake();
        Assert.True(Bugsee.AddLogEntry("cat", "hello", BugseeLogLevel.Error));
        var sent = Assert.Single(s.Native.Channel_.Logs5);
        Assert.Equal("cat", sent.Tag);
        Assert.Equal("hello", sent.Text);
        Assert.Equal(LogLevel.Error, sent.Level);
        Assert.Equal(LogSource.Custom, sent.Source);
    }

    [Fact]
    public void AddLogEntryDefaultsToDebug()
    {
        using var s = Fake();
        Bugsee.AddLogEntry(null, "hello");
        Assert.Equal(LogLevel.Debug, Assert.Single(s.Native.Channel_.Logs5).Level);
    }

    [Fact]
    public void AddLogEntryWithoutTextIsRefusedWithAWarningThatNamesTheParameterOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Assert.False(Bugsee.AddLogEntry("t", null));
        Assert.Empty(s.Native.Channel_.Calls);
        var warning = Assert.Single(log.Messages);
        Assert.Contains("message", warning);
    }

    [Fact]
    public void AddNetworkEventSendsARecordRequiringFiltering()
    {
        using var s = Fake();
        var e = new BugseeNetworkEventInfo("e1") { Method = "GET", Url = "https://x.invalid/", BugseeNetworkEventType = BugseeNetworkEventType.Complete, ResponseCode = 200 };
        Assert.True(Bugsee.AddNetworkEvent(e));
        var (sent, requiresFiltering) = Assert.Single(s.Native.Channel_.Network);
        Assert.True(requiresFiltering);
        Assert.Equal("e1", sent.Id);
        Assert.Equal("Complete", sent.Stage);
        Assert.Equal(200, sent.ResponseCode);
    }

    [Fact]
    public void AddNetworkEventWithNullIsRefused()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        Assert.False(Bugsee.AddNetworkEvent(null));
        Assert.Empty(s.Native.Channel_.Network);
        Assert.Contains("networkEvent", Assert.Single(log.Messages));
    }

    // ---- never throws, instance form, neutral ----

    [Fact]
    public void AThrowingSeamNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        s.Native.ThrowOnRead = true;
        Assert.False(Bugsee.AddLogEntry("t", "x"));
        Assert.False(Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("a")));
        Bugsee.SetLogFilter(e => e);
        Bugsee.ClearLogFilter();
        Bugsee.SetNetworkEventFilter(e => e);
        Bugsee.ClearNetworkEventFilter();
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void AThrowingFilterInstallNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = Fake();
        s.Native.ThrowOnSet = true;
        Bugsee.SetLogFilter(e => e);
        Bugsee.SetNetworkEventFilter(e => e);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
        Assert.Equal(2, log.Messages.Count);
    }

    [Fact]
    public void TheInstanceFormUsesTheSameState()
    {
        using var s = Fake();
        var instance = Bugsee.GetInstance();
        Assert.True(instance.AddLogEntry("t", "via instance", BugseeLogLevel.Info));
        Assert.Equal("via instance", Assert.Single(s.Native.Channel_.Logs5).Text);
        instance.SetLogFilter(e => null);
        Assert.Null(Assert.Single(s.Native.RunNativeLog(Line("x"))));
        instance.ClearLogFilter();
        Assert.Null(s.Native.LogFilter);
    }

    [Fact]
    public void WithoutANativeSdkMembersDropAndReturnFalseWithOneWarning()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.False(Bugsee.IsSupported);
        Assert.False(Bugsee.AddLogEntry("t", "x"));
        Assert.False(Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("a")));
        Bugsee.SetLogFilter(e => e);
        Bugsee.ClearLogFilter();
        Bugsee.SetNetworkEventFilter(e => e);
        Bugsee.ClearNetworkEventFilter();
        var warning = Assert.Single(log.Messages);
        Assert.Contains("no native Bugsee SDK", warning);
    }

    [Fact]
    public void WithoutANativeSdkAddNetworkEventAloneAlsoWarnsOnce()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.False(Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("a")));
        Assert.Contains("AddNetworkEvent", Assert.Single(log.Messages));
    }

    [Fact]
    public void WithoutANativeSdkAddLogEntryAloneAlsoWarnsOnce()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.False(Bugsee.AddLogEntry("t", "x"));
        Assert.Contains("AddLogEntry", Assert.Single(log.Messages));
    }
}
