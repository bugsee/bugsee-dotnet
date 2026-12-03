using System;
using System.Collections.Generic;
using System.Linq;

namespace SampleApp;

/// <summary>What the harness asked for: parsed from iOS launch arguments (--scenario smoke --endpoint http://127.0.0.1:8196) or Android intent extras.</summary>
public sealed class LaunchConfig
{
    /// <summary>The all-zero placeholder token: the sample never holds a real one.</summary>
    public const string PlaceholderToken = "00000000-0000-0000-0000-000000000000";

    public string? Scenario { get; private set; }
    public string Endpoint { get; private set; } = "http://127.0.0.1:8196";
    public string Nonce { get; private set; } = Guid.NewGuid().ToString("N").Substring(0, 12);
    /// <summary>True when a non-loopback, non-private-LAN --endpoint was given and ignored (the sample never talks to anything but loopback).</summary>
    public bool EndpointRejected { get; private set; }
    public string Signal { get; private set; } = "segv";
    public string CrashSignals { get; private set; } = "all";

    /// <summary>True for a URL under the harness endpoint (the mock ingest). The app's own evidence posts must not appear in what Bugsee captures.</summary>
    public bool IsHarnessUrl(string? url)
    {
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var u) || !Uri.TryCreate(Endpoint, UriKind.Absolute, out var e))
        {
            return false;
        }
        return u.Scheme == e.Scheme && string.Equals(u.Host, e.Host, StringComparison.OrdinalIgnoreCase) && u.Port == e.Port;
    }

    public static LaunchConfig Current { get; set; } = new LaunchConfig();

    public static LaunchConfig FromPairs(IEnumerable<KeyValuePair<string, string?>> pairs)
    {
        var c = new LaunchConfig();
        foreach (var kv in pairs)
        {
            if (string.IsNullOrEmpty(kv.Value))
            {
                continue;
            }
            switch (kv.Key.TrimStart('-'))
            {
                case "scenario": c.Scenario = kv.Value; break;
                case "endpoint":
                    if (IsLoopback(kv.Value!)) { c.Endpoint = kv.Value!; } else { c.EndpointRejected = true; }
                    break;
                case "nonce": c.Nonce = kv.Value!; break;
                case "signal": c.Signal = kv.Value!; break;
                case "crash-signals": c.CrashSignals = kv.Value!; break;
            }
        }
        return c;
    }

    private static bool IsLoopback(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttp && (u.Host is "127.0.0.1" or "localhost" or "[::1]" or "10.0.2.2" || IsPrivateLanIPv4(u.Host));

    /// <summary>A literal RFC1918 IPv4 (the physical iPhone reaches the mock on the Mac's LAN address, which the harness binds for the run only).</summary>
    private static bool IsPrivateLanIPv4(string host)
    {
        if (!System.Net.IPAddress.TryParse(host, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) { return false; }
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }

    /// <summary>iOS: the runtime drops launch arguments, so the harness passes BUGSEE_SCENARIO, BUGSEE_ENDPOINT, ... (simctl: SIMCTL_CHILD_ prefix).</summary>
    public static LaunchConfig FromEnvironment() => FromPairs(new[] { "scenario", "endpoint", "nonce", "signal", "crash-signals" }
        .Select(k => new KeyValuePair<string, string?>(k, Environment.GetEnvironmentVariable("BUGSEE_" + k.ToUpperInvariant().Replace('-', '_')))));

    public static LaunchConfig FromArgs(string[] args)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                pairs.Add(new KeyValuePair<string, string?>(args[i], args[i + 1]));
            }
        }
        return FromPairs(pairs);
    }
}
