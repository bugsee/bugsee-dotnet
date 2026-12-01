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
    private const CrashSignals Gateable = CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe;

    /// <summary>First .NET 10 servicing release whose Mono survives the async stack walk of a native crash (dotnet/runtime#123346).</summary>
    private static readonly Version FirstFixedMono10 = new(10, 0, 4);

    private static readonly Version FirstBrokenMono10 = new(10, 0, 0);

    public static CrashGatePlan Plan(in CrashGateInputs inputs)
    {
        if (inputs.RequestedStrategy == CrashGateStrategy.Preload)
        {
            return Off(CrashGateReason.PreloadUnsupported);
        }
        if (inputs.RequestedStrategy != CrashGateStrategy.ChainAtStart && inputs.RequestedStrategy != CrashGateStrategy.Auto)
        {
            return Off(CrashGateReason.StrategyDefault);
        }
        if (inputs.Platform != CrashGatePlatform.Android && inputs.Platform != CrashGatePlatform.Apple)
        {
            return Off(CrashGateReason.UnsupportedPlatform);
        }
        if (inputs.Runtime == CrashRuntime.Unknown)
        {
            return Off(CrashGateReason.UnknownRuntime);
        }
        if (inputs.Runtime != CrashRuntime.Mono)
        {
            return Off(CrashGateReason.RuntimeNotSupported);
        }
        var version = inputs.RuntimeVersion;
        if (version != null && version >= FirstBrokenMono10 && version < FirstFixedMono10)
        {
            return Off(CrashGateReason.RuntimeVersionBroken);
        }
        if (inputs.Platform == CrashGatePlatform.Android && inputs.ApiLevel < 26)
        {
            return Off(CrashGateReason.ApiLevelTooLow);
        }
        if (inputs.Platform == CrashGatePlatform.Apple && !inputs.AppleGateEnabled)
        {
            return Off(CrashGateReason.AppleUnverified);
        }

        var gated = inputs.SdkMask & Gateable;
        if (inputs.Architecture != Architecture.X86 && inputs.Architecture != Architecture.X64)
        {
            gated &= ~CrashSignals.Fpe;
        }
        if (gated == CrashSignals.None)
        {
            return Off(CrashGateReason.NoGatedSignals);
        }
        var block = inputs.Platform == CrashGatePlatform.Android ? CrashGateBlockMode.RawSyscall : CrashGateBlockMode.None;
        return new CrashGatePlan(true, CrashGateReason.Active, gated, block, ForwardFirstPredicate.DefaultNullAreaLimit);
    }

    private static CrashGatePlan Off(CrashGateReason reason) =>
        new(false, reason, CrashSignals.None, CrashGateBlockMode.None, 0);
}
