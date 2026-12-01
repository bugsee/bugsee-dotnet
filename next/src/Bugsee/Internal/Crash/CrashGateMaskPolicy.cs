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

/// <summary>
/// The entry point P2's launch plan consumes (docs/facade/p7-crashgate.md section 6). Nothing in this module calls it from
/// P2's files; P2 wires it.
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
