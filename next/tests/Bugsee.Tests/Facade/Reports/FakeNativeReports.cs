using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Recording fake of <see cref="INativeReports"/>.</summary>
internal sealed class FakeNativeReports : INativeReports
{
    public bool Running { get; set; } = true;

    public bool ThrowOnCall { get; set; }

    public bool ThrowOnRead { get; set; }

    public List<ReportRequest> Shown { get; } = new();

    public List<ReportRequest> Uploaded { get; } = new();

    public List<(object Handle, ExtendedReportData Data)> UploadedReports { get; } = new();

    public int Creates { get; private set; }

    /// <summary>What <see cref="CreateReport"/> answers; <see cref="NeverAnswer"/> keeps the callback in <see cref="PendingCreate"/>.</summary>
    public NativeExtendedReport? CreatedReport { get; set; } = new NativeExtendedReport(new object(), new ExtendedReportData { Summary = "native summary", Severity = 3 });

    public bool NeverAnswer { get; set; }

    public Action<NativeExtendedReport?>? PendingCreate { get; private set; }

    public INativeReportHookSink? Sink { get; private set; }

    public int SinkSets { get; private set; }

    public bool IsRunning
    {
        get
        {
            if (ThrowOnRead) throw new InvalidOperationException("native says SECRET-VALUE-123");
            return Running;
        }
    }

    public bool ShowReportDialog(ReportRequest request)
    {
        Throw();
        Shown.Add(request);
        return true;
    }

    public bool Upload(ReportRequest request)
    {
        Throw();
        Uploaded.Add(request);
        return true;
    }

    public void CreateReport(Action<NativeExtendedReport?> callback)
    {
        Creates++;
        Throw();
        if (NeverAnswer) PendingCreate = callback; else callback(CreatedReport);
    }

    public bool UploadReport(object handle, ExtendedReportData data)
    {
        Throw();
        UploadedReports.Add((handle, data));
        return true;
    }

    public void SetHookSink(INativeReportHookSink? sink)
    {
        Throw();
        Sink = sink;
        SinkSets++;
    }

    private void Throw()
    {
        if (ThrowOnCall) throw new InvalidOperationException("native says SECRET-VALUE-123");
    }

    public FacadeRuntime Runtime(IDeadlineScheduler? scheduler = null, NativePlatform platform = NativePlatform.Android) =>
        new FacadeRuntime(new Core.FakeNativeCore(platform)).UseReports(this, scheduler);
}
