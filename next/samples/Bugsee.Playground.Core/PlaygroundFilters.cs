using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>The filter bodies behind the Capture tab's "filter on/off" buttons. Plain functions so they are unit tested without a device.</summary>
public static class PlaygroundFilters
{
    public const string SecretMarker = "SECRET";
    public const string RedactedText = "[redacted]";
    public const string RedactedHeaderValue = "***";

    /// <summary>A line containing SECRET is rewritten to "[redacted]" (same level); everything else passes.</summary>
    public static BugseeLogEvent? RedactSecret(BugseeLogEvent e) =>
        e.Text.Contains(SecretMarker, StringComparison.Ordinal) ? new BugseeLogEvent(RedactedText, e.Level) : e;

    /// <summary>Verbose lines are dropped (null); everything else passes.</summary>
    public static BugseeLogEvent? DropVerbose(BugseeLogEvent e) => e.Level == BugseeLogLevel.Verbose ? null : e;

    /// <summary>The Authorization header (any casing) is replaced by "***"; the event passes.</summary>
    public static BugseeNetworkEventInfo? RedactAuthorization(BugseeNetworkEventInfo e)
    {
        if (e.Headers == null)
        {
            return e;
        }
        foreach (var key in e.Headers.Keys.Where(k => string.Equals(k, "Authorization", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            e.Headers[key] = RedactedHeaderValue;
        }
        return e;
    }

    /// <summary>A URL containing "secret" (any casing) is dropped (null); everything else passes.</summary>
    public static BugseeNetworkEventInfo? DropSecretUrl(BugseeNetworkEventInfo e) =>
        e.Url != null && e.Url.Contains("secret", StringComparison.OrdinalIgnoreCase) ? null : e;
}
