using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

internal sealed class FakeReportsApi : IReportsNativeApi
{
    public bool Launched { get; set; } = true;

    public bool Throw { get; set; }

    public bool ReadThrows { get; set; }

    public List<(string? Summary, string? Description, int? Severity, IReadOnlyList<string>? Labels)> Dialogs { get; } = new();

    public List<(string Summary, string Description, int? Severity, IReadOnlyList<string>? Labels)> Uploads { get; } = new();

    public Action<object?>? PendingCreate { get; private set; }

    public int Creates { get; private set; }

    public object? Handle { get; set; } = new object();

    public ExtendedReportData Fields { get; set; } = new ExtendedReportData { Summary = "native" };

    public FakeWriter Written { get; } = new();

    public INativeReportHookSink? Sink { get; private set; }

    public int SinkSets { get; private set; }

    public bool IsLaunched => Launched;

    public void ShowDialog(string? summary, string? description, int? severity, IReadOnlyList<string>? labels)
    {
        Boom();
        Dialogs.Add((summary, description, severity, labels));
    }

    public void Upload(string summary, string description, int? severity, IReadOnlyList<string>? labels)
    {
        Boom();
        Uploads.Add((summary, description, severity, labels));
    }

    public void Create(Action<object?> created)
    {
        Boom();
        Creates++;
        PendingCreate = created;
    }

    public ExtendedReportData Read(object handle)
    {
        if (ReadThrows)
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
        return Fields;
    }

    public IExtendedReportWriter Writer(object handle)
    {
        Boom();
        return Written;
    }

    public void SetHookSink(INativeReportHookSink? sink)
    {
        SinkSets++;
        Sink = sink;
    }

    private void Boom()
    {
        if (Throw)
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
    }
}

internal sealed class FakeWriter : IExtendedReportWriter
{
    public List<string> Ops { get; } = new();

    public HashSet<string> Failing { get; } = new();

    public bool AttachmentAnswer { get; set; } = true;

    public void SetSummary(string? summary) => Do("summary=" + summary);

    public void SetDescription(string? description) => Do("description=" + description);

    public void SetSeverity(int severity) => Do("severity=" + severity);

    public void SetLabels(IReadOnlyList<string> labels) => Do("labels=" + string.Join(",", labels));

    public void ClearAttributes() => Do("clearAttributes");

    public bool SetAttribute(string key, object value)
    {
        Do("attr:" + key);
        return true;
    }

    /// <summary>Every attachment as it crossed: the path, the move flag and the file's bytes at the time of the call.</summary>
    public List<(string? Path, bool Move, byte[]? Content)> Attachments { get; } = new();

    public bool AddAttachment(ReportAttachment attachment)
    {
        Attachments.Add((attachment.Path, attachment.Move,
            attachment.Path != null && System.IO.File.Exists(attachment.Path) ? System.IO.File.ReadAllBytes(attachment.Path) : null));
        Do("attach:" + attachment.Name);
        return AttachmentAnswer;
    }

    public void SetScreenshot(byte[] image) => Do("screenshot:" + image.Length);

    public void Upload() => Do("upload");

    private void Do(string op)
    {
        Ops.Add(op);
        if (Failing.Any(op.StartsWith))
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
    }
}

public class NativeReportsAdapterTests
{
    private static ReportRequest Request(string summary = "", string description = "", int? severity = null, params string[] labels) =>
        new(summary, description, severity, labels);

    [Fact]
    public void RunningMirrorsTheNativeLaunchedFlag()
    {
        var api = new FakeReportsApi();
        var adapter = new NativeReportsAdapter(api);
        Assert.True(adapter.IsRunning);
        api.Launched = false;
        Assert.False(adapter.IsRunning);
    }

    [Fact]
    public void ShowTurnsBlankTextAndNoLabelsIntoNullSoThePlainDialogOpens()
    {
        var api = new FakeReportsApi();
        Assert.True(new NativeReportsAdapter(api).ShowReportDialog(Request()));
        var call = Assert.Single(api.Dialogs);
        Assert.Null(call.Summary);
        Assert.Null(call.Description);
        Assert.Null(call.Severity);
        Assert.Null(call.Labels);
    }

