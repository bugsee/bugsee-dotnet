using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The part of the native log filter adapter that can run on the host (plan phase (b), rows D1 and D8).</summary>
public class NativeLogGlueTests
{
    private sealed class Entry : INativeLogEntry
    {
        public string? Tag { get; set; } = "tag";
        public string? Text { get; set; } = "hello";
        public string? LevelName { get; set; } = "Info";
        public string? SourceName { get; set; } = "StdOut";
        public List<(string? Text, string? Level)> Writes { get; } = new();
        public bool ThrowOnWrite { get; set; }

        public void Write(string? text, string? levelName)
        {
            if (ThrowOnWrite) throw new InvalidOperationException("native says SECRET-VALUE-123");
            Writes.Add((text, levelName));
            Text = text;
        }
    }

    private sealed class Outcome
    {
        public int Kept;
        public int Dropped;
    }

    private static Outcome Run(Entry e, NativeLogFilter filter)
    {
        var o = new Outcome();
        NativeLogGlue.Run(e, filter, () => o.Kept++, () => o.Dropped++);
        return o;
    }

    [Fact]
    public void TheFilterSeesTagTextLevelAndSource()
    {
        LogEvent? seen = null;
        var o = Run(new Entry { SourceName = "StdErr", LevelName = "Warning" }, (line, p, w, d) => { seen = line; d(line); });
        Assert.Equal("tag", seen!.Tag);
        Assert.Equal("hello", seen.Text);
        Assert.Equal(LogLevel.Warning, seen.Level);
        Assert.Equal(LogSource.StdErr, seen.Source);
        Assert.Equal(1, o.Kept);
    }

    [Fact]
    public void AnUnknownSourceOrLevelNameIsUnknownNotAnError()
    {
        LogEvent? seen = null;
        Run(new Entry { SourceName = "Strange", LevelName = "Loud" }, (line, p, w, d) => { seen = line; d(line); });
        Assert.Equal(LogSource.Unknown, seen!.Source);
        Assert.Null(seen.Level);
    }

    [Fact]
    public void AMissingSourceIsAnEchoCandidateAndNotProtected()
    {
        bool? prot = null;
        Run(new Entry { SourceName = null }, (line, p, w, d) => { prot = p; d(line); });
        Assert.False(prot);
    }

    [Theory]
    [InlineData("StdOut", false)]
    [InlineData("StdErr", false)]
    [InlineData("Unknown", false)]
    [InlineData("Custom", true)]
    [InlineData("WebView", true)]
    public void OnlyTheAppsOwnSourcesAreProtected(string source, bool expected)
    {
        bool? prot = null;
        Run(new Entry { SourceName = source }, (line, p, w, d) => { prot = p; d(line); });
        Assert.Equal(expected, prot);
    }

    [Fact]
    public void AKeptLineWritesTheFiltersTextAndLevelBackThenKeeps()
    {
        var e = new Entry();
        var o = Run(e, (line, p, w, d) => d(new LogEvent(line.Tag, "redacted", LogLevel.Error, line.Source, 0)));
        Assert.Equal(("redacted", "Error"), Assert.Single(e.Writes));
        Assert.Equal(1, o.Kept);
        Assert.Equal(0, o.Dropped);
    }

    [Fact]
    public void ANullDecisionDropsAndWritesNothing()
    {
        var e = new Entry();
        var o = Run(e, (line, p, w, d) => d(null));
        Assert.Empty(e.Writes);
        Assert.Equal(0, o.Kept);
        Assert.Equal(1, o.Dropped);
    }

    [Fact]
    public void ALevelTheFilterLeftUnsetKeepsTheNativeLevel()
    {
        var e = new Entry();
        Run(e, (line, p, w, d) => d(new LogEvent(line.Tag, "x", null, line.Source, 0)));
        Assert.Equal(("x", null), Assert.Single(e.Writes));
    }

    [Fact]
    public void AThrowingFilterDropsTheLine()
    {
        var o = Run(new Entry(), (line, p, w, d) => throw new InvalidOperationException("SECRET-VALUE-123"));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void AFailingWriteBackDropsInsteadOfKeepingTheUnfilteredText()
    {
        var o = Run(new Entry { ThrowOnWrite = true }, (line, p, w, d) => d(new LogEvent(line.Tag, "x", LogLevel.Info, line.Source, 0)));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void AThrowingKeepIsContained()
    {
        var e = new Entry();
        NativeLogGlue.Run(e, (line, p, w, d) => d(line), () => throw new InvalidOperationException("x"), () => { });
    }

    [Fact]
    public void TheDecisionCountsOnce()
    {
        var o = new Outcome();
        NativeLogGlue.Run(new Entry(), (line, p, w, d) => { d(line); d(null); d(line); }, () => o.Kept++, () => o.Dropped++);
        Assert.Equal(1, o.Kept);
        Assert.Equal(0, o.Dropped);
    }

    [Fact]
    public void AReplyAfterTheDecisionHasFinishedNeverWritesTheEntry()
    {
        var e = new Entry();
        var o = new Outcome();
        NativeLogGlue.Run(e, (line, p, w, d) => { d(null); d(new LogEvent("t", "late", LogLevel.Info, LogSource.StdOut, -1)); }, () => o.Kept++, () => o.Dropped++);
        Assert.Empty(e.Writes);
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void ALineSubmittedInsideTheScopeIsFromTheWrapper()
    {
        bool? wrapper = null;
        using (SubmitScope.Enter())
        {
            Run(new Entry(), (line, p, w, d) => { wrapper = w; d(line); });
        }
        Assert.True(wrapper);
        Run(new Entry(), (line, p, w, d) => { wrapper = w; d(line); });
        Assert.False(wrapper);
    }

    [Fact]
    public void AThrowingKeepOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<LogEvent?>? later = null;
        NativeLogGlue.Run(new Entry(), (line, p, w, d) => later = d, () => throw new InvalidOperationException("x"), () => { });
        Assert.Null(Record.Exception(() => later!(new LogEvent("t", "x", LogLevel.Info, LogSource.StdOut, 0))));
    }

    [Fact]
    public void AThrowingDropOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<LogEvent?>? later = null;
        NativeLogGlue.Run(new Entry(), (line, p, w, d) => later = d, () => { }, () => throw new InvalidOperationException("x"));
        Assert.Null(Record.Exception(() => later!(null)));
    }

    [Fact]
    public void AThrowingFilterWithAThrowingDropDoesNotThrowOutOfRun()
    {
        var ex = Record.Exception(() => NativeLogGlue.Run(new Entry(), (line, p, w, d) => throw new InvalidOperationException("f"), () => { }, () => throw new InvalidOperationException("x")));
        Assert.Null(ex);
    }
}
