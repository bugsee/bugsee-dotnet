using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>What the native signal gate offers managed code. Scalars only (no struct marshalling), a C ABI.</summary>
internal interface ICrashGateNative
{
    /// <summary>Before the SDK launches: remember the runtime's handlers. Returns the CrashSignals bits that have a handler to forward to.</summary>
    int Snapshot();

    /// <summary>After the SDK launched: install the gate for <paramref name="signals"/>. Returns the bits that were installed.</summary>
    int Install(int signals, int blockMode, ulong nullAreaLimit);

    /// <summary>Restore what the gate replaced (only if nobody replaced the gate since).</summary>
    void Uninstall();
}

/// <summary>What happened to the gate; read by diagnostics and tests, never shown to a user.</summary>
internal enum CrashGateOutcome
{
    NotRun = 0,
    NotActive,
    NotSnapshotted,
    NativeUnavailable,
    NothingToGate,
    Installed,
}

/// <summary>
/// Runs the two native calls around the SDK launch for an active plan (docs/facade/p7-crashgate.md section 6). Both methods are
/// synchronous, inline and never throw (a missing library or any native failure leaves the old signal order). No message,
/// no native text, no value is kept or logged.
/// </summary>
internal sealed class CrashGateController
{
    private readonly CrashGatePlan _plan;
    private readonly ICrashGateNative _native;
    private bool _snapshotTaken;
    private int _snapshot;
    private bool _installAttempted;

    public CrashGateController(CrashGatePlan plan, ICrashGateNative native)
    {
        _plan = plan;
        _native = native;
        Outcome = plan.Active ? CrashGateOutcome.NotRun : CrashGateOutcome.NotActive;
    }

    /// <summary>The same controller state (snapshot taken, outcome) for the plan that the final mask produced.</summary>
    internal CrashGateController WithPlan(CrashGatePlan plan) => new(plan, _native)
    {
        _snapshotTaken = _snapshotTaken,
        _snapshot = _snapshot,
        Outcome = plan.Active ? Outcome : CrashGateOutcome.NotActive,
    };

    public static CrashGateController Create(CrashGatePlan plan) => new(plan, CrashGateInterop.Instance);

    public CrashGatePlan Plan => _plan;

    public CrashGateOutcome Outcome { get; private set; }

    /// <summary>The signals the gate is installed for (None until <see cref="AfterLaunch"/> succeeded).</summary>
    public CrashSignals Installed { get; private set; }

    /// <summary>
    /// Immediately before the native SDK launches. Taken at most once: a second snapshot after the launch would record the SDK's
    /// handler as the runtime's. True when at least one gated signal has a runtime handler to forward to.
    /// </summary>
    public bool BeforeLaunch()
    {
        if (!_plan.Active || _snapshotTaken)
        {
            return false;
        }
        _snapshotTaken = true;
        try
        {
            _snapshot = _native.Snapshot();
        }
        catch (Exception)
        {
            // DllNotFoundException, EntryPointNotFoundException or anything native: the old order stays. Nothing is kept of it.
            Outcome = CrashGateOutcome.NativeUnavailable;
            return false;
        }
        if ((_snapshot & (int)_plan.GatedSignals) == 0)
        {
            Outcome = CrashGateOutcome.NothingToGate;
            return false;
        }
        return true;
    }

    /// <summary>Immediately after the native SDK launch call returned. True when the gate is installed for at least one signal.</summary>
    public bool AfterLaunch()
    {
        if (!_plan.Active || _installAttempted)
        {
            return false;
        }
        if (!_snapshotTaken)
        {
            Outcome = CrashGateOutcome.NotSnapshotted;
            return false;
        }
        var signals = _snapshot & (int)_plan.GatedSignals;
        if (Outcome != CrashGateOutcome.NotRun || signals == 0)
        {
            return false;
        }
        _installAttempted = true;
        int installed;
        try
        {
            installed = _native.Install(signals, (int)_plan.BlockMode, _plan.NullAreaLimit);
        }
        catch (Exception)
        {
            Outcome = CrashGateOutcome.NativeUnavailable;
            return false;
        }
        if (installed == 0)
        {
            Outcome = CrashGateOutcome.NothingToGate;
            return false;
        }
        Installed = (CrashSignals)installed;
        Outcome = CrashGateOutcome.Installed;
        return true;
    }

    /// <summary>Restores what the gate replaced. Never throws.</summary>
    public void Uninstall()
    {
        if (Installed == CrashSignals.None)
        {
            return;
        }
        Installed = CrashSignals.None;
        try
        {
            _native.Uninstall();
        }
        catch (Exception)
        {
            // Nothing to do: the process keeps whatever order it has.
        }
    }
}
