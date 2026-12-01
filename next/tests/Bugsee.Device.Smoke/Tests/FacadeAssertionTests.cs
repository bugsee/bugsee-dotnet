using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Device.Smoke.Assertions;
using BugseePlugin.Device.Smoke.Evidence;
using Xunit;
using static BugseePlugin.Device.Smoke.Tests.Synth;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>The "facade" scenario: lifecycle order, status transitions, attachment limits, filters, log sources, blackout. One broken fact per test.</summary>
public class FacadeAssertionTests
{
    internal static List<AppEvent> GoodEvents() => new()
    {
        Ev("start", "null"), Ev("status-before", "\"NotLaunched\""),
        Ev("status-changed", "\"NotLaunched>Launching\""), Ev("lifecycle", "\"Launching\""),
        Ev("status-changed", "\"Launching>Launched\""), Ev("lifecycle", "\"Launched\""),
        Ev("blackout", "{\"during\":true,\"after\":false}"), Ev("lifecycle", "\"BlackoutStarted\""), Ev("lifecycle", "\"BlackoutEnded\""),
        Ev("attach-results", "[true,false,true,true,true,true,false]"),
        Ev("lifecycle", "\"BeforeReportAssembled\""), Ev("lifecycle", "\"AfterReportAssembled\""), Ev("lifecycle", "\"BeforeReportUploaded\""), Ev("lifecycle", "\"ReportUploadFailedWithFutureRetry\""),
        Ev("done", "null"),
    };

    internal static Bundle GoodBundle(string logs = null!, string network = null!, int[]? attachments = null)
    {
        logs ??= "{\"message\":\"facade-keep " + Nonce + "\"},{\"message\":\"[redacted]\"},{\"message\":\"[redacted]\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-console " + Nonce + "\"}";
        var files = new Dictionary<string, byte[]>
        {
            ["request.json"] = B("{\"type\":\"bug\",\"summary\":\"facade-" + Nonce + "\"}"),
            ["c.log.json"] = B("{\"version\":2,\"events\":[" + logs + "]}"),
            ["n.network.json"] = B(network ?? "{\"version\":2,\"events\":[{\"mechanism\":\"dotnet\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"before\",\"custom\":{\"headers\":{\"Authorization\":\"<redacted>\"}}},{\"mechanism\":\"dotnet\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"error\"}]}"),
        };
        var i = 0;
        foreach (var size in attachments ?? new[] { 3 * 1024 * 1024, 10, 11, 12, 13 }) { files["a" + i++ + ".attachment.bgsfile"] = new byte[size]; }
        return new Bundle("0007.bin", files);
    }

    private static IReadOnlyList<Check> Run(IEnumerable<AppEvent>? events = null, Bundle? bundle = null) =>
        FacadeAssertions.Run(Run2(events, bundle));

    private static RunEvidence Run2(IEnumerable<AppEvent>? events, Bundle? bundle) => Synth.Run(events ?? GoodEvents(), new[] { bundle ?? GoodBundle() });

    private static void OnlyFails(IReadOnlyList<Check> checks, string name)
    {
        var failed = checks.Failed();
        Assert.True(failed.Any(c => c.Name == name), "expected " + name + " to fail:\n" + checks.Describe());
        Assert.True(failed.All(c => c.Name == name), "only " + name + " should fail:\n" + checks.Describe());
    }

    private static List<AppEvent> Without(string step, int nth = 0)
    {
        var e = GoodEvents();
        e.RemoveAt(e.Select((x, i) => (x, i)).Where(t => t.x.Step == step).ElementAt(nth).i);
        return e;
    }

    [Fact] public void Good_evidence_passes() { var c = Run(); Assert.Empty(c.Failed()); Assert.True(c.Count >= 8); }

    [Fact] public void The_harness_evidence_post_in_the_bundle_fails()
    {
        var network = "{\"version\":2,\"events\":[{\"mechanism\":\"dotnet\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"before\",\"custom\":{\"headers\":{\"Authorization\":\"<redacted>\"}}},{\"mechanism\":\"URLConnection\",\"url\":\"http://127.0.0.1:8196/__event\",\"method\":\"POST\",\"type\":\"before\"}]}";
        OnlyFails(Run(bundle: GoodBundle(network: network)), "network.harness-not-captured");
    }

    [Fact] public void Launched_before_Launching_fails()
    {
        var e = GoodEvents();
        (e[3], e[5]) = (e[5], e[3]);
        OnlyFails(Run(e), "lifecycle.launch-order");
    }

    // docs/facade/p2-lifecycle.md: the status is seeded once from the native SDK, so before the first launch it is
    // NotLaunched (no seed, iOS) or Stopped (Android seed); the first change event starts from that same value.
    [Fact] public void Status_before_launch_not_in_the_documented_set_fails()
    {
        var e = GoodEvents();
        e[1] = Ev("status-before", "\"Launched\"");
        e[2] = Ev("status-changed", "\"Launched>Launching\"");
        OnlyFails(Run(e), "status.before-launch");
    }

