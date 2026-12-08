using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Tests.Facade.Core;
using BugseePlugin.Tests.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Plan G1 (show), G2 (upload): argument rules and forwarding over the fake seam.</summary>
public class BugseeReportsRequestTests
{
    [Fact]
    public void ShowForwardsTheValuesWithTheNativeSeverityAndDeduplicatedLabels()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("title", "text", BugseeSeverityLevel.High, new[] { "a", "b", "a" });
        }
        var request = Assert.Single(native.Shown);
        Assert.Equal(("title", "text", 3), (request.Summary, request.Description, request.Severity));
        Assert.Equal(new[] { "a", "b" }, request.Labels);
        Assert.Empty(native.Uploaded);
    }

    [Fact]
    public void UploadForwardsTheSameWayAndNullsBecomeEmpty()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload();
        }
        var request = Assert.Single(native.Uploaded);
        Assert.Equal(("", "", (int?)null), (request.Summary, request.Description, request.Severity));
        Assert.Empty(request.Labels);
        Assert.Empty(native.Shown);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void ASeverityOutsideTheEnumIgnoresTheCallWithAParameterWarning(int bad)
    {
        var native = new FakeNativeReports();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("t", null, (BugseeSeverityLevel)bad);
            Bugsee.Upload("t", null, (BugseeSeverityLevel)bad);
        }
        Assert.Empty(native.Shown);
        Assert.Empty(native.Uploaded);
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'severity'")));
    }

    [Fact]
    public void ABlankLabelIgnoresTheCallWithAParameterWarning()
    {
        var native = new FakeNativeReports();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("t", labels: new[] { "ok", "" });
            Bugsee.Upload("t", labels: new string[] { "ok", null! });
        }
        Assert.Empty(native.Shown);
        Assert.Empty(native.Uploaded);
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'labels'")));
    }

    [Fact]
    public void BeforeLaunchNothingIsSent()
    {
        var native = new FakeNativeReports { Running = false };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("t");
            Bugsee.Upload("t");
        }
        Assert.Empty(native.Shown);
        Assert.Empty(native.Uploaded);
    }

    [Fact]
    public void ANativeThatThrowsNeverEscapesAndWarnsWithoutItsText()
    {
        var native = new FakeNativeReports { ThrowOnCall = true };
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("t");
            Bugsee.Upload("t");
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ANativeThatThrowsOnReadNeverEscapes()
    {
        var native = new FakeNativeReports { ThrowOnRead = true };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.ShowReport("t");
            Bugsee.CreateReport(_ => { });
        }
    }

    [Fact]
    public async Task WithoutANativeSdkReportsAreDroppedAndCreateAnswersNull()
    {
        using var log = FacadeDiagnostics.Capture();
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null))))
        {
            Bugsee.ShowReport("t");
            Bugsee.Upload("t");
            Bugsee.CreateReport(r => answers.Add(r));
            Assert.Null(await Bugsee.CreateReportAsync());
        }
        Assert.Equal(new IBugseeExtendedReport?[] { null }, answers);
        Assert.Single(log.Messages, m => m.Contains("no native Bugsee SDK"));
    }

    [Fact]
    public async Task TheInstanceFormForwards()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            IBugsee bugsee = Bugsee.GetInstance();
            bugsee.ShowReport("a");
            bugsee.Upload("b");
            bugsee.CreateReport(_ => { });
            Assert.NotNull(await bugsee.CreateReportAsync());
        }
        Assert.Single(native.Shown);
        Assert.Single(native.Uploaded);
        Assert.Equal(2, native.Creates);
    }
}

