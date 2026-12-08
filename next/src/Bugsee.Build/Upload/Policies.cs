using System;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

internal enum ToolExit
{
    Ok = 0,
    Usage = 1,
    /// <summary>The run was refused before any upload: bad endpoint, guard, missing contract, bad credentials setup.</summary>
    Refused = 2,
    NothingFound = 3,
    /// <summary>At least one upload failed for a reason that is neither auth nor retryable.</summary>
    PartialFailure = 4,
    AuthRejected = 5,
    TransientExhausted = 6,
    /// <summary>A file was too large, unreadable or not what it claimed.</summary>
    FileProblem = 7,
    TimedOut = 8,
}

/// <summary>Result of the endpoint check: either a validated URI or a refusal with a safe message.</summary>
internal sealed record EndpointCheck(Uri? Endpoint, string? Refusal);

internal static class EndpointPolicy
{
    private static readonly Regex VersionSegment = new(@"^v\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// The endpoint is the host (and optional proxy prefix) WITHOUT the API version: the upload CLI adds the version
    /// path itself (workbook 9.2, 16.11). Credentials, queries and fragments in the URL are refused: a URL is logged
    /// by proxies and by MSBuild, a header is not. Plain http is accepted only for a dead endpoint (below).
    /// </summary>
    public static EndpointCheck Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri))
        {
            return new EndpointCheck(null, "The endpoint is missing or is not an absolute http(s) URL.");
        }
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return new EndpointCheck(null, "The endpoint must be an http(s) URL.");
        }
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return new EndpointCheck(null, "The endpoint must not carry credentials; the token is sent separately.");
        }
        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return new EndpointCheck(null, "The endpoint must not carry a query or a fragment.");
        }
        var last = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        if (last != null && VersionSegment.IsMatch(last))
        {
            return new EndpointCheck(null, "The endpoint must not end in an API version segment; the upload adds it itself.");
        }
        if (uri.Scheme == Uri.UriSchemeHttp && !IsDead(uri))
        {
            return new EndpointCheck(null, "A token is only sent over https (plain http is allowed for a loopback or .invalid endpoint).");
        }
        return new EndpointCheck(uri, null);
    }

    /// <summary>A "dead" endpoint: loopback, localhost or the reserved .invalid TLD. Safe for placeholder tokens and tests (10.6).</summary>
    public static bool IsDead(Uri uri)
    {
        var host = uri.Host;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) || host.Equals("invalid", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip);
    }

    public static bool IsDead(string? endpoint) =>
        endpoint != null && Uri.TryCreate(endpoint, UriKind.Absolute, out var u) && IsDead(u);
}

internal enum TokenState
{
    Missing,
    Placeholder,
    Present,
}

internal static class TokenPolicy
{
    private static readonly string[] PlaceholderMarkers =
    {
        "placeholder", "changeme", "change-me", "change_me", "your_", "your-", "yourtoken", "<", ">", "${", "$(", "{{",
        "xxxx", "todo", "dummy", "not-real", "notreal", "example", "test-token", "fake",
    };

    /// <summary>
    /// Missing, an obvious placeholder, or present. A placeholder is never sent to a live endpoint (workbook 10.6, 16.9):
    /// the real endpoint only ever rejects it and an SDK may remember the rejection.
    /// </summary>
    public static TokenState Classify(Secret token)
    {
        if (token.IsMissing)
        {
            return TokenState.Missing;
        }
        var lower = token.Reveal().ToLowerInvariant();
        if (PlaceholderMarkers.Any(m => lower.Contains(m, StringComparison.Ordinal)) || lower.Distinct().Count() <= 2)
        {
            return TokenState.Placeholder;
        }
        return TokenState.Present;
    }
}
