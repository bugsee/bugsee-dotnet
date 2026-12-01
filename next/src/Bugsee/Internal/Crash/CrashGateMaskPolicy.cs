using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>The plan plus the crash-signal mask to hand to the native SDK (<c>capture.crash-signals</c>).</summary>
internal readonly record struct CrashGateResolution(CrashGatePlan Plan, CrashSignals EffectiveMask, CrashGateController? Controller = null);

/// <summary>
/// The recommended <c>CrashSignalMask</c> default as a function of the strategy plan (docs/facade/p7-crashgate.md section 7).
/// Pure. <see cref="CrashSignalMask.DefaultForDotNet(Architecture)"/> is the gate-off default and is not edited here.
/// </summary>
internal static class CrashGateMaskPolicy
{
    public static CrashSignals DefaultMask(in CrashGatePlan plan, Architecture architecture, bool deviceVerified)
    {
        var mask = CrashSignalMask.DefaultForDotNet(architecture);
        if (!plan.Active || !deviceVerified)
        {
            return mask;
        }
        mask |= CrashSignals.Segv | CrashSignals.Bus;
        if (architecture == Architecture.X86 || architecture == Architecture.X64)
        {
            // The runtime relies on SIGFPE for managed division by zero only here; the gate makes it safe to report.
            mask |= CrashSignals.Fpe;
        }
        return mask;
    }
}

/// <summary>Resolves the gate for one launch: the requested strategy (<c>(int)CrashHandlerStrategy</c>) and the embedder's mask, or null.</summary>
internal delegate CrashGateResolution CrashGateResolver(int requestedStrategy, CrashSignals? explicitMask);

/// <summary>The production resolver: this process's runtime and API level, the real native library. Android only.</summary>
internal static class CrashGateLaunch
{
    public static readonly CrashGateResolver Android = (strategy, mask) =>
        CrashGateHook.Resolve(strategy, CrashGatePlatform.Android, AndroidApiLevel(), mask);

    private static int AndroidApiLevel()
    {
#if ANDROID
        try
        {
            return (int)global::Android.OS.Build.VERSION.SdkInt;
        }
        catch (Exception)
        {
            return 0;
        }
#else
        return 0; // unknown: the planner answers ApiLevelTooLow, the gate stays Off
#endif
    }
}

/// <summary>
/// The entry point P2's launch plan consumes (docs/facade/p7-crashgate.md section 6). The launch path
/// (<c>LaunchOptionsTranslator</c> and <c>LifecycleController</c>) calls it through <see cref="CrashGateResolver"/>.
/// </summary>
internal static class CrashGateHook
{
    /// <summary>Reads runtime, version and architecture from this process; never throws.</summary>
    public static CrashGateResolution Resolve(int requestedStrategy, CrashGatePlatform platform, int apiLevel, CrashSignals? explicitMask)
    {
        var runtime = CrashRuntime.Unknown;
        Version? version = null;
        try
        {
            runtime = CrashRuntimeDetector.Detect();
            version = Environment.Version;
        }
        catch (Exception)
        {
            // Unknown runtime: the planner answers Off.
        }
        var inputs = new CrashGateInputs(requestedStrategy, platform, runtime, version, apiLevel,
            RuntimeInformation.ProcessArchitecture, CrashSignals.None, CrashGateEvidence.AppleGateEnabled);
        return Resolve(inputs, explicitMask, CrashGateEvidence.DeviceVerified, CrashGateInterop.Instance);
    }

    /// <summary>
    /// The testable form: everything but the mask is given, plus whether the gate is device verified and the native seam.
    /// The snapshot is taken here, before the mask is final, and the mask is widened only when the snapshot covers the gated
    /// signals. The returned controller already holds the snapshot: the launch path calls only <c>AfterLaunch</c>.
    /// </summary>
    public static CrashGateResolution Resolve(in CrashGateInputs inputs, CrashSignals? explicitMask, bool deviceVerified, ICrashGateNative native)
    {
        if (explicitMask.HasValue)
        {
            var mask = explicitMask.Value;
            if (!deviceVerified)
            {
                // Not device verified: the mask stays the embedder's, the plan is Off, no snapshot and no install.
                var offPlan = CrashGatePlanner.Plan(inputs with { RequestedStrategy = CrashGateStrategy.Default, SdkMask = mask });
                return new CrashGateResolution(offPlan, mask, new CrashGateController(offPlan, native));
            }
            var plan = CrashGatePlanner.Plan(inputs with { SdkMask = mask });
            var controller = new CrashGateController(plan, native);
            controller.BeforeLaunch();
            return new CrashGateResolution(plan, mask, controller);
        }

        // No embedder mask: ask first whether a gate could be active at all (probe with every gateable signal in the mask).
        var probe = CrashGatePlanner.Plan(inputs with { SdkMask = CrashSignals.All });
        if (!probe.Active || !deviceVerified)
        {
            var off = CrashGateMaskPolicy.DefaultMask(probe, inputs.Architecture, false);
            var offPlan = CrashGatePlanner.Plan(inputs with { SdkMask = off });
            return new CrashGateResolution(offPlan, off, new CrashGateController(offPlan, native));
        }

        // Snapshot first: widen the mask only if the runtime has a handler the gate can sit in front of.
        var probeController = new CrashGateController(probe, native);
        if (!probeController.BeforeLaunch())
        {
            var old = CrashGateMaskPolicy.DefaultMask(probe, inputs.Architecture, false);
            return new CrashGateResolution(CrashGatePlanner.Plan(inputs with { SdkMask = old }), old, probeController);
        }
        var effective = CrashGateMaskPolicy.DefaultMask(probe, inputs.Architecture, true);
        var finalPlan = CrashGatePlanner.Plan(inputs with { SdkMask = effective });
        return new CrashGateResolution(finalPlan, effective, probeController.WithPlan(finalPlan));
    }
}
