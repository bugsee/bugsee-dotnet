using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>The plan plus the crash-signal mask to hand to the native SDK (<c>capture.crash-signals</c>).</summary>
internal readonly record struct CrashGateResolution(CrashGatePlan Plan, CrashSignals EffectiveMask);

/// <summary>
/// The recommended <c>CrashSignalMask</c> default as a function of the strategy plan (docs/facade/p7-crashgate.md section 7).
/// Pure. <see cref="CrashSignalMask.DefaultForDotNet(Architecture)"/> is the gate-off default and is not edited here.
/// </summary>
internal static class CrashGateMaskPolicy
{
    public static CrashSignals DefaultMask(in CrashGatePlan plan, Architecture architecture, bool deviceVerified) => CrashSignals.None;
}

/// <summary>
/// The entry point P2's launch plan consumes (docs/facade/p7-crashgate.md section 6). Nothing in this module calls it from
/// P2's files; P2 wires it.
/// </summary>
internal static class CrashGateHook
{
    /// <summary>Reads runtime, version and architecture from this process; never throws.</summary>
    public static CrashGateResolution Resolve(int requestedStrategy, CrashGatePlatform platform, int apiLevel, CrashSignals? explicitMask) =>
        default;

    /// <summary>The testable form: everything but the mask is given, plus whether the gate is device verified.</summary>
    public static CrashGateResolution Resolve(in CrashGateInputs inputs, CrashSignals? explicitMask, bool deviceVerified) => default;
}
