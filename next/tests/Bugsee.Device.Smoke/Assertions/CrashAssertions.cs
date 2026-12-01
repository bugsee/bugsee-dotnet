using System;
using System.Collections.Generic;
using BugseePlugin.Device.Smoke.Evidence;

namespace BugseePlugin.Device.Smoke.Assertions;

public static class CrashAssertions
{
    /// <summary>A caught NullReferenceException / DivideByZeroException must not become a native crash report. <paramref name="relaunch"/> is the run that follows (it uploads retained bundles).</summary>
    public static IReadOnlyList<Check> ManagedNullIsNotACrash(RunEvidence run, RunEvidence relaunch) => throw new NotImplementedException();

    /// <summary>A real native fault kills the process and, on the next launch, exactly one native crash report arrives.</summary>
    public static IReadOnlyList<Check> NativeCrashIsReported(RunEvidence run, RunEvidence relaunch, string signalName) => throw new NotImplementedException();
}
