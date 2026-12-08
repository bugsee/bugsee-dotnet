using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Tests.Adapters.Android;

internal static class AndroidSignatures
{
    public static readonly AndroidMethodSignature[] Modern =
    {
        new("log", 4), new("log", 5), new("currentTimeMillis", 0), new("addNetworkEvent", 2),
        new("addBreadcrumb", 1), new("addBreadcrumb", 2), new("onWrapperReady", 0),
    };

    /// <summary>What a pre-7.5.0 channel interface declares.</summary>
    public static readonly AndroidMethodSignature[] Old =
    {
        new("log", 4), new("addNetworkEvent", 2), new("addBreadcrumb", 1),
    };
}

internal sealed class FakeChannelNative : IAndroidChannelNative
{
    public IReadOnlyCollection<AndroidMethodSignature> DeclaredMethods { get; set; } = AndroidSignatures.Modern;
    public long Clock { get; set; } = 5000;
    public bool ThrowOnLog { get; set; }

    public readonly List<string> Calls = new();
    public readonly List<(string? Tag, string? Message, LogLevel? Level, LogSource Source, long? Timestamp)> Logs = new();
    public readonly List<(AndroidNetworkEventSpec Spec, bool RequiresFiltering)> Network = new();
    public readonly List<(AndroidBreadcrumbSpec Spec, bool? RequiresFiltering)> Crumbs = new();
    public int ReadyCalls;

    public void Log(string? tag, string? message, LogLevel? level, LogSource source)
    {
        if (ThrowOnLog) throw new InvalidOperationException("native secret text");
        lock (Calls) { Calls.Add("log4"); Logs.Add((tag, message, level, source, null)); }
    }

    public void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis)
    {
        if (ThrowOnLog) throw new InvalidOperationException("native secret text");
        lock (Calls) { Calls.Add("log5"); Logs.Add((tag, message, level, source, timestampMillis)); }
    }

    public long CurrentTimeMillis() => Clock;
    public long FactoryTimestampMillis() => Clock;

    public void AddNetworkEvent(AndroidNetworkEventSpec spec, bool requiresFiltering)
    {
        lock (Calls) { Calls.Add("net"); Network.Add((spec, requiresFiltering)); }
    }

    public void AddBreadcrumb(AndroidBreadcrumbSpec spec, bool requiresFiltering)
    {
        lock (Calls) { Calls.Add("crumb2"); Crumbs.Add((spec, requiresFiltering)); }
    }

    public void AddBreadcrumb(AndroidBreadcrumbSpec spec)
    {
        lock (Calls) { Calls.Add("crumb1"); Crumbs.Add((spec, null)); }
    }

    public void OnWrapperReady() => ReadyCalls++;
}

internal sealed class FakeWrapperNative : IAndroidWrapperNative
{
    public string? WrapperTypeString { get; set; } = WrapperIdentity.TypeString;
    public FakeChannelNative? Channel { get; set; }
    public string? StatusName { get; set; }
    public bool ThrowOnStatus { get; set; }
    public bool ThrowOnGetChannel { get; set; }
    public bool ThrowOnPublish { get; set; }
    public Action<int, int[]?>? OnPublish { get; set; }
    public bool ThrowOnReady { get; set; }
    public bool ThrowOnRefine { get; set; }

    public IAndroidWrapperEvents? Delegate { get; private set; }
    public int DelegateSets { get; private set; }
    public readonly List<string> Order = new();
    public readonly List<(string Version, string Build, IReadOnlyDictionary<string, string> Context)> Refines = new();
    public readonly List<(int Display, int[]? Buffer)> Published = new();
    public int ReadyCalls;

    public IAndroidChannelNative? GetChannel()
    {
        if (ThrowOnGetChannel) throw new InvalidOperationException("native secret text");
        return Channel;
    }

    public void SetDelegate(IAndroidWrapperEvents? events)
    {
        Delegate = events;
        DelegateSets++;
        Order.Add("delegate");
    }

    public void RefineIdentity(string version, string build, IReadOnlyDictionary<string, string> context)
    {
        if (ThrowOnRefine) throw new InvalidOperationException("native secret text");
        Refines.Add((version, build, context));
    }

    public void PublishSecureRectangles(int display, int[]? buffer)
    {
        OnPublish?.Invoke(display, buffer);
        if (ThrowOnPublish) throw new InvalidOperationException("native secret text");
        lock (Published) Published.Add((display, buffer));
        Order.Add("publish");
    }

