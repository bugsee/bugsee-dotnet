using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>Console capture (plan D8) and the Trace/Debug listener (plan D7).</summary>
public class ConsoleAndTraceTests
{
    private sealed class FakeConsole : IConsoleSurface
    {
        public TextWriter Out { get; private set; } = new StringWriter();
        public TextWriter Error { get; private set; } = new StringWriter();
        public void SetOut(TextWriter writer) => Out = writer;
        public void SetError(TextWriter writer) => Error = writer;
    }

    private sealed class FakeTrace : ITraceSurface
    {
        public List<TraceListener> Listeners { get; } = new();
        public void Add(TraceListener listener) => Listeners.Add(listener);
        public void Remove(TraceListener listener) => Listeners.Remove(listener);
    }

    /// <summary>An original writer that reports what the echo table held when a line reached it.</summary>
    private sealed class ProbeWriter : StringWriter
    {
        private readonly Func<string> _probe;
        public List<string> Probes { get; } = new();
        public ProbeWriter(Func<string> probe) => _probe = probe;
        public override void Write(string? value)
        {
            if (value != null && value.Contains('\n')) Probes.Add(_probe());
            base.Write(value);
        }
    }

    private sealed class Scope : IDisposable
    {
        private readonly IDisposable _override;

        public Scope(bool neutral = false, bool launched = true, bool traceEchoed = false)
        {
            Native = new FakeNativeCapture(launched) { NativeEchoesTraceToProcessLog = traceEchoed };
            Time = new ManualTime();
            Console = new FakeConsole();
            Trace = new FakeTrace();
            INativeCapture seam = neutral ? NeutralCapture.Instance : Native;
            _override = FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(neutral ? null : NativePlatform.Android)).UseCapture(seam, Time, Time, Console, Trace));
        }

        public FakeNativeCapture Native { get; }
        public ManualTime Time { get; }
        public FakeConsole Console { get; }
        public FakeTrace Trace { get; }
        public CaptureEngine Engine => FacadeRuntime.Current.CaptureEngine;
        public IReadOnlyList<LogEvent> Logs => Native.Channel_.Logs5;
        public void Dispose() => _override.Dispose();
    }

    // ---- console ----

    [Fact]
    public void ACompletedLineIsForwardedToTheOriginalAndRecordedAsStdOutInfo()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        Bugsee.CaptureConsole(true);
        Assert.NotSame(original, s.Console.Out);
        s.Console.Out.WriteLine("hello");
        Assert.Equal("hello" + Environment.NewLine, original.ToString());
        var line = Assert.Single(s.Logs);
        Assert.Equal("hello", line.Text);
        Assert.Equal(LogSource.StdOut, line.Source);
        Assert.Equal(LogLevel.Info, line.Level);
    }

    private sealed class Wrapper : TextWriter
    {
        private readonly TextWriter _inner;
        public Wrapper(TextWriter inner) => _inner = inner;
        public override System.Text.Encoding Encoding => _inner.Encoding;
        public override void Write(string? value) => _inner.Write(value);
        public override void Write(char value) => _inner.Write(value);
    }

    [Fact]
    public void DisablingDoesNotClobberAWriterInstalledAfterTheTee()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        Bugsee.CaptureConsole(true);
        var foreign = new Wrapper(s.Console.Out);
        s.Console.SetOut(foreign);
        var foreignError = new Wrapper(s.Console.Error);
        s.Console.SetError(foreignError);
        Bugsee.CaptureConsole(false);
        Assert.Same(foreign, s.Console.Out);
        Assert.Same(foreignError, s.Console.Error);
        s.Console.Out.WriteLine("after");
        Assert.Equal("after" + Environment.NewLine, original.ToString());
        Assert.Empty(s.Logs);
    }

    [Fact]
    public void DisablingStillRestoresTheOriginalWhenTheTeeIsInstalled()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        Bugsee.CaptureConsole(true);
        Bugsee.CaptureConsole(false);
        Assert.Same(original, s.Console.Out);
    }

    [Fact]
    public void ReEnablingBehindAForeignWriterDoesNotCaptureTwice()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.SetOut(new Wrapper(s.Console.Out));
        Bugsee.CaptureConsole(false);
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("once");
        Assert.Single(s.Logs);
    }

    [Fact]
    public void ErrorOutputIsRecordedAsStdErrError()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Error.WriteLine("bad");
        var line = Assert.Single(s.Logs);
        Assert.Equal(LogSource.StdErr, line.Source);
        Assert.Equal(LogLevel.Error, line.Level);
    }

    [Fact]
    public void FragmentsAreJoinedIntoLinesAndAPartialLineWaits()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Out.Write("he");
        s.Console.Out.Write("llo\nwor");
        Assert.Equal(new[] { "hello" }, s.Logs.Select(l => l.Text));
        s.Console.Out.Write("ld\r\n");
        Assert.Equal(new[] { "hello", "world" }, s.Logs.Select(l => l.Text));
    }

    [Fact]
    public void CharacterAndArrayWritesAreCaptured()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Out.Write('a');
        s.Console.Out.Write(new[] { 'b', 'c', '\n' }, 0, 3);
        s.Console.Out.WriteLine(42);
        Assert.Equal(new[] { "abc", "42" }, s.Logs.Select(l => l.Text));
    }

    [Fact]
    public void EmptyLinesAreWrittenThroughButNotRecorded()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine();
        Assert.Equal(Environment.NewLine, original.ToString());
        Assert.Empty(s.Logs);
    }

    [Fact]
    public void TheEchoNoteIsRecordedBeforeTheLineReachesTheOriginalAndAfterTheForward()
    {
        using var s = new Scope();
        var creditsAtForward = -1;
        s.Native.Channel_.OnCall = c => { if (c == "log5") creditsAtForward = s.Engine.Echo.CreditsFor("hello"); };
        var probe = new ProbeWriter(() => s.Engine.Echo.CreditsFor("hello").ToString());
        s.Console.SetOut(probe);
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("hello");
        Assert.Equal(0, creditsAtForward);
        Assert.Equal(new[] { "1" }, probe.Probes);
    }

    [Fact]
    public void ANativeEchoOfAForwardedLineIsDroppedOnceAndTheForwardIsNot()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("hello");
        Assert.Single(s.Logs);
        Assert.Null(Assert.Single(s.Native.RunNativeLog(new LogEvent(null, "hello", LogLevel.Info, LogSource.StdOut, 5))));
        Assert.Equal("hello", Assert.Single(s.Native.RunNativeLog(new LogEvent(null, "hello", LogLevel.Info, LogSource.StdOut, 6)))!.Text);
    }

    [Fact]
    public void TheForwardedCopyThroughTheNativeFilterIsKeptAfterLaunch()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("hello");
        var forwarded = Assert.Single(s.Logs);
        Assert.Equal("hello", Assert.Single(s.Native.RunNativeLog(forwarded, fromWrapper: true))!.Text);
        // The native echo of the same line is still dropped once, and then the credit is spent.
        Assert.Null(Assert.Single(s.Native.RunNativeLog(new LogEvent(null, "hello", LogLevel.Info, LogSource.StdOut, 5))));
        Assert.Equal("hello", Assert.Single(s.Native.RunNativeLog(new LogEvent(null, "hello", LogLevel.Info, LogSource.StdOut, 6)))!.Text);
    }

    [Fact]
    public void ALineBufferedBeforeLaunchIsKeptWhenTheSdkFiltersItAfterTheFlush()
    {
        using var s = new Scope(launched: false);
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("early");
        Assert.Empty(s.Logs);
        s.Native.Holder.SetStatus(BugseePlugin.Internal.Lifecycle.SdkStatus.Launched);
        var forwarded = Assert.Single(s.Logs);
        Assert.Equal("early", Assert.Single(s.Native.RunNativeLog(forwarded, fromWrapper: true))!.Text);
    }

    [Fact]
    public void EnablingInstallsTheEchoDropAndDisablingRemovesItAndRestoresTheWriters()
    {
        using var s = new Scope();
        var outOriginal = s.Console.Out;
        var errOriginal = s.Console.Error;
        Bugsee.CaptureConsole(true);
        Assert.NotNull(s.Native.LogFilter);
        Bugsee.CaptureConsole(false);
        Assert.Null(s.Native.LogFilter);
        Assert.Same(outOriginal, s.Console.Out);
        Assert.Same(errOriginal, s.Console.Error);
        s.Console.Out.WriteLine("after");
        Assert.Empty(s.Logs);
    }

    [Fact]
    public void EnablingTwiceDoesNotWrapTwiceAndDisablingWhenOffDoesNothing()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        Bugsee.CaptureConsole(false);
        Assert.Same(original, s.Console.Out);
        Bugsee.CaptureConsole(true);
        var tee = s.Console.Out;
        Bugsee.CaptureConsole(true);
        Assert.Same(tee, s.Console.Out);
        s.Console.Out.WriteLine("once");
        Assert.Single(s.Logs);
        Assert.Equal(new[] { "log:set" }, s.Native.Calls);
    }

    [Fact]
    public void AUserFilterThatWritesToTheConsoleDoesNotLoopForever()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Native.Channel_.OnCall = c => { if (c == "log5") s.Console.Out.WriteLine("nested"); };
        s.Console.Out.WriteLine("outer");
        Assert.Equal(new[] { "outer" }, s.Logs.Select(l => l.Text));
    }

    [Fact]
    public void ALineWithoutANewlineIsCutAtTheCapSoMemoryStaysBounded()
    {
        using var s = new Scope();
        Bugsee.CaptureConsole(true);
        s.Console.Out.Write(new string('x', 40000));
        Assert.NotEmpty(s.Logs);
        Assert.All(s.Logs, l => Assert.True(l.Text!.Length <= 16384));
    }

    [Fact]
    public void AFailingChannelNeverBreaksTheAppsOutput()
    {
        using var s = new Scope();
        var original = s.Console.Out;
        s.Native.Channel_.ThrowOnLog = true;
        Bugsee.CaptureConsole(true);
        s.Console.Out.WriteLine("still printed");
        Assert.Equal("still printed" + Environment.NewLine, original.ToString());
    }

    [Fact]
    public void WithoutANativeSdkTheConsoleIsLeftAloneWithOneWarning()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = new Scope(neutral: true);
        var original = s.Console.Out;
        Bugsee.CaptureConsole(true);
        Assert.Same(original, s.Console.Out);
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }

    [Fact]
    public void TheInstanceFormCapturesTheConsoleToo()
    {
        using var s = new Scope();
        Bugsee.GetInstance().CaptureConsole(true);
        s.Console.Out.WriteLine("via instance");
        Assert.Single(s.Logs);
    }

    // ---- trace listener installation ----

    [Fact]
    public void InstallAddsOneListenerEvenWhenCalledTwiceAndUninstallRemovesIt()
    {
        using var s = new Scope();
        Bugsee.InstallTraceListener();
        Bugsee.InstallTraceListener();
        Assert.IsType<BugseeTraceListener>(Assert.Single(s.Trace.Listeners));
        Bugsee.UninstallTraceListener();
        Assert.Empty(s.Trace.Listeners);
        Bugsee.UninstallTraceListener();
        Assert.Empty(s.Trace.Listeners);
        Bugsee.InstallTraceListener();
        Assert.Single(s.Trace.Listeners);
    }

    [Fact]
    public void WithoutANativeSdkInstallDoesNothingWithOneWarning()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = new Scope(neutral: true);
        Bugsee.InstallTraceListener();
        Assert.Empty(s.Trace.Listeners);
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }

    // ---- trace-once (V finding logs.trace-once) ----

    [Fact]
    public void ALogcatCopyOfATraceLineIsDroppedOnceAndTheListenersLineIsNot()
    {
        using var s = new Scope(traceEchoed: true);
        var l = new BugseeTraceListener();
        l.WriteLine("trace text");
        Assert.Single(s.Logs);
        // the platform's default listener wrote the same text to logcat and the SDK captured it: the native copy is the echo
        Assert.Null(Assert.Single(s.Native.RunNativeLog(new LogEvent("app", "trace text", LogLevel.Debug, LogSource.Unknown, 5))));
        Assert.Equal("trace text", Assert.Single(s.Native.RunNativeLog(new LogEvent("app", "trace text", LogLevel.Debug, LogSource.Unknown, 6)))!.Text);
    }

    [Fact]
    public void TheFilterSeesATraceLineOnceNotTwice()
    {
        using var s = new Scope(traceEchoed: true);
        var seen = new List<string>();
        Bugsee.SetLogFilter(e => { seen.Add(e.Text); return e; });
        var l = new BugseeTraceListener();
        l.WriteLine("trace once");
        s.Native.RunNativeLog(Assert.Single(s.Logs), fromWrapper: true);
        s.Native.RunNativeLog(new LogEvent("app", "trace once", LogLevel.Debug, LogSource.Unknown, 5));
        Assert.Equal(new[] { "trace once" }, seen);
    }

    [Fact]
    public void WhereThePlatformDoesNotEchoTraceNothingIsInstalledAndNoLineIsDropped()
    {
        using var s = new Scope(traceEchoed: false);
        new BugseeTraceListener().WriteLine("trace text");
        Assert.Single(s.Logs);
        Assert.Null(s.Native.LogFilter);
        Assert.DoesNotContain("log:set", s.Native.Calls);
    }

    [Fact]
    public void ACategorisedWriteLineNotesNoCreditBecauseLogcatShowsADifferentText()
    {
        using var s = new Scope(traceEchoed: true);
        Bugsee.SetLogFilter(e => e); // keeps a native filter installed so the (absent) credit is observable
        new BugseeTraceListener().WriteLine("trace text", "mycat");
        Assert.Single(s.Logs);
        // the process-log copy carries the category, so the plain text never matches; an identical genuine line is kept, no credit is left behind
        Assert.Equal("trace text", Assert.Single(s.Native.RunNativeLog(new LogEvent("app", "trace text", LogLevel.Debug, LogSource.Unknown, 5)))!.Text);
    }

