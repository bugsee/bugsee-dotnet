using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Tests.Adapters.Ios;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

public class ReportHookBridgesTests
{
    private sealed class RecordingSink : INativeReportHookSink
    {
        public List<string> Calls { get; } = new();

        public ReportHookContext? Context { get; private set; }

        public INativeReportProxy? Proxy { get; private set; }

        public Action? Complete { get; private set; }

        public void OnBefore(INativeReportProxy report, ReportHookContext context, Action complete) => Record("before", report, context, complete);

        public void OnAfter(INativeReportProxy report, ReportHookContext context, Action complete) => Record("after", report, context, complete);

        private void Record(string what, INativeReportProxy report, ReportHookContext context, Action complete)
        {
            Calls.Add(what);
            Proxy = report;
            Context = context;
            Complete = complete;
        }
    }

    [Fact]
    public void AndroidBeforeAndAfterReachTheSinkAsLiveAndNotTerminating()
    {
        var sink = new RecordingSink();
        var proxy = new FakeNativeReportProxy();
        var bridge = new AndroidReportHookBridge(sink, _ => proxy);
        var done = 0;
        bridge.Handle(ReportHook.Before, new object(), () => done++);
        bridge.Handle(ReportHook.After, new object(), () => done++);
        Assert.Equal(new[] { "before", "after" }, sink.Calls);
        Assert.Same(proxy, sink.Proxy);
        Assert.Equal(new ReportHookContext(false, ReportPath.Live), sink.Context);
        sink.Complete!();
        Assert.Equal(1, done);
    }

    [Fact]
    public void AndroidCompletesAtOnceWhenTheReportCannotBeWrapped()
    {
        var sink = new RecordingSink();
        var done = 0;
        new AndroidReportHookBridge(sink, _ => null).Handle(ReportHook.After, new object(), () => done++);
        Assert.Empty(sink.Calls);
        Assert.Equal(1, done);
    }

    [Fact]
    public void AndroidCompletesAtOnceWhenWrappingThrows()
    {
        var sink = new RecordingSink();
        var done = 0;
        new AndroidReportHookBridge(sink, _ => throw new InvalidOperationException("SECRET")).Handle(ReportHook.Before, new object(), () => done++);
        Assert.Empty(sink.Calls);
        Assert.Equal(1, done);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IosTellsTheLivePathFromTheRecoveredOneByTheThread(bool onMain)
    {
        var expected = onMain ? ReportPath.Live : ReportPath.Recovered;
        var sink = new RecordingSink();
        var bridge = new IosReportHookBridge(sink, () => onMain);
        var proxy = new IosReportProxy(new FakeIosReport());
        bridge.OnBefore(proxy, () => { });
        bridge.OnAfter(proxy, () => { });
        Assert.Equal(new[] { "before", "after" }, sink.Calls);
        Assert.Equal(new ReportHookContext(false, expected), sink.Context);
        Assert.IsType<IosReportProxyAdapter>(sink.Proxy);
    }

    [Fact]
    public void IosCompletesAtOnceWhenTheThreadProbeThrows()
    {
        var sink = new RecordingSink();
        var done = 0;
        new IosReportHookBridge(sink, () => throw new InvalidOperationException("SECRET")).OnAfter(new IosReportProxy(new FakeIosReport()), () => done++);
        Assert.Empty(sink.Calls);
        Assert.Equal(1, done);
    }
}

public class IosReportProxyAdapterTests
{
    private static (IosReportProxyAdapter Adapter, FakeIosReport Native) Make(Action<FakeIosReport>? setup = null)
    {
        var native = new FakeIosReport();
        setup?.Invoke(native);
        return (new IosReportProxyAdapter(new IosReportProxy(native)), native);
    }

    [Theory]
    [InlineData("bug", BugseeIssueType.Bug)]
    [InlineData("crash", BugseeIssueType.Crash)]
    [InlineData("error", BugseeIssueType.Error)]
    [InlineData("something else", BugseeIssueType.Bug)]
    public void TheTypeStringBecomesTheIssueType(string native, BugseeIssueType expected)
    {
        var (adapter, _) = Make(n => n.ReportType = native);
        Assert.Equal(expected, adapter.Type);
    }