    public void NotifyWrapperReady()
    {
        if (ThrowOnReady) throw new InvalidOperationException("native secret text");
        ReadyCalls++;
        Order.Add("ready");
    }

    public string? GetStatusName()
    {
        Order.Add("status");
        if (ThrowOnStatus) throw new InvalidOperationException("native secret text");
        return StatusName;
    }
}

internal sealed class FakeDisplays : IAndroidDisplayMetrics
{
    private readonly Dictionary<int, DisplayGeometry> _geometry = new() { [0] = new DisplayGeometry(1080, 2400, 2.5) };

    public IReadOnlyList<int> DisplayIds => _geometry.Keys.OrderBy(k => k).ToList();
    public bool Throw { get; set; }
    public void Set(int display, DisplayGeometry g) => _geometry[display] = g;

    public DisplayGeometry GetGeometry(int displayId)
    {
        if (Throw) throw new InvalidOperationException("metrics unavailable");
        return _geometry[displayId];
    }
}

internal sealed class ManualScheduler : IDeadlineScheduler
{
    private sealed class Item : IDisposable
    {
        public Action? Callback;
        public void Dispose() => Callback = null;
    }

    private readonly List<(TimeSpan Delay, Item Item)> _items = new();

    public int PendingCount => _items.Count(i => i.Item.Callback != null);
    public TimeSpan? LastDelay => _items.Count == 0 ? null : _items[^1].Delay;

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        var item = new Item { Callback = callback };
        _items.Add((delay, item));
        return item;
    }

    public void FireAll()
    {
        foreach (var (_, item) in _items.ToList())
        {
            var cb = item.Callback;
            item.Callback = null;
            cb?.Invoke();
        }
    }
}

internal sealed class FakeReportHandler : IManagedReportHandler
{
    public Action<ReportHook, object, Action>? Behavior { get; set; }
    public readonly List<(ReportHook Hook, object Report)> Calls = new();

    public void Handle(ReportHook hook, object report, Action done)
    {
        Calls.Add((hook, report));
        if (Behavior != null) Behavior(hook, report, done); else done();
    }
}

internal sealed class FakeViewHierarchy : IViewHierarchySource
{
    public Action<Action<string?>>? Behavior { get; set; }
    public int Calls;

    public void Capture(Action<string?> reply)
    {
        Calls++;
        Behavior?.Invoke(reply);
    }
}

/// <summary>The whole neutral adapter over fakes.</summary>
internal sealed class Harness
{
    public FakeWrapperNative Native { get; } = new();
    public FakeChannelNative Channel { get; } = new();
    public FakeDisplays Displays { get; } = new();
    public ChannelHolder Holder { get; } = new(scheduler: new BugseePlugin.Tests.Channel.InlineScheduler());
    public LifecycleDispatcher Lifecycle { get; } = new();
    public IdentityHolder Identity { get; } = new(WrapperIdentity.Bootstrap("0.1.0"));
    public SecureRegionRegistry Registry { get; }
    public ManualScheduler Scheduler { get; } = new();
    public FakeReportHandler Handler { get; } = new();
    public FakeViewHierarchy ViewHierarchy { get; } = new();
    public IManagedReportHandler? ActiveHandler { get; set; }
    public IViewHierarchySource? ActiveViewHierarchy { get; set; }
    public AndroidAdapterCore Core { get; }

    public Harness(bool withChannel = true, bool withHandler = true, bool withViewHierarchy = false)
    {
        if (withChannel) Native.Channel = Channel;
        if (withHandler) ActiveHandler = Handler;
        if (withViewHierarchy) ActiveViewHierarchy = ViewHierarchy;
        Registry = new SecureRegionRegistry(NativeUnit.PhysicalPixels, Displays);
        Core = new AndroidAdapterCore(
            Native, Displays, Holder, Lifecycle, Identity, Registry,
            new AndroidDataRequestRouter(() => ActiveViewHierarchy, Scheduler),
            new AndroidReportHandlerGlue(() => ActiveHandler, scheduler: Scheduler));
    }
}

internal static class NamesFixture
{
    public static string Path { get; } =
        System.IO.Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Adapters", "Android", "Fixtures", "android-names.txt");

    public static string ScriptPath { get; } =
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, "extract_names.py");

    public static IReadOnlyList<string> Of(string kind)
        => File.ReadAllLines(Path)
            .Where(l => l.Length > 0 && l[0] != '#' && l.StartsWith(kind + " ", StringComparison.Ordinal))
            .Select(l => l.Substring(kind.Length + 1))
            .ToList();
}