/// <summary>Plan G3: CreateReport, CreateReportAsync and Upload(IBugseeExtendedReport).</summary>
public class BugseeReportsCreateTests
{
    [Fact]
    public void TheHandlerGetsTheReportOnceWithTheNativeFields()
    {
        var native = new FakeNativeReports();
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(r => answers.Add(r));
        }
        var report = Assert.Single(answers)!;
        Assert.Equal("native summary", report.Summary);
        Assert.Equal(BugseeSeverityLevel.High, report.Severity);
        Assert.NotNull(report.Labels);
        Assert.NotNull(report.Attachments);
    }

    [Fact]
    public void ASeverityTheSdkDidNotHaveBecomesMedium()
    {
        var native = new FakeNativeReports { CreatedReport = new NativeExtendedReport(new object(), new ExtendedReportData()) };
        IBugseeExtendedReport? got = null;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(r => got = r);
        }
        Assert.Equal(BugseeSeverityLevel.Medium, got!.Severity);
    }

    [Fact]
    public void AFailedCreationAnswersNull()
    {
        var native = new FakeNativeReports { CreatedReport = null };
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(r => answers.Add(r));
        }
        Assert.Equal(new IBugseeExtendedReport?[] { null }, answers);
    }

    [Fact]
    public void BeforeLaunchTheHandlerGetsNullAtOnce()
    {
        var native = new FakeNativeReports { Running = false };
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(r => answers.Add(r));
        }
        Assert.Equal(new IBugseeExtendedReport?[] { null }, answers);
        Assert.Equal(0, native.Creates);
    }

    [Fact]
    public void ASilentSdkIsCutOffAtTheDeadlineWithNullAndALateAnswerIsIgnored()
    {
        var native = new FakeNativeReports { NeverAnswer = true };
        var scheduler = new FacadeManualScheduler();
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(native.Runtime(scheduler)))
        {
            Bugsee.CreateReport(r => answers.Add(r));
        }
        Assert.Empty(answers);
        Assert.Equal(TimeSpan.FromSeconds(10), scheduler.LastDelay);
        scheduler.FireAll();
        native.PendingCreate!(native.CreatedReport);
        Assert.Equal(new IBugseeExtendedReport?[] { null }, answers);
    }

    [Fact]
    public void ANativeThatThrowsAnswersNullOnce()
    {
        var native = new FakeNativeReports { ThrowOnCall = true };
        var answers = new List<IBugseeExtendedReport?>();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(r => answers.Add(r));
        }
        Assert.Equal(new IBugseeExtendedReport?[] { null }, answers);
    }

    [Fact]
    public void AHandlerThatThrowsNeverEscapesAndItsTextIsNotLogged()
    {
        var native = new FakeNativeReports();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(_ => throw new InvalidOperationException("SECRET-VALUE-123"));
        }
        Assert.Contains(log.Messages, m => m.Contains("InvalidOperationException"));
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ANullHandlerWarnsWithTheParameterName()
    {
        var native = new FakeNativeReports();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.CreateReport(null!);
        }
        Assert.Equal(0, native.Creates);
        Assert.Contains(log.Messages, m => m.Contains("'reportCreationHandler'"));
    }

    [Fact]
    public async Task TheAsyncFormReturnsTheReport()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            var report = await Bugsee.CreateReportAsync();
            Assert.Equal("native summary", report!.Summary);
        }
    }

    [Fact]
    public async Task TheAsyncFormTimesOutWithNullAndNeverFaults()
    {
        var native = new FakeNativeReports { NeverAnswer = true };
        var scheduler = new FacadeManualScheduler();
        Task<IBugseeExtendedReport?> task;
        using (FacadeRuntime.Override(native.Runtime(scheduler)))
        {
            task = Bugsee.CreateReportAsync(TimeSpan.FromSeconds(2));
        }
        Assert.Equal(TimeSpan.FromSeconds(2), scheduler.LastDelay);
        scheduler.FireAll();
        Assert.Null(await task);
    }

    [Fact]
    public async Task TheAsyncFormHonoursCancellation()
    {
        var native = new FakeNativeReports { NeverAnswer = true };
        using var cts = new CancellationTokenSource();
        Task<IBugseeExtendedReport?> task;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            task = Bugsee.CreateReportAsync(null, cts.Token);
        }
        Assert.False(task.IsCompleted);
        cts.Cancel();
        Assert.Null(await task);
    }

    [Fact]
    public async Task AnAlreadyCancelledTokenAnswersNullWithoutCallingNative()
    {
        var native = new FakeNativeReports();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.Null(await Bugsee.CreateReportAsync(null, new CancellationToken(true)));
        }
        Assert.Equal(0, native.Creates);
    }

    private static async Task<IBugseeExtendedReport> Created(FakeNativeReports native)
    {
        using (FacadeRuntime.Override(native.Runtime()))
        {
            return (await Bugsee.CreateReportAsync())!;
        }
    }

    [Fact]
    public async Task UploadSendsTheEditsWithTheNativeHandle()
    {
        var native = new FakeNativeReports();
        var report = await Created(native);
        report.Summary = "edited";
        report.Description = "d";
        report.Severity = BugseeSeverityLevel.Critical;
        report.Labels = new List<string> { "x", "y", "x" };
        report.Attributes = new Dictionary<string, object> { ["n"] = 5, ["s"] = "v", ["b"] = true };
        report.ScreenshotData = new byte[] { 1, 2 };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(report);
        }
        var (handle, data) = Assert.Single(native.UploadedReports);
        Assert.Same(native.CreatedReport!.Handle, handle);
        Assert.Equal(("edited", "d", 4), (data.Summary, data.Description, data.Severity));
        Assert.Equal(new[] { "x", "y" }, data.Labels);
        Assert.Equal(3, data.Attributes.Count);
        Assert.Equal(new byte[] { 1, 2 }, data.ScreenshotData);
    }

    [Fact]
    public async Task InvalidSeverityLabelsAndAttributesAreDroppedNotTheUpload()
    {
        var native = new FakeNativeReports();
        var report = await Created(native);
        report.Severity = (BugseeSeverityLevel)99;
        report.Labels = new List<string> { "ok", "", null! };
        report.Attributes = new Dictionary<string, object> { ["good"] = "v", ["bad"] = new object(), [""] = "x" };
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(report);
        }
        var data = Assert.Single(native.UploadedReports).Data;
        Assert.Null(data.Severity);
        Assert.Equal(new[] { "ok" }, data.Labels);
        Assert.Equal(new[] { "good" }, data.Attributes.Keys);
        Assert.All(log.Messages, m => Assert.DoesNotContain("bad", m));
    }

    [Fact]
    public async Task AttachmentsAreLimitedToFiveOfThreeMebibytes()
    {
        var native = new FakeNativeReports();
        var report = await Created(native);
        var big = new byte[3 * 1024 * 1024 + 1];
        var path = System.IO.Path.GetTempFileName();
        System.IO.File.WriteAllBytes(path, new byte[10]);
        try
        {
            report.Attachments = new List<IBugseeAttachment>
            {
                new BugseeAttachment { Name = "too-big", DataBytes = big },
                new BugseeAttachment { Name = "missing", DataPath = "/no/such/file" },
                new BugseeAttachment { Name = "empty-source" },
                new BugseeAttachment { Name = "text", DataString = "hello" },
                new BugseeAttachment { Name = "file", FileName = "f.bin", DataPath = path },
                new BugseeAttachment { Name = "b1", DataBytes = new byte[] { 1 } },
                new BugseeAttachment { Name = "b2", DataBytes = new byte[] { 2 } },
                new BugseeAttachment { Name = "b3", DataBytes = new byte[] { 3 } },
                new BugseeAttachment { Name = "b4", DataBytes = new byte[] { 4 } },
                new BugseeAttachment { Name = "b5", DataBytes = new byte[] { 5 } },
            };
            using var log = FacadeDiagnostics.Capture();
            using (FacadeRuntime.Override(native.Runtime()))
            {
                Bugsee.Upload(report);
            }
            var kept = Assert.Single(native.UploadedReports).Data.Attachments;
            Assert.Equal(new[] { "text", "file", "b1", "b2", "b3" }, kept.Select(a => a.Name));
            Assert.Equal("hello", System.Text.Encoding.UTF8.GetString(kept[0].Data!));
            Assert.NotEqual(path, kept[1].Path); // the wrapper-owned snapshot crosses (ExtendedUploadSnapshotTests)
            Assert.True(kept[1].Move);
            Assert.Equal("f.bin", kept[1].FileName);
            Assert.Contains(log.Messages, m => m.Contains("5 attachment(s)"));
            Assert.All(log.Messages, m => Assert.DoesNotContain("too-big", m));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Fact]
    public async Task AttachmentExactlyAtTheLimitIsKept()
    {
        var native = new FakeNativeReports();
        var report = await Created(native);
        report.Attachments = new List<IBugseeAttachment> { new BugseeAttachment { Name = "edge", DataBytes = new byte[3 * 1024 * 1024] } };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(report);
        }
        Assert.Single(Assert.Single(native.UploadedReports).Data.Attachments);
    }

    [Fact]
    public void AReportTheSdkDidNotCreateIsRejectedWithAParameterWarning()
    {
        var native = new FakeNativeReports();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(new ForeignReport());
            Bugsee.Upload((IBugseeExtendedReport)null!);
        }
        Assert.Empty(native.UploadedReports);
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'report'")));
    }

    [Fact]
    public async Task UploadBeforeLaunchOrOverAThrowingNativeNeverEscapes()
    {
        var native = new FakeNativeReports();
        var report = await Created(native);
        native.Running = false;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(report);
        }
        Assert.Empty(native.UploadedReports);
        native.Running = true;
        native.ThrowOnCall = true;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Upload(report);
        }
    }

    private sealed class ForeignReport : IBugseeExtendedReport
    {
        public string? Summary { get; set; }
        public string? Description { get; set; }
        public byte[]? ScreenshotData { get; set; }
        public IDictionary<string, object>? Attributes { get; set; }
        public IList<string>? Labels { get; set; }
        public BugseeSeverityLevel Severity { get; set; }
        public IList<IBugseeAttachment>? Attachments { get; set; }
    }
}
