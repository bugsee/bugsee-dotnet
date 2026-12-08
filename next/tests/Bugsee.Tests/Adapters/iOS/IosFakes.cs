using System.IO;
using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Tests.Adapters.Ios;

internal sealed class FakeIosChannelNative : IIosChannelNative
{
    public bool SupportsTimestampedLog { get; set; } = true;
    public bool SupportsCurrentTimeMillis { get; set; } = true;
    public bool SupportsBreadcrumbFlag { get; set; } = true;
    public long Clock { get; set; } = 5000;
    public int Id { get; init; }

    public readonly List<(string? Tag, string Message, LogLevel Level, LogSource Source, long Ts)> Logs = new();
    public readonly List<(IosNetworkEventArgs Event, bool RequiresFiltering)> Network = new();
    public readonly List<(IosBreadcrumbArgs Crumb, bool RequiresFiltering)> Crumbs = new();

    public void Log(string? tag, string message, LogLevel level, LogSource source, long timestampMillis)
        => Logs.Add((tag, message, level, source, timestampMillis));

    public long CurrentTimeMillis() => Clock;

    public void AddNetworkEvent(IosNetworkEventArgs networkEvent, bool requiresFiltering)
        => Network.Add((networkEvent, requiresFiltering));

    public void AddBreadcrumb(IosBreadcrumbArgs breadcrumb, bool requiresFiltering)
        => Crumbs.Add((breadcrumb, requiresFiltering));
}

internal sealed class FakeIosBridge : IIosBridgeNative
{
    public string WrapperType { get; set; } = "dotnet";
    public string WrapperVersion { get; set; } = "0.0.0-test";
    public FakeIosChannelNative? Channel { get; set; } = new FakeIosChannelNative();
    public IIosWrapperCallbacks? Callbacks { get; private set; }
    public int EnsureRegisteredCalls;
    public readonly List<string> Order = new();

    public (string? Build, IReadOnlyDictionary<string, string>? Context)? Refined;

    public (string Token, IReadOnlyDictionary<string, object?>? Options, int? Crash)? Launched;
    public Action<bool>? LaunchStarted;
    public Action? StopCompletion;
    public int StopCalls;

    public Exception? ThrowOnEnsure;
    public Exception? ThrowOnLaunch;

    public void EnsureRegistered() { EnsureRegisteredCalls++; Order.Add("ensure"); if (ThrowOnEnsure != null) throw ThrowOnEnsure; }

    public void SetCallbacks(IIosWrapperCallbacks? callbacks) { Callbacks = callbacks; Order.Add("callbacks"); }

    public IIosChannelNative? GetChannel() => Channel;

    public void RefineIdentity(string? build, IReadOnlyDictionary<string, string>? context) => Refined = (build, context);

    public void Launch(string token, IReadOnlyDictionary<string, object?>? options, int? crashSignals, Action<bool>? started)
    {
        if (ThrowOnLaunch != null) throw ThrowOnLaunch;
        Order.Add("launch");
        Launched = (token, options, crashSignals);
        LaunchStarted = started;
    }

    public void Stop(Action? completion) { StopCalls++; StopCompletion = completion; }

    public void ShowReportDialog(string? summary, string? description, int severity, IReadOnlyList<string>? labels) { }

    public (bool Intermediate, bool Bundles)? Deleted;
    public Action<bool>? DeleteCompletion;
    public Exception? ThrowOnDelete;

    public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool>? completion)
    {
        if (ThrowOnDelete != null) throw ThrowOnDelete;
        Deleted = (includingIntermediate, includingBundles);
        DeleteCompletion = completion;
    }
}

internal sealed class FakeMain : IIosMainThread
{
    public bool IsMain { get; set; } = true;
    public readonly List<Action> Posted = new();
    public void Post(Action action) => Posted.Add(action);
    public void RunPosted() { var all = Posted.ToArray(); Posted.Clear(); foreach (var a in all) a(); }
}

