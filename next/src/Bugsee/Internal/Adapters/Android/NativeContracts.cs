using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;

// The namespace segment is "Droid" on purpose: a namespace named Android under Bugsee.* would shadow the global
// Android.* namespace for every platform file that lives beside it.
namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>A method as the probe sees it: the Java name and its parameter count.</summary>
internal readonly record struct AndroidMethodSignature(string Name, int ParameterCount);

/// <summary>A breadcrumb in the shape the native factory takes. Plain data; the platform builds the Java object.</summary>
internal sealed class AndroidBreadcrumbSpec
{
    public AndroidBreadcrumbSpec(long timestampMillis, string category, string type, string message, string? levelName,
        IReadOnlyDictionary<string, object>? data)
    {
        TimestampMillis = timestampMillis;
        Category = category;
        Type = type;
        Text = message;
        LevelName = levelName;
        Data = data;
    }

    /// <summary>0 means "the SDK stamps it" (Breadcrumb timestamps are validated by the SDK).</summary>
    public long TimestampMillis { get; }
    public string Category { get; }
    public string Type { get; }
    /// <summary>The breadcrumb text (not an error message).</summary>
    public string Text { get; }
    /// <summary>The Java enum constant name (for example DEBUG), or null.</summary>
    public string? LevelName { get; }
    /// <summary>Only string, bool, long and double values (see <see cref="AndroidSpecs"/>).</summary>
    public IReadOnlyDictionary<string, object>? Data { get; }
}

/// <summary>A network event in the shape the native factory takes.</summary>
internal sealed class AndroidNetworkEventSpec
{
    public AndroidNetworkEventSpec(string stageWire, string id, string mechanism, string? method, string? url,
        IReadOnlyDictionary<string, string>? headers, string? body, long size, int bodyByteSize, int responseCode,
        string? statusText)
    {
        StageWire = stageWire;
        Id = id;
        Mechanism = mechanism;
        Method = method;
        Url = url;
        Headers = headers;
        Body = body;
        Size = size;
        BodyByteSize = bodyByteSize;
        ResponseCode = responseCode;
        StatusText = statusText;
    }

    /// <summary>The SDK's own string for the stage (<c>NetworkEventStage.fromString</c>), validated by <see cref="AndroidNetworkStages"/>.</summary>
    public string StageWire { get; }
    public string Id { get; }
    public string Mechanism { get; }
    public string? Method { get; }
    public string? Url { get; }
    public IReadOnlyDictionary<string, string>? Headers { get; }
    public string? Body { get; }
    public long Size { get; }
    public int BodyByteSize { get; }
    public int ResponseCode { get; }
    public string? StatusText { get; }
}

/// <summary>
/// Mirrors the binding's <c>BugseeWrapperChannel</c> (read per call from <c>DotNetWrapper.Channel</c>, never kept).
/// The platform implements it over the generated type; every mapping by NAME lives in this folder and is tested.
/// </summary>
internal interface IAndroidChannelNative
{
    /// <summary>The methods the channel interface declares at RUNTIME (reflection on the Java class), for the capability probe.</summary>
    IReadOnlyCollection<AndroidMethodSignature> DeclaredMethods { get; }

    void Log(string? tag, string? message, LogLevel? level, LogSource source);

    void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis);

    long CurrentTimeMillis();

    /// <summary>The SDK's exchange-factory clock (same base as <see cref="CurrentTimeMillis"/>).</summary>
    long FactoryTimestampMillis();

    void AddNetworkEvent(AndroidNetworkEventSpec spec, bool requiresFiltering);

    void AddBreadcrumb(AndroidBreadcrumbSpec spec, bool requiresFiltering);

    /// <summary>The one-argument form, the only one an SDK older than 7.5.0 has.</summary>
    void AddBreadcrumb(AndroidBreadcrumbSpec spec);

    void OnWrapperReady();
}

/// <summary>What the Java adapter forwards to managed code (the thin delegate calls this). Never throws into native.</summary>
internal interface IAndroidWrapperEvents
{
    void OnLifecycleEvent(string? name, object? data);

    /// <summary>Main thread. <paramref name="reply"/> may be called once from any thread; further calls are ignored.</summary>
    void RequestData(string? dataType, Action<string?> reply);

    /// <summary>Live report-handler thread. <paramref name="completion"/> must run on every path.</summary>
    void OnReport(ReportHook hook, object? report, string? reportId, string? threadName, Action completion);
}

/// <summary>Mirrors <c>DotNetWrapper</c> and the SDK status getters the adapter is allowed to read.</summary>
internal interface IAndroidWrapperNative
{
    /// <summary><c>DotNetWrapper.getWrapperTypeString()</c>: the native copy of the type spelling.</summary>
    string? WrapperTypeString { get; }

    /// <summary>The CURRENT channel (the native static is read on each call); null before the SDK delivered one.</summary>
    IAndroidChannelNative? GetChannel();

    void SetDelegate(IAndroidWrapperEvents? events);

    void RefineIdentity(string version, string build, IReadOnlyDictionary<string, string> context);

    /// <summary>Null clears the display. The native side copies the array.</summary>
    void PublishSecureRectangles(int display, int[]? buffer);

    void NotifyWrapperReady();

    /// <summary><c>Bugsee.getStatus()</c> by the enum constant's name; null when it cannot be read.</summary>
    string? GetStatusName();
}

/// <summary>Display ids and per-display geometry, in physical pixels (Android takes pixels, workbook 6.3).</summary>
internal interface IAndroidDisplayMetrics : IDisplayMetrics
{
    IReadOnlyList<int> DisplayIds { get; }
}

/// <summary>The managed customer-handler side of the report hooks (the facade implements it).</summary>
internal interface IManagedReportHandler
{
    /// <summary>
    /// Called on the live handler thread. Call <paramref name="done"/> when finished; a throw or silence still completes the
    /// SDK's completion (fault, or the deadline).
    /// </summary>
    void Handle(ReportHook hook, object report, Action done);
}

/// <summary>The managed view-hierarchy source (a later task). Called on the main thread; must not block it.</summary>
internal interface IViewHierarchySource
{
    void Capture(Action<string?> reply);
}

internal enum ReportHook
{
    Before,
    After,
}
