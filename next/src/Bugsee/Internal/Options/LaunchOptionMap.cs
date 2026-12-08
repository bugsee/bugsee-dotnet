using System.Collections.Generic;

namespace BugseePlugin.Internal.Options;

/// <summary>How a managed launch option value is written for the native SDK.</summary>
internal enum LaunchValueKind
{
    Bool,
    Int,
    Float,
    /// <summary>An enum: the native integer value (never a name or an ordinal).</summary>
    Enum,
    String,
}

/// <summary>One public launch option property and the native key it feeds.</summary>
internal sealed record LaunchOptionEntry(string Property, OptionKey Key, LaunchValueKind Kind);

/// <summary>
/// THE table from public launch option property to native key (generated once, then maintained here and checked by
/// LaunchOptionMapTests against the pinned option manifests and by reflection over the public option classes, so a new
/// property cannot ship unmapped). Not public API.
/// </summary>
internal static class LaunchOptionMap
{
    public static IReadOnlyList<LaunchOptionEntry> Entries { get; } = new LaunchOptionEntry[]
    {
        new("FrameRate", OptionKeys.CaptureVideoFrameRate, LaunchValueKind.Enum),
        new("MaxRecordingTime", OptionKeys.Duration, LaunchValueKind.Int),
        new("ShakeToReport", OptionKeys.ReportingTriggerShake, LaunchValueKind.Bool),
        new("CrashReport", OptionKeys.DetectCrash, LaunchValueKind.Bool),
        new("VideoEnabled", OptionKeys.CaptureVideo, LaunchValueKind.Bool),
        new("CaptureLogs", OptionKeys.CaptureLogs, LaunchValueKind.Bool),
        new("MonitorNetwork", OptionKeys.CaptureNetwork, LaunchValueKind.Bool),
        new("ReportPrioritySelector", OptionKeys.ReportingUiPrioritySelectorEnabled, LaunchValueKind.Bool),
        new("DefaultCrashPriority", OptionKeys.ReportingDefaultCrashPriority, LaunchValueKind.Enum),
        new("DefaultBugPriority", OptionKeys.ReportingDefaultBugPriority, LaunchValueKind.Enum),
        new("ScreenshotEnabled", OptionKeys.CaptureScreenshot, LaunchValueKind.Bool),
        new("ViewHierarchyEnabled", OptionKeys.CaptureViewHierarchy, LaunchValueKind.Bool),
        new("WifiOnlyUpload", OptionKeys.WifiOnlyUpload, LaunchValueKind.Bool),
        new("MaxDataSize", OptionKeys.MaxDataSize, LaunchValueKind.Int),
        new("MaxNetworkBodySize", OptionKeys.CaptureNetworkBodySizeLimit, LaunchValueKind.Int),
        new("CaptureDeviceAndNetworkNames", OptionKeys.CaptureDeviceNetworkNames, LaunchValueKind.Bool),
        new("ReportSummaryRequired", OptionKeys.ReportingUiSummaryRequired, LaunchValueKind.Bool),
        new("ReportDescriptionRequired", OptionKeys.ReportingUiDescriptionRequired, LaunchValueKind.Bool),
        new("ReportEmailRequired", OptionKeys.ReportingUiEmailRequired, LaunchValueKind.Bool),
        new("DetectExit", OptionKeys.DetectExit, LaunchValueKind.Bool),
        new("CaptureBreadcrumbs", OptionKeys.CaptureBreadcrumbs, LaunchValueKind.Bool),
        new("MaxPendingReports", OptionKeys.MaxPendingReports, LaunchValueKind.Int),
        new("MaxPendingReportAge", OptionKeys.MaxPendingReportAge, LaunchValueKind.Int),
        new("DetectHang", OptionKeys.DetectHang, LaunchValueKind.Bool),
        new("PerformanceEnabled", OptionKeys.PerformanceEnabled, LaunchValueKind.Bool),
        new("PerformanceSampleRate", OptionKeys.PerformanceSampleRate, LaunchValueKind.Float),
        new("NotificationBarTrigger", OptionKeys.ReportingTriggerNotificationBar, LaunchValueKind.Bool),
        new("LogLevel", OptionKeys.CaptureLogsLevel, LaunchValueKind.Enum),
        new("VideoQuality", OptionKeys.CaptureVideoQuality, LaunchValueKind.Enum),
        new("ReportingTriggerByBroadcast", OptionKeys.ReportingTriggerBroadcast, LaunchValueKind.Bool),
        new("ReportHandlerCallbackTimeout", OptionKeys.ReportHandlerCallbackTimeout, LaunchValueKind.Int),
        new("ReportingDefaultErrorPriority", OptionKeys.ReportingDefaultErrorPriority, LaunchValueKind.Enum),
        new("MonitorDiskSpace", OptionKeys.CaptureDiskSpace, LaunchValueKind.Bool),
        new("MonitorBluetoothStatus", OptionKeys.CaptureBluetoothStatus, LaunchValueKind.Bool),
        new("CaptureOSLogs", OptionKeys.CaptureLogsOsLog, LaunchValueKind.Bool),
        new("CaptureAVPlayer", OptionKeys.CaptureAvPlayer, LaunchValueKind.Bool),
    };

    /// <summary>Properties that are kept for source compatibility and never sent (the 7.x SDKs have no such option).</summary>
    public static IReadOnlyList<string> StoreOnly { get; } = new[]
    {
        "VideoMode",
        "ServiceMode",
        "NetworkResponseReadAhead",
        "ScreenshotToReport",
        "KillDetection",
        "Style",
    };

    /// <summary>Properties handled by the translator itself (not a plain key/value row).</summary>
    public static IReadOnlyList<string> Special { get; } = new[]
    {
        "Endpoint",
        "CrashSignals",
        "CrashHandlerStrategy",
        "StartupHoldRelease",
    };
}
