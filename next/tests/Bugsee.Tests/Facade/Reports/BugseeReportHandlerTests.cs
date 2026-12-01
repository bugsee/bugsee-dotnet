using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Plan G4 through the public members: SetReportHandler and the obsolete SetAttachmentsHandler adapter.</summary>
public class BugseeReportHandlerTests
{
    private sealed class RecordingHandler : IBugseeReportHandler
    {
        public List<string> Calls { get; } = new();

        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) { Calls.Add("before:" + report.Id); return default; }

        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) { Calls.Add("after:" + report.Id); return default; }
    }

    private static readonly ReportHookContext Live = new(false, ReportPath.Live);

    [Fact]
    public void ASetHandlerReceivesTheNativeHooks()
    {
        var native = new FakeNativeReports();
        var handler = new RecordingHandler();
        var completed = 0;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetReportHandler(handler);
            Assert.NotNull(native.Sink);
            native.Sink!.OnBefore(new FakeNativeReportProxy { Id = "x" }, Live, () => completed++);
            native.Sink.OnAfter(new FakeNativeReportProxy { Id = "x" }, Live, () => completed++);
        }
        Assert.Equal(new[] { "before:x", "after:x" }, handler.Calls);
        Assert.Equal(2, completed);
    }

    [Fact]
    public void NullRemovesTheHandlerAndTheSink()
    {
        var native = new FakeNativeReports();
        var handler = new RecordingHandler();
        var completed = 0;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetReportHandler(handler);
            var sink = native.Sink!;
            Bugsee.SetReportHandler(null);
            Assert.Null(native.Sink);
            sink.OnBefore(new FakeNativeReportProxy(), Live, () => completed++);
        }
        Assert.Empty(handler.Calls);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void TheLastHandlerWins()
    {
        var native = new FakeNativeReports();
        var first = new RecordingHandler();
        var second = new RecordingHandler();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetReportHandler(first);
            Bugsee.SetReportHandler(second);
            native.Sink!.OnBefore(new FakeNativeReportProxy(), Live, () => { });
        }
        Assert.Empty(first.Calls);
        Assert.Single(second.Calls);
    }

    [Fact]
    public void ANativeThatThrowsWhileRegisteringNeverEscapes()
    {
        var native = new FakeNativeReports { ThrowOnCall = true };
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetReportHandler(new RecordingHandler());
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void WithoutANativeSdkTheHandlerIsStoredAndNothingFails()
    {
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null))))
        {
            Bugsee.SetReportHandler(new RecordingHandler());
            Bugsee.SetReportHandler(null);
        }
    }

    [Fact]
    public void TheInstanceFormForwards()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            IBugsee bugsee = Bugsee.GetInstance();
            bugsee.SetReportHandler(new RecordingHandler());
            Assert.NotNull(native.Sink);
#pragma warning disable CS0618
            bugsee.SetAttachmentsHandler(null);
#pragma warning restore CS0618
            Assert.Null(native.Sink);
        }
    }

#pragma warning disable CS0618 // the obsolete adapter is what is under test
    [Fact]
    public void TheOldAttachmentsHandlerAddsItsAttachmentsAfterCreation()
    {
        var native = new FakeNativeReports();
        var proxy = new FakeNativeReportProxy { Id = "r", Type = BugseeIssueType.Crash, NativeSeverity = 4 };
        IBugseeReport? seen = null;
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (FacadeRuntime.Override(native.Runtime()))
            {
                Bugsee.SetAttachmentsHandler(report =>
                {
                    seen = report;
                    return new List<IBugseeAttachment>
                    {
                        new BugseeAttachment { Name = "file", DataPath = path },
                        new BugseeAttachment { Name = "bytes", DataBytes = new byte[] { 1 } },
                        new BugseeAttachment { Name = "text", FileName = "t.txt", DataString = "hi" },
                        new BugseeAttachment { Name = "nothing" },
                    };
                });
                native.Sink!.OnAfter(proxy, Live, () => { });
            }
        }
        finally
        {
            System.IO.File.Delete(path);
        }
        Assert.Equal((BugseeIssueType.Crash, BugseeSeverityLevel.Critical), (seen!.Type, seen.Severity));
        Assert.Equal(new[] { "file:file", "bytes:bytes", "bytes:t.txt" }, proxy.Attached);
    }

    [Fact]
    public void AnOldHandlerThatThrowsOrReturnsNullStillCompletesTheReport()
    {
        var native = new FakeNativeReports();
        var completed = 0;
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetAttachmentsHandler(_ => throw new InvalidOperationException("SECRET-VALUE-123"));
            native.Sink!.OnAfter(new FakeNativeReportProxy { Id = "1" }, Live, () => completed++);
            Bugsee.SetAttachmentsHandler(_ => null!);
            native.Sink!.OnAfter(new FakeNativeReportProxy { Id = "2" }, Live, () => completed++);
        }
        Assert.Equal(2, completed);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void TheOldHandlerIsNotCalledBeforeCreation()
    {
        var native = new FakeNativeReports();
        var calls = 0;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetAttachmentsHandler(_ => { calls++; return new List<IBugseeAttachment>(); });
            native.Sink!.OnBefore(new FakeNativeReportProxy(), Live, () => { });
        }
        Assert.Equal(0, calls);
    }

    [Fact]
    public void TheOldHandlerIsLimitedLikeAnyOther()
    {
        var native = new FakeNativeReports();
        var proxy = new FakeNativeReportProxy();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.SetAttachmentsHandler(_ => Enumerable.Range(0, 8).Select(i => (IBugseeAttachment)new BugseeAttachment { Name = "a" + i, DataBytes = new byte[1] }).ToList());
            native.Sink!.OnAfter(proxy, Live, () => { });
        }
        Assert.Equal(5, proxy.Attached.Count);
    }
#pragma warning restore CS0618
}
