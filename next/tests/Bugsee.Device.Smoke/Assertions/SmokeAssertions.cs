using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Evidence;

namespace BugseePlugin.Device.Smoke.Assertions;

/// <summary>What the "smoke" scenario must have produced (facade plan 5.5, items 1 to 6 and 9 as far as the Android emulator shows them).</summary>
/// <summary>Which platform's evidence rules apply (the iOS SDK differs legitimately in a few documented places).</summary>
public enum DevicePlatform { Android, Ios }

public static class SmokeAssertions
{
    private static readonly string[] Steps = { "event", "trace", "log", "breadcrumb", "attribute", "handled-exception", "report-created", "report-uploaded" };
    /// <summary>The iOS SDK records the endpoint override in request.json (sdk.options); Android does not. Loopback only in these runs.</summary>
    private const string IosEndpointOption = "com.bugsee.option.$$ENDPOINT";
    private static readonly string[] LoopbackHosts = { "127.0.0.1", "localhost", "10.0.2.2", "[::1]" };

    public static IReadOnlyList<Check> Run(RunEvidence run, string expectedNativeVersion, DevicePlatform platform = DevicePlatform.Android)
    {
        var checks = new List<Check>();
        var nonce = run.Nonce ?? "";

        // 1. experiment first: did it launch, on the native SDK we pinned
        var launch = run.Step("launch-result")?.Value;
        checks.Add(Check.Of("experiment.launch-result", launch is { ValueKind: JsonValueKind.String } l && l.GetString() == "Launched", "launch-result=" + launch));
        checks.Add(Check.Of("experiment.launched", run.StepIsTrue("launched"), "WaitUntilLaunchedAsync -> " + run.Step("launched")?.Value));
        var native = run.Step("version")?.Value is { ValueKind: JsonValueKind.Object } v && v.TryGetProperty("native", out var n) ? n.GetString() : null;
        checks.Add(Check.Of("experiment.native-version", native == expectedNativeVersion, "native=" + native + " expected=" + expectedNativeVersion));
        foreach (var s in Steps)
        {
            checks.Add(Check.Of("steps." + s, run.StepIsTrue(s), s + " -> " + run.Step(s)?.Value));
        }

        // network
        checks.Add(Check.Of("network.session-posted", run.Requests.Any(r => r.Method == "POST" && r.Path.EndsWith("/v2/sessions", StringComparison.Ordinal)), "POST /v2/sessions seen"));
        checks.Add(Check.Of("network.issue-posted", run.Requests.Any(r => r.Method == "POST" && r.Path.EndsWith("/v2/issues", StringComparison.Ordinal)), "POST /v2/issues seen"));
        var foreign = run.Requests.Where(r => r.Host != null && !LoopbackHosts.Contains(r.Host.Split(':')[0])).Select(r => r.Host).Distinct().ToList();
        checks.Add(Check.Of("network.only-loopback", foreign.Count == 0, foreign.Count == 0 ? run.Requests.Count + " requests, all loopback" : "non-loopback: " + string.Join(",", foreign)));

        // 3-5. report content: the "bug" bundle the sample created and uploaded
        var bug = run.Bundles.FirstOrDefault(b => b.RequestType == "bug" && Str(b.Request, "summary") == "smoke-" + nonce);
        checks.Add(Check.Of("bundle.bug-present", bug != null, bug != null ? bug.File : "no bundle of type bug with summary smoke-" + nonce + " among " + run.Bundles.Count));
        if (bug != null)
        {
            var labels = bug.Request is { } rq && rq.TryGetProperty("labels", out var lb) && lb.ValueKind == JsonValueKind.Array ? lb.EnumerateArray().Select(x => x.GetString()).ToList() : new List<string?>();
            checks.Add(Check.Of("bundle.labels", labels.Contains("smoke") && labels.Contains("dotnet-sample"), "labels=" + string.Join(",", labels)));
            var email = Str(bug.Request, "email");
            checks.Add(Check.Of("bundle.user-identifier", email == "smoke-user-" + nonce, "email=" + email));
            var attr = bug.Manifest is { } m && m.TryGetProperty("attrs", out var a) && a.TryGetProperty("smoke-attr", out var av) ? av.GetString() : null;
            checks.Add(Check.Of("bundle.attribute", attr == nonce, "attrs[smoke-attr]=" + attr));
            var sdk = Path(bug.Request, "environment", "sdk");
            var wrapper = Path(sdk, "wrapper");
            checks.Add(Check.Of("bundle.wrapper-type", Str(wrapper, "type") == "dotnet", "sdk.wrapper=" + wrapper));
            var dollar = Path(sdk, "options") is { ValueKind: JsonValueKind.Object } opts ? opts.EnumerateObject().Select(p => p.Name).Where(k => k.Contains("$$") && !(platform == DevicePlatform.Ios && k == IosEndpointOption)).ToList() : new List<string>();
            checks.Add(Check.Of("bundle.no-dollar-option-keys", dollar.Count == 0, dollar.Count == 0 ? "no $$ keys in sdk.options" : "leaked: " + string.Join(",", dollar)));

            var userEvents = Events(bug, ".events.user.json").Where(e => Str(e, "name") == "smoke-event" && Str(Path(e, "params"), "nonce") == nonce).Count();
            checks.Add(Check.Of("bundle.event-once", userEvents == 1, "smoke-event entries: " + userEvents));
            // The SDK re-emits the last value of a trace when it assembles a report (seen: 3 entries for 1 call), so assert presence and value, not a count of one.
            var traces = Events(bug, ".traces.user.json").Where(e => Str(e, "name") == "smoke-trace").ToList();
            checks.Add(Check.Of("bundle.trace", traces.Count >= 1 && traces.All(t => t.TryGetProperty("value", out var tv) && tv.ValueKind == JsonValueKind.Number && tv.GetInt32() == 42), "smoke-trace entries: " + traces.Count));
            var logs = Events(bug, ".log.json").Count(e => Str(e, "message") == "smoke-log " + nonce);
            checks.Add(Check.Of("bundle.log-once", logs == 1, "smoke-log entries: " + logs));
            var crumbs = Events(bug, ".breadcrumbs.json").Count(e => Str(e, "message") == "smoke-breadcrumb " + nonce);
            checks.Add(Check.Of("bundle.breadcrumb-once", crumbs == 1, "smoke-breadcrumb entries: " + crumbs));
        }

        // 9. handled exception: one error report whose carrier is DotnetManagedException with managed frames
        var error = run.Bundles.FirstOrDefault(b => b.RequestType == "error");
        // iOS: the simulator does not file logged exceptions (SDK log: "logged exceptions are not filed on the simulator or Mac Catalyst"), so no carrier to assert.
        if (platform == DevicePlatform.Android) { checks.Add(CarrierCheck(error, nonce)); }
        return checks;
    }

