using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>Where the process runs; the gate has an Android and an Apple form.</summary>
internal enum CrashGatePlatform
{
    Other = 0,
    Android = 1,
    Apple = 2,
}

/// <summary>Why the plan is what it is. The names are documented in docs/facade/p7-crashgate.md (a test keeps them in step).</summary>
internal enum CrashGateReason
{
    Active = 0,
    StrategyDefault,
    PreloadUnsupported,
    UnsupportedPlatform,
    UnknownRuntime,
    RuntimeNotSupported,
    RuntimeVersionBroken,
    ApiLevelTooLow,
    AppleUnverified,
    NoGatedSignals,
}

/// <summary>How the gate keeps the signal from killing the process while the runtime handler runs.</summary>
internal enum CrashGateBlockMode
{
    None = 0,
    /// <summary>Raw <c>rt_sigprocmask</c> syscall (Android: ART's libsigchain drops <c>sigprocmask</c>).</summary>
    RawSyscall = 1,
}

/// <summary>The values of P2's <c>BugseeCrashHandlerStrategy</c>, by number (this module does not reference the public enum).</summary>
internal static class CrashGateStrategy
{
    public const int Default = 0;
    public const int ChainAtStart = 1;
    public const int Preload = 2;
    public const int Auto = 3;
}

internal readonly record struct CrashGateInputs(
    int RequestedStrategy,
    CrashGatePlatform Platform,
    CrashRuntime Runtime,
    Version? RuntimeVersion,
    int ApiLevel,
    Architecture Architecture,
    CrashSignals SdkMask,
    bool AppleGateEnabled);

internal readonly record struct CrashGatePlan(
    bool Active,
    CrashGateReason Reason,
    CrashSignals GatedSignals,
    CrashGateBlockMode BlockMode,
    ulong NullAreaLimit);

/// <summary>Strategy selection by runtime, platform, API level and version (docs/facade/p7-crashgate.md section 5). Pure.</summary>
internal static class CrashGatePlanner
{
    public static CrashGatePlan Plan(in CrashGateInputs inputs) =>
        new(false, CrashGateReason.StrategyDefault, CrashSignals.None, CrashGateBlockMode.None, 0);
}
