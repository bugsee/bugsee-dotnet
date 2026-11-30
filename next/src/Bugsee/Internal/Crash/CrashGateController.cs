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
    public CrashGateController(CrashGatePlan plan, ICrashGateNative native)
    {
    }

    public static CrashGateController Create(CrashGatePlan plan) => new(plan, CrashGateInterop.Instance);

    public CrashGateOutcome Outcome => CrashGateOutcome.NotRun;

    /// <summary>The signals the gate is installed for (None until <see cref="AfterLaunch"/> succeeded).</summary>
    public CrashSignals Installed => CrashSignals.None;

    public bool BeforeLaunch() => false;

    public bool AfterLaunch() => false;

    public void Uninstall()
    {
    }
}
