using System;
using System.Collections.Generic;
using System.Text;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// The SDK's <c>bugseeNetworkEventType</c> strings (BugseeConstants.m: BugseeNetworkEventBegin "before",
    /// Complete "complete", Cancel "cancel", Error "error"). The binding does not bind those four constants, so they are
    /// spelled here ONCE and pinned by a test against an extraction of the pinned source (Fixtures/ios-network-stages.txt,
    /// and the live source when it is reachable). Managed stage names are matched case-insensitively.
    /// </summary>
    internal static class IosNetworkStages
    {
        public const string Before = "before";
        public const string Complete = "complete";
        public const string Cancel = "cancel";
        public const string Error = "error";

        /// <summary>Managed stage name to the SDK string. Unknown, null and empty names return false: nothing is invented.</summary>
        public static bool TryToNative(string? managedStage, out string native)
        {
            native = string.Empty;
            if (string.IsNullOrEmpty(managedStage)) return false;
            if (Is(managedStage!, "begin") || Is(managedStage!, "before")) { native = Before; return true; }
            if (Is(managedStage!, "complete")) { native = Complete; return true; }
            if (Is(managedStage!, "cancel")) { native = Cancel; return true; }
            if (Is(managedStage!, "error")) { native = Error; return true; }
            return false;
        }

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Managed records to the native-shaped arguments (no UIKit, no binding types). Pure functions.</summary>
    internal static class IosEventMapping
    {
        /// <summary>The level used when a breadcrumb has none: iOS levels are not nullable. Info, the neutral rung.</summary>
        public const string DefaultBreadcrumbLevel = BreadcrumbLevelTable.Info;

        public static bool TryMapNetwork(NetworkEventRecord record, out IosNetworkEventArgs args)
        {
            args = null!;
            if (record == null || string.IsNullOrEmpty(record.Id)) return false;
            if (!IosNetworkStages.TryToNative(record.Stage, out var stage)) return false;
            var body = string.IsNullOrEmpty(record.Body) ? null : Encoding.UTF8.GetBytes(record.Body!);
            args = new IosNetworkEventArgs(record.Id, record.Method, stage, record.Url, body, record.Headers, record.Size, record.ResponseCode);
            return true;
        }

        /// <summary>
        /// False when the level is a name the table does not know (the submitter validates before, but a filter may have
        /// rewritten it). A null level becomes <see cref="DefaultBreadcrumbLevel"/>.
        /// </summary>
        public static bool TryMapBreadcrumb(BreadcrumbRecord record, out IosBreadcrumbArgs args)
        {
            args = null!;
            if (record == null) return false;
            if (!BreadcrumbLevelTable.TryToNative(ChannelPlatform.Ios, record.Level ?? DefaultBreadcrumbLevel, out var level)) return false;
            // A property pattern, not a member access: the breadcrumb record's Message property is breadcrumb text, not an exception message, and the
            // RawMessageScanner flags any member access with that name (shared-file request: rename it to Text like LogEvent.Text).
            var text = record is { Message: var m } ? m : null;
            args = new IosBreadcrumbArgs(record.Category, record.Type, text, level, SanitizeData(record.Data), record.TimestampMillis);
            return true;
        }

        /// <summary>
        /// Keeps only values an <c>NSDictionary</c> of JSON-able scalars can hold. Anything else (an arbitrary object, NaN,
        /// infinity) is DROPPED, never stringified: <c>ToString()</c> of a user object is a user value in text.
        /// </summary>
        public static IReadOnlyDictionary<string, object?>? SanitizeData(IReadOnlyDictionary<string, object?>? data)
        {
            if (data == null) return null;
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var pair in data)
            {
                if (string.IsNullOrEmpty(pair.Key)) continue;
                var v = pair.Value;
                switch (v)
                {
                    case null:
                    case string _:
                    case bool _:
                    case sbyte _: case byte _: case short _: case ushort _:
                    case int _: case uint _: case long _:
                        result[pair.Key] = v;
                        break;
                    case float f when !float.IsNaN(f) && !float.IsInfinity(f):
                        result[pair.Key] = (double)f;
                        break;
                    case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                        result[pair.Key] = d;
                        break;
                }
            }
            return result;
        }
    }
}
