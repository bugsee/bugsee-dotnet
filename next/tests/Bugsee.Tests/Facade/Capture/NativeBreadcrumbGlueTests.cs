using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>The part of the native breadcrumb filter adapter that can run on the host (plan phase (b), row D3).</summary>
public class NativeBreadcrumbGlueTests
{
    private sealed class Entry : INativeBreadcrumbEntry
    {
        public string? Category { get; set; } = "cat";
        public string? Type { get; set; } = "manual";
        public string? Text { get; set; } = "hello";
        public string? LevelName { get; set; } = "info";
        public List<string> Calls { get; } = new();
        public bool ThrowOnWrite { get; set; }

        private void Rec(string call)
        {
            if (ThrowOnWrite) throw new InvalidOperationException("native says SECRET-VALUE-123");
            Calls.Add(call);
        }

        public void SetCategory(string? category) => Rec("category:" + category);
        public void SetType(string? type) => Rec("type:" + type);
        public void SetText(string? text) => Rec("text:" + text);
        public void SetLevel(string? levelName) => Rec("level:" + levelName);
    }

    private sealed class Outcome
    {
        public int Kept;
        public int Dropped;
    }

    private static Outcome Run(Entry e, ManagedFilter<BreadcrumbRecord> filter)
    {
        var o = new Outcome();
        NativeBreadcrumbGlue.Run(e, filter, () => o.Kept++, () => o.Dropped++);
        return o;
    }

    [Fact]
    public void TheFilterSeesCategoryTypeTextAndLevel()
    {
        BreadcrumbRecord? seen = null;
        var e = new Entry();
        var o = Run(e, (r, d) => { seen = r; d(r); });
        Assert.Equal("cat", seen!.Category);
        Assert.Equal("manual", seen.Type);
        Assert.Equal("hello", seen.Message);
        Assert.Equal("info", seen.Level);
        Assert.Equal(1, o.Kept);
        Assert.Empty(e.Calls);
    }

    [Fact]
    public void OnlyChangedFieldsAreWrittenBack()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new BreadcrumbRecord(r.Category, r.Type, "[x]", "error", r.Data, 0)));
        Assert.Equal(new[] { "text:[x]", "level:error" }, e.Calls);
    }

    [Fact]
    public void ChangedCategoryAndTypeAreWritten()
    {
        var e = new Entry();
        Run(e, (r, d) => d(new BreadcrumbRecord("c2", "t2", r.Message, r.Level, r.Data, 0)));
        Assert.Equal(new[] { "category:c2", "type:t2" }, e.Calls);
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
        var o = Run(new Entry { ThrowOnWrite = true }, (r, d) => d(new BreadcrumbRecord(r.Category, r.Type, "changed", r.Level, null, 0)));
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void TheDecisionCountsOnce()
    {
        var o = new Outcome();
        NativeBreadcrumbGlue.Run(new Entry(), (r, d) => { d(r); d(null); d(r); }, () => o.Kept++, () => o.Dropped++);
        Assert.Equal(1, o.Kept);
        Assert.Equal(0, o.Dropped);
    }

    [Fact]
    public void AReplyAfterTheDecisionHasFinishedNeverWritesTheCrumb()
    {
        var e = new Entry();
        var o = new Outcome();
        NativeBreadcrumbGlue.Run(e, (r, d) => { d(null); d(new BreadcrumbRecord("late", r.Type, r.Message, r.Level, r.Data, 0)); }, () => o.Kept++, () => o.Dropped++);
        Assert.Empty(e.Calls);
        Assert.Equal(1, o.Dropped);
        Assert.Equal(0, o.Kept);
    }

    [Fact]
    public void AThrowingKeepIsContained()
    {
        NativeBreadcrumbGlue.Run(new Entry(), (r, d) => d(r), () => throw new InvalidOperationException("x"), () => { });
    }

    [Fact]
    public void AThrowingKeepOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<BreadcrumbRecord?>? later = null;
        NativeBreadcrumbGlue.Run(new Entry(), (r, d) => later = d, () => throw new InvalidOperationException("x"), () => { });
        Assert.Null(Record.Exception(() => later!(new BreadcrumbRecord("cat", "manual", "hello", "info", null, 0))));
    }

    [Fact]
    public void AThrowingDropOnALaterDecisionDoesNotReachTheDecider()
    {
        Action<BreadcrumbRecord?>? later = null;
        NativeBreadcrumbGlue.Run(new Entry(), (r, d) => later = d, () => { }, () => throw new InvalidOperationException("x"));
        Assert.Null(Record.Exception(() => later!(null)));
    }

    [Fact]
    public void AThrowingFilterWithAThrowingDropDoesNotThrowOutOfRun()
    {
        var ex = Record.Exception(() => NativeBreadcrumbGlue.Run(new Entry(), (r, d) => throw new InvalidOperationException("f"), () => { }, () => throw new InvalidOperationException("x")));
        Assert.Null(ex);
    }
}
