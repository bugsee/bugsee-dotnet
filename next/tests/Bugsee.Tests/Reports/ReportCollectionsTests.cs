using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class ReportCollectionsTests
{
    private sealed class RecordingWriter : IReportLabelWriter
    {
        public List<IReadOnlyList<string>> Calls { get; } = new();
        public void ReplaceLabels(IReadOnlyList<string> labels) => Calls.Add(labels.ToArray());
    }

    [Fact]
    public void SettingLabelsIsOneAtomicReplace()
    {
        var w = new RecordingWriter();
        ReportCollections.SetLabels(w, new[] { "a", "b" });
        Assert.Single(w.Calls);
        Assert.Equal(new[] { "a", "b" }, w.Calls[0]);
    }

    [Fact]
    public void EmptySetIsStillAReplaceNotAClear()
    {
        var w = new RecordingWriter();
        ReportCollections.SetLabels(w, Array.Empty<string>());
        Assert.Single(w.Calls);
        Assert.Empty(w.Calls[0]);
    }

    [Fact]
    public void InvalidLabelRefusesTheWholeSetBeforeAnythingIsWritten()
    {
        var w = new RecordingWriter();
        Assert.Throws<ArgumentException>(() => ReportCollections.SetLabels(w, new string?[] { "ok", null }));
        Assert.Throws<ArgumentException>(() => ReportCollections.SetLabels(w, new string?[] { "ok", "" }));
        Assert.Empty(w.Calls);
    }

    [Fact]
    public void DuplicatesCollapseAndOrderIsKept()
    {
        var w = new RecordingWriter();
        ReportCollections.SetLabels(w, new[] { "b", "a", "b" });
        Assert.Equal(new[] { "b", "a" }, w.Calls[0]);
    }

    [Fact]
    public void LabelWriterHasNoClearOrAddSoClearThenAddCannotBeWritten()
    {
        var methods = typeof(IReportLabelWriter).GetMethods().Select(m => m.Name).ToArray();
        Assert.Equal(new[] { "ReplaceLabels" }, methods);
    }

    [Fact]
    public void ScreenshotDisplayIdsAreAscendingAndDistinct()
    {
        Assert.Equal(new[] { 0, 1, 3 }, ReportCollections.NormalizeScreenshotDisplayIds(new[] { 3, 0, 1, 3 }));
        Assert.Empty(ReportCollections.NormalizeScreenshotDisplayIds(Array.Empty<int>()));
    }
}
