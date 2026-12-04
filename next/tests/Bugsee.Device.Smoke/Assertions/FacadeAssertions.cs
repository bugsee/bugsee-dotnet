using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Evidence;
using static BugseePlugin.Device.Smoke.Assertions.SmokeAssertions;

namespace BugseePlugin.Device.Smoke.Assertions;

/// <summary>The "facade" scenario: lifecycle order, status transitions, attachment limits (5 x 3 MiB), log filter, log sources, blackout.</summary>
public static class FacadeAssertions
{
    private static List<string> Strings(RunEvidence run, string step) =>
        run.Events.Where(e => e.Step == step && e.Value.ValueKind == JsonValueKind.String).Select(e => e.Value.GetString()!).ToList();

    private static bool InOrder(IReadOnlyList<string> all, params string[] wanted)
    {
        var from = 0;
        foreach (var w in wanted)
        {
            var i = all.Skip(from).ToList().IndexOf(w);
            if (i < 0) { return false; }
            from += i + 1;
        }
        return true;
    }

    public static IReadOnlyList<Check> Run(RunEvidence run)
    {
        var checks = new List<Check>();
        var nonce = run.Nonce ?? "";
        var life = Strings(run, "lifecycle");
        var status = Strings(run, "status-changed");

        checks.Add(Check.Of("lifecycle.launch-order", InOrder(life, "Launching", "Launched"), string.Join(",", life)));
        var before = Strings(run, "status-before");
        checks.Add(Check.Of("status.before-launch", before.Count == 1 && (before[0] == "NotLaunched" || before[0] == "Stopped"), "status before LaunchAsync (documented: NotLaunched, or the native seed Stopped)=" + string.Join(",", before)));
        checks.Add(Check.Of("status.transitions", before.Count == 1 && InOrder(status, before[0] + ">Launching", "Launching>Launched"), string.Join(",", status)));
        checks.Add(Check.Of("lifecycle.upload-order", InOrder(life, "BeforeReportAssembled", "AfterReportAssembled", "BeforeReportUploaded", "ReportUploadFailedWithFutureRetry"), string.Join(",", life)));
        checks.Add(Check.Of("lifecycle.blackout", InOrder(life, "BlackoutStarted", "BlackoutEnded"), string.Join(",", life)));

        var bo = run.Step("blackout")?.Value;
        var during = bo is { ValueKind: JsonValueKind.Object } b1 && b1.TryGetProperty("during", out var d) && d.ValueKind == JsonValueKind.True;
        var after = bo is { ValueKind: JsonValueKind.Object } b2 && b2.TryGetProperty("after", out var a) && a.ValueKind == JsonValueKind.False;
        checks.Add(Check.Of("blackout.state", during && after, "blackout=" + bo));

        // 7 attachments offered: 3 MiB (ok), 3 MiB + 1 (refused), four small (ok, five accepted in all), a sixth small one (refused)
        var results = run.Step("attach-results")?.Value is { ValueKind: JsonValueKind.Array } arr ? arr.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.True).ToList() : new List<bool>();
        var expected = new[] { true, false, true, true, true, true, false };
        checks.Add(Check.Of("attachments.limits", results.SequenceEqual(expected), "results=" + string.Join(",", results)));

        var bundle = run.Bundles.FirstOrDefault(x => Str(x.Request, "summary") == "facade-" + nonce);
        checks.Add(Check.Of("bundle.facade-present", bundle != null, bundle != null ? bundle.File : "no bundle with summary facade-" + nonce));
        if (bundle != null)
        {
            var msgs = Events(bundle, ".log.json").Select(e => Str(e, "message") ?? "").ToList();
            // the filter must see captured lines (console, trace) and, by the plan, lines logged through Bugsee.Log too
            checks.Add(Check.Of("logs.filter-redacts-captured", !msgs.Any(m => m.Contains("SECRET-LOG-console")), "leaked=" + msgs.Count(m => m.Contains("SECRET-LOG-console"))));
            checks.Add(Check.Of("logs.filter-redacts-api", !msgs.Any(m => m.Contains("SECRET-LOG-api")), "leaked=" + msgs.Count(m => m.Contains("SECRET-LOG-api"))));
            checks.Add(Check.Of("logs.kept-once", msgs.Count(m => m == "facade-keep " + nonce) == 1, "count=" + msgs.Count(m => m == "facade-keep " + nonce)));
            checks.Add(Check.Of("logs.trace-once", msgs.Count(m => m.Contains("facade-trace " + nonce)) == 1, "count=" + msgs.Count(m => m.Contains("facade-trace " + nonce))));
            checks.Add(Check.Of("logs.console-once", msgs.Count(m => m.Contains("facade-console " + nonce)) == 1, "count=" + msgs.Count(m => m.Contains("facade-console " + nonce))));

            var sizes = bundle.Files.Where(f => f.Key.EndsWith(".attachment.bgsfile", StringComparison.Ordinal)).Select(f => f.Value.Length).OrderBy(x => x).ToList();
            checks.Add(Check.Of("attachments.bundle", sizes.SequenceEqual(new[] { 10, 11, 12, 13, 3 * 1024 * 1024 }), "attachment sizes=" + string.Join(",", sizes)));

            var net = Events(bundle, ".network.json").Where(e => (Str(e, "url") ?? "").Contains("facade-dead-port")).ToList();
            var befores = net.Where(e => Str(e, "type") == "before").ToList();
            checks.Add(Check.Of("network.dead-port-once", befores.Count == 1, "before events=" + befores.Count + " mechanisms=" + string.Join(",", befores.Select(e => Str(e, "mechanism")))));
            var harness = Events(bundle, ".network.json").Count(e => (Str(e, "url") ?? "").Contains("/__event"));
            checks.Add(Check.Of("network.harness-not-captured", harness == 0, "network events for the harness evidence endpoint=" + harness));
            var leaked = net.Count(e => Path(e, "custom", "headers", "Authorization") is { ValueKind: JsonValueKind.String } h && h.GetString() != "<redacted>");
            checks.Add(Check.Of("network.authorization-redacted", leaked == 0, "unredacted Authorization headers=" + leaked));
        }
        return checks;
    }
}
