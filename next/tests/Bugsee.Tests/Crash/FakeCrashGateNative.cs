using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Crash;

namespace BugseePlugin.Tests.Crash;

/// <summary>Recording fake of the native gate; can throw on any call.</summary>
internal sealed class FakeCrashGateNative : ICrashGateNative
{
    public List<string> Calls { get; } = new();
    public int SnapshotResult { get; set; }
    public int InstallResult { get; set; } = -1;
    public Exception? Throw { get; set; }
    public int LastSignals { get; private set; }
    public int LastBlockMode { get; private set; }
    public ulong LastLimit { get; private set; }

    public int Snapshot()
    {
        Calls.Add("snapshot");
        if (Throw != null) { throw Throw; }
        return SnapshotResult;
    }

    public int Install(int signals, int blockMode, ulong nullAreaLimit)
    {
        Calls.Add("install");
        if (Throw != null) { throw Throw; }
        LastSignals = signals;
        LastBlockMode = blockMode;
        LastLimit = nullAreaLimit;
        return InstallResult == -1 ? signals : InstallResult;
    }

    public void Uninstall()
    {
        Calls.Add("uninstall");
        if (Throw != null) { throw Throw; }
    }
}