    private static Check CarrierCheck(Bundle? error, string nonce)
    {
        const string name = "exception.handled-carrier";
        var crash = error?.Crash;
        if (crash is not { } c) { return Check.Of(name, false, "no error bundle with crash.json"); }
        var handled = c.TryGetProperty("handled", out var h) && h.ValueKind == JsonValueKind.True;
        var ex = Path(c, "exception");
        var carrier = Str(ex, "name");
        var reason = Str(ex, "reason");
        JsonElement? payload = null;
        try { if (reason != null) { payload = JsonDocument.Parse(reason).RootElement.Clone(); } } catch (JsonException) { }
        var type = Str(payload, "name");
        var frames = payload is { } p && p.TryGetProperty("frames", out var f) && f.ValueKind == JsonValueKind.Array ? f.GetArrayLength() : 0;
        var ok = handled && carrier != null && carrier.EndsWith("DotnetManagedException", StringComparison.Ordinal) && type == "System.InvalidOperationException" && (Str(payload, "reason") ?? "").Contains(nonce) && frames >= 1;
        return Check.Of(name, ok, "handled=" + handled + " carrier=" + carrier + " type=" + type + " frames=" + frames);
    }

    internal static string? Str(JsonElement? e, string prop) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal static JsonElement? Path(JsonElement? e, params string[] props)
    {
        var cur = e;
        foreach (var p in props)
        {
            if (cur is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(p, out var next)) { cur = next; } else { return null; }
        }
        return cur;
    }

    /// <summary>The "events" array of the bundle's JSON entry whose name ends with the suffix (".log.json" does not match ".log.internal.json").</summary>
    internal static IEnumerable<JsonElement> Events(Bundle b, string suffix) =>
        b.JsonBySuffix(suffix) is { } j && j.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Array ? ev.EnumerateArray().ToList() : new List<JsonElement>();
}
