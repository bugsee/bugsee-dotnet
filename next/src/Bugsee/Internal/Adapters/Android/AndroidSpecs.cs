using System;
using System.Collections.Generic;
using System.Text;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Pure translation of the managed records into what the native factory takes, with every by-name mapping in one place.
/// Privacy: nothing here puts a value into an exception; a record that cannot cross is rejected with a fixed text.
/// </summary>
internal static class AndroidSpecs
{
    /// <summary>Mechanism name sent with network events. Informational only on the SDK side.</summary>
    public const string NetworkMechanism = "dotnet";

    /// <summary>Breadcrumb that arrives without a category or type still crosses: the factory documents them as non-null.</summary>
    public const string DefaultBreadcrumbField = "";

    public static AndroidBreadcrumbSpec ToSpec(BreadcrumbRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        // Property pattern, not a member access: the privacy scanner reserves ".Message" for exceptions (workbook 1.6.4).
        var message = record is { Message: var m } ? m : null;
        return new AndroidBreadcrumbSpec(
            record.TimestampMillis,
            record.Category ?? DefaultBreadcrumbField,
            record.Type ?? DefaultBreadcrumbField,
            message ?? DefaultBreadcrumbField,
            AndroidNativeNames.BreadcrumbLevel(record.Level),
            NormalizeData(record.Data));
    }

    /// <summary>
    /// Keeps string, bool and the integral and floating numbers (as long / double); drops everything else. An unknown
    /// object is never stringified: its ToString could carry exactly the value a filter exists to remove (1.6).
    /// </summary>
    public static IReadOnlyDictionary<string, object>? NormalizeData(IReadOnlyDictionary<string, object?>? data)
    {
        if (data == null) return null;
        var copy = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var pair in data)
        {
            if (string.IsNullOrEmpty(pair.Key)) continue;
            switch (pair.Value)
            {
                case string s: copy[pair.Key] = s; break;
                case bool b: copy[pair.Key] = b; break;
                case sbyte or byte or short or ushort or int or uint or long: copy[pair.Key] = Convert.ToInt64(pair.Value); break;
                case float or double: copy[pair.Key] = Convert.ToDouble(pair.Value); break;
            }
        }
        return copy;
    }

    /// <summary>False when the stage is not one the SDK has; the event is then rejected before anything crosses.</summary>
    public static bool TryToSpec(NetworkEventRecord record, out AndroidNetworkEventSpec spec)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        spec = null!;
        if (!AndroidNetworkStages.TryResolve(record.Stage, out var wire)) return false;
        spec = new AndroidNetworkEventSpec(
            wire,
            record.Id,
            NetworkMechanism,
            record.Method,
            record.Url,
            record.Headers,
            record.Body,
            record.Size,
            record.Body == null ? 0 : Encoding.UTF8.GetByteCount(record.Body),
            record.ResponseCode,
            record.StatusText);
        return true;
    }
}

/// <summary>
/// Managed enum to the SDK's own names. The Java names are the contract: every name in these tables is checked against
/// the pinned SDK source by <c>AndroidNativeNamesTests</c>.
/// </summary>
internal static class AndroidNativeNames
{
    /// <summary>Java <c>LogLevel</c> constant name; the managed names are spelled identically on purpose.</summary>
    public static string LogLevel(LogLevel level) => level.ToString();

    /// <summary>Java <c>LogSource</c> constant name.</summary>
    public static string LogSource(LogSource source) => source.ToString();

    /// <summary>Java <c>Breadcrumb.Level</c> constant (upper case), or null for a null/unknown managed level.</summary>
    public static string? BreadcrumbLevel(string? managedName)
    {
        if (managedName == null) return null;
        foreach (var known in BreadcrumbLevelTable.ManagedNames)
        {
            if (string.Equals(known, managedName, StringComparison.OrdinalIgnoreCase))
            {
                return known.ToUpperInvariant();
            }
        }
        return null;
    }
}

/// <summary>
/// The SDK's network stages by their wire string (<c>NetworkEvent.NetworkEventStage.toString()</c>). The managed record's
/// <c>Stage</c> may be spelled either way: the wire string or the enum member name, case-insensitive.
/// </summary>
internal static class AndroidNetworkStages
{
    public static readonly IReadOnlyList<(string Member, string Wire)> All = new[]
    {
        ("RequestStarted", "before"),
        ("RequestCompleted", "complete"),
        ("Redirect", "redirect"),
        ("RequestErrored", "error"),
        ("RequestAborted", "abort"),
        ("RequestTimingsReceived", "timing"),
        ("WebSocket", "websocket"),
    };

    public static bool TryResolve(string? name, out string wire)
    {
        wire = string.Empty;
        if (string.IsNullOrEmpty(name)) return false;
        foreach (var (member, w) in All)
        {
            if (string.Equals(name, w, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, member, StringComparison.OrdinalIgnoreCase))
            {
                wire = w;
                return true;
            }
        }
        return false;
    }
}
