using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>The filter bodies behind the Capture tab's "filter on/off" buttons. Plain functions so they are unit tested without a device.</summary>
public static class PlaygroundFilters
{
    public const string SecretMarker = "SECRET";
    public const string RedactedText = "[redacted]";
    public const string RedactedHeaderValue = "***";

    /// <summary>A line containing SECRET is rewritten to "[redacted]" (same level); everything else passes.</summary>
    public static BugseeLogEvent? RedactSecret(BugseeLogEvent e) => throw new NotImplementedException();

    /// <summary>Verbose lines are dropped (null); everything else passes.</summary>
    public static BugseeLogEvent? DropVerbose(BugseeLogEvent e) => throw new NotImplementedException();

    /// <summary>The Authorization header (any casing) is replaced by "***"; the event passes.</summary>
    public static BugseeNetworkEventInfo? RedactAuthorization(BugseeNetworkEventInfo e) => throw new NotImplementedException();

    /// <summary>A URL containing "secret" (any casing) is dropped (null); everything else passes.</summary>
    public static BugseeNetworkEventInfo? DropSecretUrl(BugseeNetworkEventInfo e) => throw new NotImplementedException();
}