    [Fact]
    public void IdSummaryDescriptionAndTheEmailAsUserIdentifierPassThrough()
    {
        var (adapter, native) = Make(n => { n.ReportId = "rid"; n.Summary = "s"; n.Description = "d"; n.Email = "e"; });
        Assert.Equal(("rid", "s", "d", "e"), (adapter.Id, adapter.Summary, adapter.Description, adapter.UserIdentifier));
        adapter.Summary = "s2";
        adapter.Description = "d2";
        adapter.UserIdentifier = "e2";
        Assert.Equal(("s2", "d2", "e2"), (native.Summary, native.Description, native.Email));
    }

    [Fact]
    public void SeverityReadsZeroWhenUnsetAndWritesTheNativeValue()
    {
        var (adapter, native) = Make();
        Assert.Equal(0, adapter.NativeSeverity);
        adapter.NativeSeverity = 4;
        Assert.Equal(4, native.Severity);
        Assert.Equal(4, adapter.NativeSeverity);
    }

    [Fact]
    public void LabelsAreReplacedAtomically()
    {
        var (adapter, native) = Make();
        adapter.ReplaceLabels(new[] { "a", "b" });
        Assert.Equal(new[] { "a", "b" }, Assert.Single(native.LabelSets));
    }

    [Fact]
    public void AttachmentsGoThroughAndARefusalIsAResult()
    {
        var (adapter, native) = Make();
        var file = System.IO.Path.GetTempFileName();
        try
        {
            System.IO.File.WriteAllBytes(file, new byte[] { 1, 2 });
            Assert.True(adapter.AddAttachmentFile(file, "f", null, false));
        }
        finally
        {
            System.IO.File.Delete(file);
        }
        Assert.True(adapter.AddAttachmentBytes(new byte[] { 1 }, "b", null));
        Assert.Equal(new[] { "f", "b" }, native.Attachments);
        native.Refuse = true;
        Assert.False(adapter.AddAttachmentBytes(new byte[] { 1 }, "c", null));
    }

    [Fact]
    public void LabelsReadTheReportsExistingLabels()
    {
        var (adapter, _) = Make(n => n.Labels = new[] { "a", "b" });
        Assert.Equal(new[] { "a", "b" }, adapter.Labels);
    }

    [Fact]
    public void AppendingToTheReadLabelsKeepsTheExistingOnes()
    {
        var (adapter, native) = Make(n => n.Labels = new[] { "a" });
        adapter.ReplaceLabels(System.Linq.Enumerable.ToList(System.Linq.Enumerable.Append(adapter.Labels, "x")));
        Assert.Equal(new[] { "a", "x" }, Assert.Single(native.LabelSets));
    }

    [Fact]
    public void AttributesReadTheReportsExistingAttributes()
    {
        var (adapter, _) = Make(n => n.Attributes = new Dictionary<string, object> { ["k"] = "v", ["n"] = 3L });
        Assert.Equal("v", adapter.Attributes["k"]);
        Assert.Equal(3L, adapter.Attributes["n"]);
    }

    [Fact]
    public void AttachmentCountReadsTheReportsCount()
    {
        var (adapter, _) = Make(n => n.AttachmentCount = 3);
        Assert.Equal(3, adapter.AttachmentCount);
    }

    [Fact]
    public void ClearAttachmentsClearsNativelyAndFreesTheSlots()
    {
        var (adapter, native) = Make(n => n.AttachmentCount = 5);
        Assert.False(adapter.AddAttachmentBytes(new byte[] { 1 }, "full", null));
        adapter.ClearAttachments();
        Assert.Equal(1, native.ClearAttachmentCalls);
        Assert.Equal(0, adapter.AttachmentCount);
        Assert.True(adapter.AddAttachmentBytes(new byte[] { 1 }, "again", null));
    }
}
