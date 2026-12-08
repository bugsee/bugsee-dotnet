using System;
using System.Collections.Generic;
using System.Linq;

namespace BugseePlugin.Internal.Options;

/// <summary>
/// Typed constants for the <c>com.bugsee.option.*</c> keys the new SDK wrapper needs (workbook 9.1), plus the two
/// non-prefixed iOS keys. NEVER hand-edit a string here without the tests: every constant, its platforms, its
/// Android module and its value type are checked against tables extracted from the pinned SDKs (Android 7.7.0 source
/// at tag v7.7.0; iOS 7.2.0 published options manifest) by OptionKeysTests, and a key the SDK drops fails the build
/// (workbook 9.6.3: a dropped key is silently ignored by the SDK, so nothing else would tell).
///
/// JUSTIFICATION for what is exposed (nothing else is, 9.6.1 / "bind only what the new SDK requires"): the keys the
/// customer-facing launch options surface (the set the previous SDK's launch options carried, re-derived against the
/// pinned SDKs: duration, data size, pending-report limits, crash/hang/exit detection, log/network/screenshot/
/// video/view-hierarchy/breadcrumb capture, report triggers, default priorities, report-dialog requirements), the
/// crash-signal keys this wrapper must pass explicitly, and the hidden keys the wrapper itself sets (endpoint,
/// wrapper identity). Platform-only keys appear on purpose: they are what the per-platform gate exists for.
/// Not public API; the facade will hide it.
/// </summary>
internal static class OptionKeys
{
    public const string Prefix = "com.bugsee.option.";

    private static OptionKey Shared(string suffix, OptionValueType type) =>
        new(Prefix + suffix, type, OptionPlatforms.Both, AndroidModule.Core, false);

    private static OptionKey AndroidOnly(string suffix, OptionValueType type) =>
        new(Prefix + suffix, type, OptionPlatforms.Android, AndroidModule.Core, false);

    private static OptionKey IosOnly(string suffix, OptionValueType type) =>
        new(Prefix + suffix, type, OptionPlatforms.Ios, AndroidModule.None, false);

    // ---- config ----
    public static readonly OptionKey Duration = Shared("config.duration", OptionValueType.Int);
    public static readonly OptionKey WifiOnlyUpload = Shared("config.wifi-only-upload", OptionValueType.Boolean);
    /// <summary>Megabytes. Shared, but the DEFAULTS DIFFER per platform in the pinned SDKs; never assume equal defaults.</summary>
    public static readonly OptionKey MaxDataSize = Shared("config.max-data-size", OptionValueType.Int);
    public static readonly OptionKey MaxPendingReports = Shared("config.max-pending-reports", OptionValueType.Int);
    /// <summary>Days.</summary>
    public static readonly OptionKey MaxPendingReportAge = Shared("config.max-pending-report-age", OptionValueType.Int);
    public static readonly OptionKey ReportHandlerCallbackTimeout = AndroidOnly("config.report-handler-callback-timeout", OptionValueType.Int);

    // ---- detect ----
    public static readonly OptionKey DetectCrash = Shared("detect.crash", OptionValueType.Boolean);
    public static readonly OptionKey DetectHang = Shared("detect.hang", OptionValueType.Boolean);
    public static readonly OptionKey DetectExit = Shared("detect.exit", OptionValueType.Boolean);
    public static readonly OptionKey DetectExitBackgroundLowMemoryAsError = AndroidOnly("detect.exit.bg_low_memory_as_error", OptionValueType.Boolean);
    /// <summary>Android 7.7.0: exits killed by the Android 17 Memory Limiter are reported as AppExit::MemoryLimit (native default true, only while exit detection runs). Reachable through SetCustomOption; there is no typed launch property (docs/sdk-upgrade/7.7.0-7.2.0.md).</summary>
    public static readonly OptionKey DetectExitMemoryLimit = AndroidOnly("detect.exit.memory_limit", OptionValueType.Boolean);
    /// <summary>Android NDK module only: native crash detection.</summary>
    public static readonly OptionKey DetectCrashNdk = new(Prefix + "detect.crash-ndk", OptionValueType.Boolean, OptionPlatforms.Android, AndroidModule.Ndk, false);

    // ---- capture ----
    public static readonly OptionKey CaptureLogs = Shared("capture.logs", OptionValueType.Boolean);
    public static readonly OptionKey CaptureLogsLevel = Shared("capture.logs.level", OptionValueType.Enum);
    public static readonly OptionKey CaptureNetwork = Shared("capture.network", OptionValueType.Boolean);
    public static readonly OptionKey CaptureNetworkBodySizeLimit = Shared("capture.network.body-size-limit", OptionValueType.Int);
    public static readonly OptionKey CaptureScreenshot = Shared("capture.screenshot", OptionValueType.Boolean);
    public static readonly OptionKey CaptureViewHierarchy = Shared("capture.view-hierarchy", OptionValueType.Boolean);
    public static readonly OptionKey CaptureBreadcrumbs = Shared("capture.breadcrumbs", OptionValueType.Boolean);
    public static readonly OptionKey CaptureVideo = Shared("capture.video", OptionValueType.Boolean);
    public static readonly OptionKey CaptureVideoQuality = Shared("capture.video.quality", OptionValueType.Enum);
    public static readonly OptionKey CaptureVideoFrameRate = Shared("capture.video.frame-rate", OptionValueType.Enum);
    public static readonly OptionKey CaptureAvPlayer = IosOnly("capture.avplayer", OptionValueType.Boolean);
    public static readonly OptionKey CaptureDeviceNetworkNames = IosOnly("capture.device-network-names", OptionValueType.Boolean);
    public static readonly OptionKey CaptureDiskSpace = IosOnly("capture.disk-space", OptionValueType.Boolean);
    public static readonly OptionKey CaptureBluetoothStatus = IosOnly("capture.bluetooth-status", OptionValueType.Boolean);
    public static readonly OptionKey CaptureLogsOsLog = IosOnly("capture.logs.oslog", OptionValueType.Boolean);