    [Fact] public void Android_seed_Stopped_before_launch_is_accepted()
    {
        var e = GoodEvents();
        e[1] = Ev("status-before", "\"Stopped\"");
        e[2] = Ev("status-changed", "\"Stopped>Launching\"");
        Assert.Empty(Run(e).Failed());
    }

    [Fact] public void First_transition_must_start_from_the_status_seen_before_launch()
    {
        var e = GoodEvents();
        e[1] = Ev("status-before", "\"Stopped\"");
        OnlyFails(Run(e), "status.transitions");
    }

    [Fact] public void Missing_status_transition_fails() => OnlyFails(Run(Without("status-changed", 1)), "status.transitions");

    [Fact] public void Upload_events_out_of_order_fails()
    {
        var e = GoodEvents();
        (e[10], e[11]) = (e[11], e[10]);
        OnlyFails(Run(e), "lifecycle.upload-order");
    }

    [Fact] public void Missing_future_retry_fails()
    {
        var e = GoodEvents();
        e.RemoveAt(13);
        OnlyFails(Run(e), "lifecycle.upload-order");
    }

    [Fact] public void Oversized_attachment_accepted_fails()
    {
        var e = GoodEvents();
        e[9] = Ev("attach-results", "[true,true,true,true,true,true,false]");
        OnlyFails(Run(e), "attachments.limits");
    }

    [Fact] public void Sixth_attachment_accepted_fails()
    {
        var e = GoodEvents();
        e[9] = Ev("attach-results", "[true,false,true,true,true,true,true]");
        OnlyFails(Run(e), "attachments.limits");
    }

    [Fact] public void Secret_log_not_redacted_fails() =>
        OnlyFails(Run(bundle: GoodBundle("{\"message\":\"facade-keep " + Nonce + "\"},{\"message\":\"SECRET-LOG-console\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-console " + Nonce + "\"}")), "logs.filter-redacts-captured");

    [Fact] public void Api_secret_log_not_redacted_fails() =>
        OnlyFails(Run(bundle: GoodBundle("{\"message\":\"facade-keep " + Nonce + "\"},{\"message\":\"SECRET-LOG-api\"},{\"message\":\"[redacted]\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-console " + Nonce + "\"}")), "logs.filter-redacts-api");

    [Fact] public void Attachment_files_wrong_fails() => OnlyFails(Run(bundle: GoodBundle(attachments: new[] { 3 * 1024 * 1024, 10, 11, 12, 13, 14 })), "attachments.bundle");

    [Fact] public void Oversized_attachment_in_bundle_fails() => OnlyFails(Run(bundle: GoodBundle(attachments: new[] { 3 * 1024 * 1024 + 1, 10, 11, 12, 13 })), "attachments.bundle");

    [Fact] public void Network_request_captured_twice_fails() =>
        OnlyFails(Run(bundle: GoodBundle(network: "{\"events\":[{\"mechanism\":\"dotnet\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"before\",\"custom\":{\"headers\":{\"Authorization\":\"<redacted>\"}}},{\"mechanism\":\"URLConnection\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"before\",\"custom\":{\"headers\":{\"Authorization\":\"<redacted>\"}}}]}")), "network.dead-port-once");

    [Fact] public void Authorization_not_redacted_fails() =>
        OnlyFails(Run(bundle: GoodBundle(network: "{\"events\":[{\"mechanism\":\"dotnet\",\"url\":\"http://127.0.0.1:9/facade-dead-port\",\"type\":\"before\",\"custom\":{\"headers\":{\"Authorization\":\"Bearer x\"}}}]}")), "network.authorization-redacted");

    [Fact] public void Kept_log_missing_fails() =>
        OnlyFails(Run(bundle: GoodBundle("{\"message\":\"[redacted]\"},{\"message\":\"[redacted]\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-console " + Nonce + "\"}")), "logs.kept-once");

    [Fact] public void Trace_line_duplicated_fails() =>
        OnlyFails(Run(bundle: GoodBundle("{\"message\":\"facade-keep " + Nonce + "\"},{\"message\":\"[redacted]\"},{\"message\":\"[redacted]\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-trace " + Nonce + "\"},{\"message\":\"facade-console " + Nonce + "\"}")), "logs.trace-once");

    [Fact] public void Console_line_missing_fails() =>
        OnlyFails(Run(bundle: GoodBundle("{\"message\":\"facade-keep " + Nonce + "\"},{\"message\":\"[redacted]\"},{\"message\":\"[redacted]\"},{\"message\":\"facade-trace " + Nonce + "\"}")), "logs.console-once");

    [Fact] public void Blackout_flag_wrong_fails()
    {
        var e = GoodEvents();
        e[6] = Ev("blackout", "{\"during\":false,\"after\":false}");
        OnlyFails(Run(e), "blackout.state");
    }

    [Fact] public void Missing_blackout_lifecycle_fails() => OnlyFails(Run(Without("lifecycle", 3)), "lifecycle.blackout");

    [Fact] public void No_facade_bundle_fails()
    {
        var checks = FacadeAssertions.Run(Synth.Run(GoodEvents(), new Bundle[0]));
        Assert.Contains(checks.Failed(), c => c.Name == "bundle.facade-present");
    }
}