    [Fact]
    public void ShowPassesWhatTheAppGave()
    {
        var api = new FakeReportsApi();
        new NativeReportsAdapter(api).ShowReportDialog(Request("s", "d", 4, "a", "b"));
        var call = Assert.Single(api.Dialogs);
        Assert.Equal(("s", "d", 4), (call.Summary, call.Description, call.Severity));
        Assert.Equal(new[] { "a", "b" }, call.Labels);
    }

    [Fact]
    public void ADefaultSeverityFillsInOnlyWhenTheAppGaveNone()
    {
        var api = new FakeReportsApi();
        var adapter = new NativeReportsAdapter(api, defaultSeverity: 1);
        adapter.ShowReportDialog(Request());
        adapter.Upload(Request());
        adapter.Upload(Request(severity: 5));
        Assert.Equal(1, api.Dialogs[0].Severity);
        Assert.Equal(new int?[] { 1, 5 }, api.Uploads.Select(u => u.Severity).ToArray());
    }

    [Fact]
    public void UploadKeepsEmptyTextAndPassesNullLabelsWhenThereAreNone()
    {
        var api = new FakeReportsApi();
        Assert.True(new NativeReportsAdapter(api).Upload(Request()));
        var call = Assert.Single(api.Uploads);
        Assert.Equal(("", ""), (call.Summary, call.Description));
        Assert.Null(call.Labels);
    }

    [Fact]
    public void ANativeThatThrowsOnShowOrUploadAnswersFalseAndLeaksNothing()
    {
        var api = new FakeReportsApi { Throw = true };
        var adapter = new NativeReportsAdapter(api);
        using var captured = FacadeDiagnostics.Capture();
        Assert.False(adapter.ShowReportDialog(Request()));
        Assert.False(adapter.Upload(Request()));
        Assert.DoesNotContain("SECRET-VALUE-123", string.Join("\n", captured.Messages));
    }

    [Fact]
    public void CreateReportDeliversTheHandleAndAFieldSnapshotExactlyOnce()
    {
        var api = new FakeReportsApi();
        var seen = new List<NativeExtendedReport?>();
        new NativeReportsAdapter(api).CreateReport(seen.Add);
        api.PendingCreate!(api.Handle);
        api.PendingCreate!(api.Handle);
        var report = Assert.Single(seen);
        Assert.Same(api.Handle, report!.Handle);
        Assert.Equal("native", report.Data.Summary);
    }

    [Fact]
    public void CreateReportAnswersNullWhenTheSdkGaveNoReport()
    {
        var api = new FakeReportsApi();
        var seen = new List<NativeExtendedReport?>();
        new NativeReportsAdapter(api).CreateReport(seen.Add);
        api.PendingCreate!(null);
        Assert.Null(Assert.Single(seen));
    }

    [Fact]
    public void CreateReportAnswersNullWhenTheFieldsCannotBeRead()
    {
        var api = new FakeReportsApi { ReadThrows = true };
        var seen = new List<NativeExtendedReport?>();
        using var captured = FacadeDiagnostics.Capture();
        new NativeReportsAdapter(api).CreateReport(seen.Add);
        api.PendingCreate!(api.Handle);
        Assert.Null(Assert.Single(seen));
        Assert.DoesNotContain("SECRET-VALUE-123", string.Join("\n", captured.Messages));
    }

    [Fact]
    public void ACreateThatThrowsPropagatesSoTheServiceCanSettleIt()
    {
        var api = new FakeReportsApi { Throw = true };
        Assert.Throws<InvalidOperationException>(() => new NativeReportsAdapter(api).CreateReport(_ => { }));
    }

    [Fact]
    public void UploadReportAppliesTheFieldsThenUploads()
    {
        var api = new FakeReportsApi();
        var data = new ExtendedReportData { Summary = "s", Severity = 2 };
        Assert.True(new NativeReportsAdapter(api).UploadReport(new object(), data));
        Assert.Equal("upload", api.Written.Ops[^1]);
        Assert.Contains("summary=s", api.Written.Ops);
    }

