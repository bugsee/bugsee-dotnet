using System;
using BugseePlugin.Internal.Adapters.Droid;
using Com.Bugsee.Dotnet.Wrapper;
using Com.Bugsee.Library.Contracts.Common;
using Com.Bugsee.Library.Contracts.Reporting;

namespace BugseePlugin.Platforms.Droid;

/// <summary>
/// THIN: the <c>WrapperDelegate</c> the Java adapter calls. It converts the Java arguments and forwards to
/// <see cref="IAndroidWrapperEvents"/>; it never throws into native, and it runs the SDK's completion on every path
/// that reaches it (the neutral glue guarantees the rest). The thread name is read from the JAVA thread: a thread the
/// SDK created has no .NET name.
/// </summary>
internal sealed class AndroidWrapperDelegate : Java.Lang.Object, IWrapperDelegate
{
    private readonly IAndroidWrapperEvents _events;

    public AndroidWrapperDelegate(IAndroidWrapperEvents events)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
    }

    public void OnLifecycleEvent(string? p0, Java.Lang.Object? p1)
    {
        try
        {
            // A report-id event carries a Java String: hand the managed classifier a managed string.
            object? data = p1 is Java.Lang.String s ? s.ToString() : p1;
            _events.OnLifecycleEvent(p0, data);
        }
        catch (Exception)
        {
            // nothing from the event or the failure is kept (1.6)
        }
    }

    public void RequestData(string? p0, IDataRequestResultCallback? p1)
    {
        if (p1 == null) return;
        try
        {
            _events.RequestData(p0, data => p1.OnResult(data));
        }
        catch (Exception)
        {
            p1.OnResult(null);
        }
    }

    public void OnBeforeReportCreated(IReport? p0, Java.Lang.IRunnable? p1) => Report(ReportHook.Before, p0, p1);

    public void OnAfterReportCreated(IReport? p0, Java.Lang.IRunnable? p1) => Report(ReportHook.After, p0, p1);

    private void Report(ReportHook hook, IReport? report, Java.Lang.IRunnable? completion)
    {
        Action done = () => completion?.Run();
        try
        {
            _events.OnReport(hook, report, report?.Id, Java.Lang.Thread.CurrentThread()?.Name, done);
        }
        catch (Exception)
        {
            // The SDK must never wait for a completion that cannot come (8.1.2).
            try { done(); } catch (Exception) { }
        }
    }
}