    // ---- performance ----
    public static readonly OptionKey PerformanceEnabled = Shared("performance.enabled", OptionValueType.Boolean);
    /// <summary>0 to 1.</summary>
    public static readonly OptionKey PerformanceSampleRate = Shared("performance.sample-rate", OptionValueType.Float);

    /// <summary>
    /// Crash signal mask (<see cref="CrashSignals"/>). On Android the key is registered by the NDK module only.
    /// The .NET default mask is chosen by the launch translation (CrashSignalMask.DefaultForDotNet,
    /// docs/facade/crash-mask-decision.md), not by this key table.
    /// </summary>
    public static readonly OptionKey CaptureCrashSignals = new(Prefix + "capture.crash-signals", OptionValueType.Int, OptionPlatforms.Both, AndroidModule.Ndk, false);
    public static readonly OptionKey CaptureCrashHandlerType = IosOnly("capture.crash-handler-type", OptionValueType.Enum);

    // ---- reporting ----
    public static readonly OptionKey ReportingTriggerShake = Shared("reporting.triggers.shake", OptionValueType.Boolean);
    public static readonly OptionKey ReportingTriggerScreenshot = Shared("reporting.triggers.screenshot", OptionValueType.Boolean);
    public static readonly OptionKey ReportingTriggerNotificationBar = AndroidOnly("reporting.triggers.notification-bar", OptionValueType.Boolean);
    public static readonly OptionKey ReportingTriggerBroadcast = AndroidOnly("reporting.triggers.broadcast", OptionValueType.Boolean);
    public static readonly OptionKey ReportingDefaultCrashPriority = Shared("reporting.defaults.crash-priority", OptionValueType.Enum);
    public static readonly OptionKey ReportingDefaultErrorPriority = Shared("reporting.defaults.error-priority", OptionValueType.Enum);
    public static readonly OptionKey ReportingDefaultBugPriority = Shared("reporting.defaults.bug-priority", OptionValueType.Enum);
    public static readonly OptionKey ReportingUiSummaryRequired = Shared("reporting.ui.summary-required", OptionValueType.Boolean);
    public static readonly OptionKey ReportingUiDescriptionRequired = Shared("reporting.ui.description-required", OptionValueType.Boolean);
    public static readonly OptionKey ReportingUiEmailRequired = Shared("reporting.ui.email-required", OptionValueType.Boolean);
    public static readonly OptionKey ReportingUiPrioritySelectorEnabled = Shared("reporting.ui.priority-selector-enabled", OptionValueType.Boolean);

    // ---- hidden (workbook 9.4) ----
    /// <summary>Endpoint WITHOUT the API version (9.2). Hidden on both platforms.</summary>
    public static readonly OptionKey HiddenEndpoint = new(Prefix + "$$ENDPOINT", OptionValueType.String, OptionPlatforms.Both, AndroidModule.Core, true);
    /// <summary>Wrapper identity map. Android only; iOS carries identity in <see cref="WrapperInfo"/>.</summary>
    public static readonly OptionKey HiddenWrapper = new(Prefix + "$$WRAPPER", OptionValueType.Map, OptionPlatforms.Android, AndroidModule.Core, true);
    public static readonly OptionKey HiddenDebug = new(Prefix + "$$DEBUG", OptionValueType.Boolean, OptionPlatforms.Android, AndroidModule.Core, true);

    // ---- iOS flat keys (not in the published options manifest) ----
    /// <summary>
    /// iOS top-level <c>wrapper_info</c> launch option: dictionary with <see cref="WrapperInfoType"/>,
    /// <see cref="WrapperInfoVersion"/>, <see cref="WrapperInfoBuild"/>. For .NET it is REQUIRED, not a fallback: the SDK's
    /// .NET crash defaults key off <c>wrapper_info.type == "DOTNET"</c>, not off setWrapper (iOS sync report 3.2).
    /// Hidden for the purpose of <c>sdk.options</c> upload (see <see cref="OptionKeyGate"/>).
    /// </summary>
    public static readonly OptionKey WrapperInfo = new("wrapper_info", OptionValueType.Map, OptionPlatforms.Ios, AndroidModule.None, true);
    public const string WrapperInfoType = "type";
    public const string WrapperInfoVersion = "version";
    public const string WrapperInfoBuild = "build";
    /// <summary>The exact string the iOS SDK recognises for a .NET host (BGSWrapperOptions.m:31).</summary>
    public const string WrapperInfoTypeDotNet = "DOTNET";

    /// <summary>Every key above, for the gate and for the tests.</summary>
    public static IReadOnlyList<OptionKey> All { get; } = typeof(OptionKeys)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.FieldType == typeof(OptionKey))
        .Select(f => (OptionKey)f.GetValue(null)!)
        .ToArray();

    public static OptionKey? Find(string key) => All.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.Ordinal));
}
