using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Evidence;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>Builds evidence in memory in the shape the real Android runs produced (see docs/facade/verification.md).</summary>
internal static class Synth
{
    public const string Nonce = "n0nce123";
    public const string Native = "7.7.0";

    public static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();
    public static byte[] B(string json) => Encoding.UTF8.GetBytes(json);

    public static AppEvent Ev(string step, string valueJson = "true") => new AppEvent(step, J(valueJson));

    public static List<AppEvent> GoodSmokeEvents(string native = Native, string launch = "\"Launched\"", string launched = "true") => new()
    {
        Ev("start", "null"),
        Ev("launch-result", launch),
        Ev("launched", launched),
        Ev("version", "{\"wrapper\":\"1.0.0\",\"native\":\"" + native + "\",\"supported\":true}"),
        Ev("event"), Ev("trace"), Ev("log"), Ev("breadcrumb"), Ev("attribute"), Ev("handled-exception"), Ev("report-created"), Ev("report-uploaded"), Ev("done", "null"),
    };

    public static Bundle BugBundle(string summary = "smoke-" + Nonce, string wrapperType = "dotnet", string extraOption = "", string logMessage = "smoke-log " + Nonce,
        int traceCount = 3, string attrValue = Nonce, string email = "smoke-user-" + Nonce, string labels = "[\"smoke\",\"dotnet-sample\"]", string crumb = "smoke-breadcrumb " + Nonce)
    {
        var request = "{\"type\":\"bug\",\"summary\":\"" + summary + "\",\"labels\":" + labels + ",\"email\":\"" + email + "\",\"environment\":{\"sdk\":{\"version\":\"7.7.0\",\"wrapper\":{\"type\":\"" + wrapperType + "\",\"version\":\"1.0.0\"},\"options\":{\"com:bugsee:option:detect:crash\":true" + extraOption + "}}}}";
        var traces = string.Join(",", Enumerable.Range(0, traceCount).Select(i => "{\"timestamp\":" + i + ",\"name\":\"smoke-trace\",\"value\":42}"));
        return new Bundle("0005.bin", new Dictionary<string, byte[]>
        {
            ["request.json"] = B(request),
            ["manifest.json"] = B("{\"version\":1,\"attrs\":{\"smoke-attr\":\"" + attrValue + "\"}}"),
            ["a.events.user.json"] = B("{\"version\":2,\"events\":[{\"name\":\"smoke-event\",\"params\":{\"nonce\":\"" + Nonce + "\"}}]}"),
            ["b.traces.user.json"] = B("{\"version\":2,\"events\":[" + traces + "]}"),
            ["c.log.json"] = B("{\"version\":2,\"events\":[{\"message\":\"" + logMessage + "\"},{\"message\":\"other\"}]}"),
            ["c2.log.internal.json"] = B("{\"version\":2,\"events\":[{\"message\":\"smoke-log-should-not-count " + Nonce + "\"}]}"),
            ["d.breadcrumbs.json"] = B("{\"version\":2,\"events\":[{\"type\":\"manual\",\"message\":\"" + crumb + "\"}]}"),
            ["e.network.json"] = B("{\"version\":2,\"events\":[]}"),
        });
    }

    public static Bundle ErrorBundle(string reasonJson = null!, string name = "com.bugsee.library.DotnetManagedException", bool handled = true)
    {
        reasonJson ??= "{\\\"schema\\\":1,\\\"name\\\":\\\"System.InvalidOperationException\\\",\\\"reason\\\":\\\"smoke handled exception " + Nonce + "\\\",\\\"frames\\\":[{\\\"trace\\\":\\\"SampleApp.Scenarios.Smoke ()\\\",\\\"method_token\\\":1}]}";
        return new Bundle("0003.bin", new Dictionary<string, byte[]>
        {
            ["request.json"] = B("{\"type\":\"error\",\"summary\":null}"),
            ["crash.json"] = B("{\"handled\":" + (handled ? "true" : "false") + ",\"ndkCrash\":false,\"exception\":{\"name\":\"" + name + "\",\"reason\":\"" + reasonJson + "\"}}"),
        });
    }

    public static RecordedRequest Req(int seq, string method, string path, string host = "127.0.0.1:8196") => new RecordedRequest(seq, method, path, host, 10, null);

    public static RunEvidence GoodSmoke(Bundle? bug = null, Bundle? error = null, IEnumerable<AppEvent>? events = null, IEnumerable<RecordedRequest>? requests = null) =>
        new RunEvidence(events?.ToList() ?? GoodSmokeEvents(),
            requests?.ToList() ?? new List<RecordedRequest> { Req(1, "POST", "/v2/sessions"), Req(2, "POST", "/v2/issues"), Req(3, "PUT", "/upload/1"), Req(4, "POST", "/v2/issues"), Req(5, "PUT", "/upload/2") },
            new List<Bundle> { error ?? ErrorBundle(), bug ?? BugBundle() }, new List<JsonElement> { J("{\"type\":\"error\"}"), J("{\"type\":\"bug\"}") }, true) { Nonce = Nonce };

    public static Bundle CrashBundle(string signal = "SIGSEGV", bool handled = false, bool ndk = true) =>
        new Bundle("0003.bin", new Dictionary<string, byte[]>
        {
            ["request.json"] = B("{\"type\":\"crash\",\"summary\":\"Native crash\"}"),
            ["crash.json"] = B("{\"handled\":" + (handled ? "true" : "false") + ",\"ndkCrash\":" + (ndk ? "true" : "false") + ",\"signal\":{\"name\":\"" + signal + "\",\"number\":11}}"),
        });

    public static RunEvidence Run(IEnumerable<AppEvent>? events = null, IEnumerable<Bundle>? bundles = null, IEnumerable<string>? issueTypes = null, bool alive = true) =>
        new RunEvidence(events?.ToList() ?? new List<AppEvent>(), new List<RecordedRequest>(), bundles?.ToList() ?? new List<Bundle>(),
            (issueTypes ?? Enumerable.Empty<string>()).Select(t => J("{\"type\":\"" + t + "\"}")).ToList(), alive) { Nonce = Nonce };

    public static Bundle ViewBundle(string viewtreeJson) =>
        new Bundle("0001.bin", new Dictionary<string, byte[]> { ["request.json"] = B("{\"type\":\"bug\"}"), ["x.viewtree.json"] = B(viewtreeJson), ["y.screenshot.bgsfile"] = new byte[] { 1, 2, 3 } });

    public const string GoodTree =
        "{\"version\":3,\"events\":[{\"native\":\"{\\\"class_name\\\":\\\"TOPITEM\\\"}\",\"managed\":\"{\\\"class_name\\\":\\\"SampleApp.App\\\",\\\"options\\\":{\\\"kind\\\":\\\"root\\\",\\\"framework\\\":\\\"maui\\\"},\\\"subitems\\\":[{\\\"class_name\\\":\\\"Microsoft.Maui.Controls.Entry\\\",\\\"options\\\":{\\\"secure\\\":true}},{\\\"class_name\\\":\\\"Microsoft.Maui.Controls.Label\\\",\\\"options\\\":{\\\"automation_id\\\":\\\"status\\\"}}]}\"}]}";
}
