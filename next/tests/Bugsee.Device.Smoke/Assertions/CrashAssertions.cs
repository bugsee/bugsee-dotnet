using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Evidence;
using static BugseePlugin.Device.Smoke.Assertions.SmokeAssertions;

namespace BugseePlugin.Device.Smoke.Assertions;

public static class CrashAssertions
{
    private static bool IsCrash(Bundle b) =>
        b.RequestType == "crash" || (b.Crash is { } c && ((c.TryGetProperty("handled", out var h) && h.ValueKind == JsonValueKind.False) || (c.TryGetProperty("ndkCrash", out var n) && n.ValueKind == JsonValueKind.True)));

    private static int CrashIssuePosts(RunEvidence r) => r.IssuePosts.Count(p => Str(p, "type") == "crash");

    /// <summary>A caught NullReferenceException / DivideByZeroException must not become a native crash report. <paramref name="relaunch"/> is the run that follows (it uploads retained bundles).</summary>
    public static IReadOnlyList<Check> ManagedNullIsNotACrash(RunEvidence run, RunEvidence relaunch)
    {
        var crashBundles = run.Bundles.Concat(relaunch.Bundles).Count(IsCrash);
        var crashPosts = CrashIssuePosts(run) + CrashIssuePosts(relaunch);
        return new[]
        {
            Check.Of("null.caught", run.StepIsTrue("caught-nre") && run.StepIsTrue("caught-div0"), "caught-nre=" + run.Step("caught-nre")?.Value + " caught-div0=" + run.Step("caught-div0")?.Value),
            Check.Of("null.process-survived", run.ProcessAliveAtEnd && run.StepIsTrue("survived"), "alive=" + run.ProcessAliveAtEnd + " survived=" + run.Step("survived")?.Value),
            Check.Of("null.no-crash-report", crashBundles == 0 && crashPosts == 0, "crash bundles=" + crashBundles + " crash issue posts=" + crashPosts + " (this run + relaunch)"),
        };
    }

    /// <summary>A real native fault kills the process and, on the next launch, exactly one native crash report arrives.</summary>
    public static IReadOnlyList<Check> NativeCrashIsReported(RunEvidence run, RunEvidence relaunch, string signalName)
    {
        var checks = new List<Check>
        {
            Check.Of("native.process-died", !run.ProcessAliveAtEnd && run.Step("raising") != null && run.Step("returned-from-native-crash") == null,
                "alive=" + run.ProcessAliveAtEnd + " raising=" + (run.Step("raising") != null) + " returned=" + (run.Step("returned-from-native-crash") != null)),
        };
        var crashes = relaunch.Bundles.Where(IsCrash).ToList();
        var posts = CrashIssuePosts(relaunch);
        checks.Add(Check.Of("native.one-crash-report", crashes.Count == 1 && posts == 1, "crash bundles=" + crashes.Count + " crash issue posts=" + posts));
        if (crashes.Count >= 1)
        {
            var c = crashes[0].Crash;
            var sig = Str(Path(c, "signal"), "name");
            checks.Add(Check.Of("native.signal", sig == signalName, "signal=" + sig + " expected=" + signalName));
            var handledFalse = c is { } cc && cc.TryGetProperty("handled", out var h) && h.ValueKind == JsonValueKind.False;
            var ndk = c is { } c2 && c2.TryGetProperty("ndkCrash", out var n) && n.ValueKind == JsonValueKind.True;
            checks.Add(Check.Of("native.unhandled-ndk", handledFalse && ndk, "handled=false:" + handledFalse + " ndkCrash=true:" + ndk));
        }
        return checks;
    }
}
