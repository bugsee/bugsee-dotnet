namespace Bugsee.Playground.Core;

public enum DemoApiMode
{
    /// <summary>The bundled in-process mock: no network needed. The default.</summary>
    Offline,
    /// <summary>A neutral public echo service (httpbin.org style). Optional; never a Bugsee host.</summary>
    Online,
}

/// <summary>Where the Network demo calls go. One place for every demo URL, so a disappearing public service changes one file.</summary>
public sealed class DemoApi
{
    public const string OfflineHost = "demo.pg.example";
    public const string OnlineHost = "httpbin.org";
    public const string DnsFailureHost = "no-such-host.invalid";

    /// <summary>The instance the Capture and Perf tabs share, so one toggle switches both.</summary>
    public static DemoApi Shared => throw new NotImplementedException();

    public DemoApi(DemoApiMode mode = DemoApiMode.Offline) => Mode = mode;

    public DemoApiMode Mode { get; set; }

    public string Host => Mode == DemoApiMode.Offline ? OfflineHost : OnlineHost;

    public Uri Url(string path) => new($"https://{Host}/{path.TrimStart('/')}");

    /// <summary>A URL whose host never resolves.</summary>
    public static Uri DnsFailureUrl => new($"https://{DnsFailureHost}/");

    /// <summary>The handler to put under <c>Bugsee.GetHttpMessageHandler(inner)</c>: the mock when offline, the platform default when online.</summary>
    public HttpMessageHandler CreateInnerHandler() =>
        Mode == DemoApiMode.Offline ? new DemoMockHandler() : new HttpClientHandler();
}
