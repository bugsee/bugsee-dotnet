using System;

namespace BugseePlugin.Internal.Options;

/// <summary>
/// Endpoint rules (workbook 9.2): pass <c>com.bugsee.option.$$ENDPOINT</c> WITHOUT the API version, on both platforms
/// (iOS's flat <c>endpoint</c> alias still works but is not used). Android's source comment on version-inclusive vs
/// exclusive handling is unconfirmed (needs a captured bundle), so a version segment is refused rather than guessed.
/// Error text never contains the endpoint (it may carry a host or a token-like path). Not public API; the facade will
/// hide it.
/// </summary>
internal static class EndpointOption
{
    /// <summary>Validates and normalises (trims one trailing slash); throws naming the rule only.</summary>
    public static string Normalize(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            throw new ArgumentException("Endpoint must not be empty.", nameof(endpoint));
        }
        var trimmed = endpoint.Trim();
        if (trimmed.IndexOf('?') >= 0 || trimmed.IndexOf('#') >= 0)
        {
            throw new ArgumentException("Endpoint must not carry a query, fragment or credentials.", nameof(endpoint));
        }
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Endpoint must be an absolute http or https URL.", nameof(endpoint));
        }
        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new ArgumentException("Endpoint must not carry a query, fragment or credentials.", nameof(endpoint));
        }
        foreach (var segment in uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (IsVersionSegment(segment))
            {
                throw new ArgumentException("Endpoint must not include the API version.", nameof(endpoint));
            }
        }
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    /// <summary>"v1", "v2", "v10"... (a path segment that is a version marker).</summary>
    private static bool IsVersionSegment(string segment)
    {
        if (segment.Length < 2 || (segment[0] != 'v' && segment[0] != 'V'))
        {
            return false;
        }
        for (var i = 1; i < segment.Length; i++)
        {
            if (!char.IsDigit(segment[i])) return false;
        }
        return true;
    }
}
