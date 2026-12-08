using System.Text.RegularExpressions;

namespace Bugsee.Playground.Core;

public enum EndpointError
{
    NotAbsoluteUrl,
    UnsupportedScheme,
    InsecureHttp,
    HasCredentials,
    HasQueryOrFragment,
    HasApiVersion,
}

public sealed class EndpointResult
{
    public bool Ok { get; init; }

    /// <summary>The normalised endpoint, or null for the Bugsee cloud (empty input) and for a failure.</summary>
    public string? Endpoint { get; init; }

    public EndpointError? Error { get; init; }
    public string? Message { get; init; }
}

/// <summary>Validates the optional Setup endpoint: https only (http for the development-machine hosts in CleartextHosts), no credentials, no API version.</summary>
public static class EndpointValidator
{
    private static readonly Regex VersionSegment = new(@"(^|/)v\d+(/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static EndpointResult Validate(string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return new EndpointResult { Ok = true };
        }
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            return Fail(EndpointError.NotAbsoluteUrl, "Enter a full URL such as https://bugsee.example.com, or leave it empty for Bugsee cloud.");
        }
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        {
            return Fail(EndpointError.UnsupportedScheme, "Only https is supported.");
        }
        if (HasUserInfo(text))
        {
            return Fail(EndpointError.HasCredentials, "The endpoint must not contain a user name or password.");
        }
        if (uri.Scheme == Uri.UriSchemeHttp && !IsCleartextHost(uri))
        {
            return Fail(EndpointError.InsecureHttp, "http is only allowed for a loopback address (localhost, 127.0.0.1, 10.0.2.2); use https.");
        }
        if (text.IndexOfAny(new[] { '?', '#' }) >= 0)
        {
            return Fail(EndpointError.HasQueryOrFragment, "The endpoint must not contain a query or a fragment.");
        }
        var path = uri.AbsolutePath.Trim('/');
        if (VersionSegment.IsMatch(path))
        {
            return Fail(EndpointError.HasApiVersion, "Give the endpoint without the API version (no /v2).");
        }
        var normalised = uri.GetLeftPart(UriPartial.Authority) + (path.Length == 0 ? string.Empty : "/" + path);
        return new EndpointResult { Ok = true, Endpoint = normalised };
    }

    // The authority is everything between "//" and the next "/", "?" or "#"; an "@" in it means user info (even an empty one).
    private static bool HasUserInfo(string text)
    {
        var start = text.IndexOf("//", StringComparison.Ordinal) + 2;
        var end = text.IndexOfAny(new[] { '/', '?', '#' }, start);
        return text.Substring(start, (end < 0 ? text.Length : end) - start).Contains('@');
    }

    /// <summary>
    /// The hosts that may use plain http. Must equal the &lt;domain&gt; entries of the Android network_security_config.xml
    /// (a test enforces it), otherwise Setup would accept an endpoint the platform then blocks. 10.0.2.2 is the Android
    /// emulator's alias of the host's loopback.
    /// </summary>
    public static IReadOnlyCollection<string> CleartextHosts { get; } = new[] { "localhost", "127.0.0.1", "10.0.2.2" };

    private static bool IsCleartextHost(Uri uri) => CleartextHosts.Contains(uri.Host);

    private static EndpointResult Fail(EndpointError error, string message) => new() { Ok = false, Error = error, Message = message };
}
