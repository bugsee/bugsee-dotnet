using System.Net.Http.Headers;
using System.Text;

namespace Bugsee.Playground.Core;

/// <summary>One Network button: its descriptor, how to build the request against a <see cref="DemoApi"/>, and an optional client timeout.</summary>
public sealed record NetworkScenario(ActionDescriptor Descriptor, Func<DemoApi, HttpRequestMessage> Build, TimeSpan? Timeout = null);

/// <summary>The HttpClient scenarios of the Capture tab. Every URL comes from <see cref="DemoApi"/>, so the offline mock and the optional public echo behave alike.</summary>
public static class NetworkScenarios
{
    private const string Json = "{\"item\":\"pg-widget\",\"qty\":2}";

    public static IReadOnlyList<NetworkScenario> All { get; } = new[]
    {
        New("get", "GET", "await http.GetAsync(api.Url(\"/get\"))",
            "A GET row in Network with request and response headers and the JSON response body.",
            api => new HttpRequestMessage(HttpMethod.Get, api.Url("/get"))),
        New("post-json", "POST JSON", "await http.PostAsync(api.Url(\"/post\"), new StringContent(json, Encoding.UTF8, \"application/json\"))",
            "A POST row with the JSON request body and the echoed response body.",
            api => Post(api, new StringContent(Json, Encoding.UTF8, "application/json"))),
        New("post-form", "POST form", "await http.PostAsync(api.Url(\"/post\"), new FormUrlEncodedContent(fields))",
            "A POST row with the form body (application/x-www-form-urlencoded).",
            api => Post(api, new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("user", "pg"), new KeyValuePair<string, string>("note", "hello") }))),
        New("post-binary", "POST binary", "await http.PostAsync(api.Url(\"/post\"), new ByteArrayContent(bytes) { octet-stream })",
            "A POST row whose request body is not recorded: NoBodyReason UnsupportedContentType.",
            api =>
            {
                var c = new ByteArrayContent(Enumerable.Range(0, 2048).Select(i => (byte)i).ToArray());
                c.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                return Post(api, c);
            }),
        New("post-large", "POST large (200 KB)", "await http.PostAsync(api.Url(\"/post\"), new StringContent(new string('x', 200_000), Encoding.UTF8, \"application/json\"))",
            "A POST row whose bodies are not recorded: NoBodyReason SizeTooLarge (over the 100 KB default).",
            api => Post(api, new StringContent("{\"blob\":\"" + new string('x', 200_000) + "\"}", Encoding.UTF8, "application/json"))),
        New("post-no-content-type", "POST without Content-Type", "content.Headers.ContentType = null; await http.PostAsync(api.Url(\"/post\"), content)",
            "A POST row whose request body is not recorded: NoBodyReason NoContentType.",
            api =>
            {
                var c = new ByteArrayContent(Encoding.UTF8.GetBytes("no content type"));
                c.Headers.ContentType = null;
                return Post(api, c);
            }),
        New("status-404", "GET returns 404", "await http.GetAsync(api.Url(\"/status/404\"))",
            "A row with response code 404.",
            api => new HttpRequestMessage(HttpMethod.Get, api.Url("/status/404"))),
        New("status-500", "GET returns 500", "await http.GetAsync(api.Url(\"/status/500\"))",
            "A row with response code 500.",
            api => new HttpRequestMessage(HttpMethod.Get, api.Url("/status/500"))),
        New("timeout", "GET times out (2 s)", "http.Timeout = TimeSpan.FromSeconds(2); await http.GetAsync(api.Url(\"/delay/10\"))",
            "A row that ends as Cancel after about 2 s; the log shows the TaskCanceledException.",
            api => new HttpRequestMessage(HttpMethod.Get, api.Url("/delay/10")), TimeSpan.FromSeconds(2)),
        New("dns-failure", "GET to a host that does not resolve", "await http.GetAsync(\"https://no-such-host.invalid/\")",
            "A row ending as Error whose short error is the exception class; no response code.",
            _ => new HttpRequestMessage(HttpMethod.Get, DemoApi.DnsFailureUrl)),
        New("get-authorization", "GET with an Authorization header", "request.Headers.Authorization = new(\"Bearer pg-demo-token\")",
            "The row's Authorization header is masked by the built-in redaction (and by the redact filter when it is on).",
            api =>
            {
                var r = new HttpRequestMessage(HttpMethod.Get, api.Url("/get"));
                r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "pg-demo-token");
                return r;
            }),
        New("get-secret-url", "GET a URL containing \"secret\"", "await http.GetAsync(api.Url(\"/get?secret=1\"))",
            "A GET row; absent from the report while the drop-URL filter is on.",
            api => new HttpRequestMessage(HttpMethod.Get, api.Url("/get?secret=1"))),
    };

    private static HttpRequestMessage Post(DemoApi api, HttpContent content) =>
        new(HttpMethod.Post, api.Url("/post")) { Content = content };

    private static NetworkScenario New(string id, string label, string call, string expect, Func<DemoApi, HttpRequestMessage> build, TimeSpan? timeout = null) =>
        new(new ActionDescriptor("capture.network." + id, label, call, expect), build, timeout);
}