    [Fact]
    public void UploadReportAnswersFalseWhenTheNativeThrows()
    {
        var api = new FakeReportsApi { Throw = true };
        using var captured = FacadeDiagnostics.Capture();
        Assert.False(new NativeReportsAdapter(api).UploadReport(new object(), new ExtendedReportData()));
        Assert.DoesNotContain("SECRET-VALUE-123", string.Join("\n", captured.Messages));
    }

    [Fact]
    public void TheHookSinkIsHandedToTheApiAndRemovedWithNull()
    {
        var api = new FakeReportsApi();
        var adapter = new NativeReportsAdapter(api);
        var sink = new FakeSink();
        adapter.SetHookSink(sink);
        Assert.Same(sink, api.Sink);
        adapter.SetHookSink(null);
        Assert.Null(api.Sink);
        Assert.Equal(2, api.SinkSets);
    }

    private sealed class FakeSink : INativeReportHookSink
    {
        public void OnBefore(INativeReportProxy report, ReportHookContext context, Action complete) => complete();

        public void OnAfter(INativeReportProxy report, ReportHookContext context, Action complete) => complete();
    }
}

public class ExtendedReportApplierTests
{
    private static ReportAttachment Attachment(string name) => new(name, null, null, new byte[] { 1 });

    [Fact]
    public void FieldsAreWrittenInOrderAndTheUploadIsLast()
    {
        var writer = new FakeWriter();
        var data = new ExtendedReportData
        {
            Summary = "s",
            Description = "d",
            Severity = 3,
            Labels = new[] { "a", "b" },
            Attributes = new Dictionary<string, object> { ["k"] = "v" },
            Attachments = new[] { Attachment("one") },
            ScreenshotData = new byte[] { 9, 9 },
        };
        Assert.True(ExtendedReportApplier.Apply(writer, data));
        Assert.Equal(
            new[] { "summary=s", "description=d", "severity=3", "labels=a,b", "clearAttributes", "attr:k", "attach:one", "screenshot:2", "upload" },
            writer.Ops);
    }

    [Fact]
    public void AbsentSummaryDescriptionSeverityAndScreenshotAreLeftAlone()
    {
        var writer = new FakeWriter();
        Assert.True(ExtendedReportApplier.Apply(writer, new ExtendedReportData()));
        Assert.Equal(new[] { "labels=", "clearAttributes", "upload" }, writer.Ops);
    }

    [Fact]
    public void AFailingStepDoesNotStopTheOthersOrTheUpload()
    {
        var writer = new FakeWriter();
        writer.Failing.Add("summary");
        writer.Failing.Add("attr:");
        writer.Failing.Add("attach:");
        var data = new ExtendedReportData
        {
            Summary = "s",
            Description = "d",
            Attributes = new Dictionary<string, object> { ["k"] = "v" },
            Attachments = new[] { Attachment("one") },
        };
        using var captured = FacadeDiagnostics.Capture();
        Assert.True(ExtendedReportApplier.Apply(writer, data));
        Assert.Contains("description=d", writer.Ops);
        Assert.Equal("upload", writer.Ops[^1]);
        Assert.DoesNotContain("SECRET-VALUE-123", string.Join("\n", captured.Messages));
        Assert.Contains(captured.Messages, m => m.Contains("failed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AFailingUploadAnswersFalse()
    {
        var writer = new FakeWriter();
        writer.Failing.Add("upload");
        Assert.False(ExtendedReportApplier.Apply(writer, new ExtendedReportData()));
    }

    [Fact]
    public void ARefusedAttachmentIsCountedInOneWarningWithoutItsName()
    {
        var writer = new FakeWriter { AttachmentAnswer = false };
        var data = new ExtendedReportData { Attachments = new[] { Attachment("secret-name.txt"), Attachment("other") } };
        using var captured = FacadeDiagnostics.Capture();
        Assert.True(ExtendedReportApplier.Apply(writer, data));
        Assert.DoesNotContain("secret-name", string.Join("\n", captured.Messages));
        Assert.Single(captured.Messages, m => m.Contains("2 attachment", StringComparison.Ordinal));
    }
}