// ---- the listener itself ----

    [Fact]
    public void WriteLineBecomesADebugLine()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.WriteLine("trace text");
        var line = Assert.Single(s.Logs);
        Assert.Equal("trace text", line.Text);
        Assert.Equal(LogLevel.Debug, line.Level);
        Assert.Equal(LogSource.Custom, line.Source);
    }

    [Fact]
    public void WriteAccumulatesUntilWriteLine()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.Write("a");
        l.Write("b");
        Assert.Empty(s.Logs);
        l.WriteLine("c");
        Assert.Equal("abc", Assert.Single(s.Logs).Text);
    }

    [Fact]
    public void TheCategoryBecomesTheTag()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.WriteLine("m", "Net");
        Assert.Equal("Net", Assert.Single(s.Logs).Tag);
    }

    [Theory]
    [InlineData(TraceEventType.Critical, "Error")]
    [InlineData(TraceEventType.Error, "Error")]
    [InlineData(TraceEventType.Warning, "Warning")]
    [InlineData(TraceEventType.Information, "Info")]
    [InlineData(TraceEventType.Verbose, "Debug")]
    [InlineData(TraceEventType.Start, "Debug")]
    public void TraceEventTypesMapToLevels(TraceEventType type, string level)
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.TraceEvent(null, "Src", type, 1, "msg");
        var line = Assert.Single(s.Logs);
        Assert.Equal(level, line.Level.ToString());
        Assert.Equal("msg", line.Text);
        Assert.Equal("Src", line.Tag);
    }

    [Fact]
    public void TraceEventWithAFormatFormatsIt()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.TraceEvent(null, "Src", TraceEventType.Warning, 1, "{0}-{1}", "a", 2);
        Assert.Equal("a-2", Assert.Single(s.Logs).Text);
    }

    [Fact]
    public void FailIsAnErrorLine()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.Fail("assertion failed");
        var line = Assert.Single(s.Logs);
        Assert.Equal(LogLevel.Error, line.Level);
        Assert.Equal("assertion failed", line.Text);
    }

    [Fact]
    public void TheListenerNeverThrowsOnNullsOrWithoutANativeSdk()
    {
        using var s = new Scope(neutral: true);
        var l = new BugseeTraceListener();
        l.Write(null);
        l.WriteLine(null);
        l.WriteLine(null, null);
        l.TraceEvent(null, null!, TraceEventType.Error, 0, null);
        l.TraceEvent(null, null!, TraceEventType.Error, 0, "{0} {1}", "only-one");
        l.Fail(null);
    }

    [Fact]
    public void AFormatThatDoesNotMatchItsArgumentsIsDroppedNotThrown()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        l.TraceEvent(null, "Src", TraceEventType.Error, 0, "{0} {1}", "only-one");
        Assert.Empty(s.Logs);
    }

    [Fact]
    public void RealTraceOutputReachesTheListenerWhenItIsAdded()
    {
        using var s = new Scope();
        var l = new BugseeTraceListener();
        var listeners = new TraceSource("Bugsee.Test.Capture") { Switch = new SourceSwitch("all", "All") };
        listeners.Listeners.Clear();
        listeners.Listeners.Add(l);
        listeners.TraceEvent(TraceEventType.Warning, 7, "from a trace source");
        Assert.Equal("from a trace source", Assert.Single(s.Logs).Text);
    }

    private sealed class HookedConsole : IConsoleSurface
    {
        public TextWriter Original { get; } = new StringWriter();
        public TextWriter Out { get; private set; }
        public TextWriter Error { get; private set; } = new StringWriter();
        public HookedConsole() => Out = Original;
        public void SetOut(TextWriter writer) => Out = writer;
        public void SetError(TextWriter writer) => Error = writer;
        public bool OutIsOriginal => ReferenceEquals(Out, Original);
    }

    [Fact]
    public void ConcurrentDisableDuringEnableLeavesNoTeeBehind()
    {
        var console = new HookedConsole();
        var native = new FakeNativeCapture(true);
        var runtime = new FacadeRuntime(new FakeNativeCore(NativePlatform.Android))
            .UseCapture(native, new ManualTime(), new ManualTime(), console, new FakeTrace());
        var capture = new ConsoleCapture(runtime.CaptureEngine, console);
        System.Threading.Thread? disable = null;
        native.OnFirstSetLogFilter = () =>
        {
            disable = new System.Threading.Thread(() => capture.SetEnabled(false));
            disable.Start();
            disable.Join(TimeSpan.FromMilliseconds(300)); // under a single critical section the disable waits for the enable to finish
        };

        capture.SetEnabled(true);
        disable!.Join();

        // Whatever the order, the flag and the console must agree: no tee while disabled.
        Assert.Equal(!capture.IsEnabled, console.OutIsOriginal);
    }
}