internal sealed class FakeScreen : IIosScreenProbe
{
    public DisplayGeometry Geometry { get; set; } = new(390, 844, 3);
    public bool Fail { get; set; }
    public int Reads;
    public bool TryRead(out DisplayGeometry geometry)
    {
        Reads++;
        geometry = Geometry;
        if (Fail) throw new InvalidOperationException("no screen");
        return true;
    }
}

internal sealed class FakeStatusSource : IIosStatusSource
{
    public SdkStatus? Value { get; set; }
    public SdkStatus? Read() => Value;
}

internal sealed class ManualDeadlines : IDeadlineScheduler
{
    private sealed class Item : IDisposable
    {
        public TimeSpan Delay;
        public Action? Callback;
        public void Dispose() => Callback = null;
    }

    private readonly List<Item> _items = new();
    public TimeSpan? LastDelay { get; private set; }
    public int Pending => _items.FindAll(i => i.Callback != null).Count;

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        LastDelay = delay;
        var item = new Item { Delay = delay, Callback = callback };
        _items.Add(item);
        return item;
    }

    public void FireAll()
    {
        foreach (var i in _items.ToArray())
        {
            var cb = i.Callback;
            i.Callback = null;
            cb?.Invoke();
        }
    }
}

internal sealed class FakeIosReport : IIosReportNative
{
    public string ReportId { get; set; } = "r1";
    public string ReportType { get; set; } = "bug";
    public string? Summary { get; set; }
    public string? Description { get; set; }
    public string? Email { get; set; }
    public int Severity { get; set; }
    public int AttachmentCount { get; set; }
    public readonly List<IReadOnlyList<string>> LabelSets = new();
    public readonly List<string> Attachments = new();
    public bool Refuse { get; set; }
    /// <summary>What +[Bugsee reportHandlerCompletionAwaited] answered when the callback arrived (default: a live report).</summary>
    public bool CompletionAwaited { get; set; } = true;

    public void ReplaceLabels(IReadOnlyList<string> labels) => LabelSets.Add(labels);
    public void ClearLabels() { }
    public readonly List<(string Path, bool Move, long Length)> FileAdds = new();
    public bool AddAttachmentFromFile(string path, string name, string? mimeType, bool move)
    {
        FileAdds.Add((path, move, File.Exists(path) ? new FileInfo(path).Length : -1));
        if (Refuse) return false;
        Attachments.Add(name);
        return true;
    }
    public bool AddAttachmentFromBytes(byte[] data, string name, string? mimeType) { if (Refuse) return false; Attachments.Add(name); return true; }
    public void ClearAttachments() => Attachments.Clear();
}

internal sealed class FakeHook : IIosReportHook
{
    public Action<IosReportProxy, Action>? Before { get; set; }
    public Action<IosReportProxy, Action>? After { get; set; }
    public int BeforeCalls;
    public int AfterCalls;

    public void OnBefore(IosReportProxy report, Action complete) { BeforeCalls++; if (Before != null) Before(report, complete); else complete(); }
    public void OnAfter(IosReportProxy report, Action complete) { AfterCalls++; if (After != null) After(report, complete); else complete(); }
}

internal static class IosT
{
    public static NetworkEventRecord Net(string id, string? stage = "complete")
        => new NetworkEventRecord(id, "GET", "https://example.invalid/x", stage, 200, null, null, "body", 4);

    public static BreadcrumbRecord Crumb(string message, string? level = "info", long ts = 0)
        => new BreadcrumbRecord("cat", "manual", message, level, null, ts);

    public static IosAdapterCore Core(FakeIosBridge? bridge = null, FakeMain? main = null, FakeScreen? screen = null,
        FakeStatusSource? status = null, ManualDeadlines? deadlines = null)
        => new IosAdapterCore(bridge ?? new FakeIosBridge(), main ?? new FakeMain(), screen ?? new FakeScreen(), status, deadlines ?? new ManualDeadlines(), new BugseePlugin.Tests.Channel.InlineScheduler());
}
