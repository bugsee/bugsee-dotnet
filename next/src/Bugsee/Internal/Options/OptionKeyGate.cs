using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Options;

/// <summary>Result of gating a launch option set for one platform.</summary>
internal sealed class GatedOptions
{
    internal GatedOptions(
        IReadOnlyDictionary<string, object?> accepted,
        IReadOnlyList<string> droppedForPlatform,
        IReadOnlyList<string> unknown)
    {
        Accepted = accepted;
        DroppedForPlatform = droppedForPlatform;
        Unknown = unknown;
    }

    /// <summary>Keys that may be forwarded to the native SDK.</summary>
    public IReadOnlyDictionary<string, object?> Accepted { get; }
    /// <summary>Known keys the platform does not accept (for example Android-only keys on iOS); NOT forwarded.</summary>
    public IReadOnlyList<string> DroppedForPlatform { get; }
    /// <summary>Keys this library does not know; NOT forwarded (an unknown key is silently ignored by iOS).</summary>
    public IReadOnlyList<string> Unknown { get; }
}

/// <summary>
/// The per-platform ACCEPTED-KEY gate (workbook 9.5, 9.6.3). iOS drops unknown option keys silently, so an Android-only
/// key forwarded to iOS fails without any signal; the gate removes them here, by the table in <see cref="OptionKeys"/>,
/// and reports what it removed (key names only, never values). Hidden keys are handled per 9.4 below.
/// Not public API; the facade will hide it.
/// </summary>
internal static class OptionKeyGate
{
    /// <summary>Gates a host option set for one platform. Does not mutate the input.</summary>
    /// <param name="platform">Target platform.</param>
    /// <param name="options">Host option set.</param>
    /// <param name="androidNdkPresent">
    /// Whether the bugsee-android-ndk artefact is present. Defaults to false (the safe answer: never claim acceptance of
    /// an NDK-only key that the SDK would silently drop). The facade passes the real value. Ignored on iOS.
    /// </param>
    public static GatedOptions Gate(
        NativePlatform platform,
        IEnumerable<KeyValuePair<string, object?>> options,
        bool androidNdkPresent = false)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        var accepted = new Dictionary<string, object?>(StringComparer.Ordinal);
        var dropped = new List<string>();
        var unknown = new List<string>();
        foreach (var kv in options)
        {
            var known = OptionKeys.Find(kv.Key);
            if (known == null)
            {
                unknown.Add(kv.Key);
            }
            else if (!known.IsAcceptedBy(platform)
                || (platform == NativePlatform.Android && known.AndroidModule == AndroidModule.Ndk && !androidNdkPresent))
            {
                dropped.Add(kv.Key);
            }
            else
            {
                accepted[kv.Key] = kv.Value;
            }
        }
        return new GatedOptions(accepted, dropped, unknown);
    }

    /// <summary>
    /// Workbook 9.4: hidden options (<c>$$ENDPOINT</c>, <c>$$WRAPPER</c>, <c>$$DEBUG</c>) must not appear in uploaded
    /// <c>sdk.options</c>. Android handles that itself (unverified); on iOS the SDK likely uploads them and
    /// <c>wrapper_info</c> too (sync report 9.4, source-read, no bundle checked). This returns the options WITHOUT the
    /// hidden keys, for any place the wrapper itself reports or echoes launch options (for example a copy shown to the
    /// customer or attached to a diagnostic), so the wrapper never makes the leak worse. It cannot stop the SDK
    /// uploading what it was handed.
    /// </summary>
    public static IReadOnlyDictionary<string, object?> WithoutHidden(IEnumerable<KeyValuePair<string, object?>> options)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var kv in options)
        {
            var known = OptionKeys.Find(kv.Key);
            if (known != null && known.Hidden)
            {
                continue;
            }
            result[kv.Key] = kv.Value;
        }
        return result;
    }
}
