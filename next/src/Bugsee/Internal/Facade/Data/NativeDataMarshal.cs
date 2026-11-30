using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Data
{
    internal enum NotifyShape
    {
        Title,
        Body,
        Severity,
        Fields,
        Urgent,
    }

    internal enum NativeNumberKind
    {
        Unknown,
        Boolean,
        Integer,
        Floating,
    }

    internal readonly struct NotifyCall
    {
        public NotifyCall(NotifyShape shape, string title, string? body, int severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
        {
            Shape = shape;
            Title = title;
            Body = body;
            Severity = severity;
            Fields = fields;
            Urgent = urgent;
        }

        public NotifyShape Shape { get; }

        public string Title { get; }

        public string? Body { get; }

        public int Severity { get; }

        public IReadOnlyDictionary<string, string>? Fields { get; }

        public bool Urgent { get; }
    }

    /// <summary>
    /// Phase (b): what the Android and iOS data seams hand to native, decided here so that the platform files only convert
    /// (design rules 7 and 8): numbers are normalised to long or double, a notify call picks its overload, levels cross by
    /// name (Android) or by the channel table's value (iOS).
    /// </summary>
    internal static class NativeDataMarshal
    {
        /// <summary>
        /// The severity sent when the app gave none but a longer overload is needed (fields or urgent). Neither SDK documents a
        /// default for the shorter overloads, so Medium (2) is an assumption listed as unverified in docs/facade/p3-data.md.
        /// </summary>
        public const int DefaultNotifySeverity = 2;

        /// <summary>
        /// The <c>type</c> field of a breadcrumb the app added. The seam carries none, so every customer breadcrumb is "manual"
        /// (an assumption about the SDK's own vocabulary, listed as unverified in docs/facade/p3-data.md).
        /// </summary>
        public const string CustomerBreadcrumbType = "manual";

        /// <summary>
        /// How to read an <c>NSNumber</c> back, from its <c>objCType</c> code (an NSNumber made from a bool reports "c" or "B"):
        /// booleans first, then integers, then floating point; anything else is unknown.
        /// </summary>
        public static NativeNumberKind NumberKindForObjCType(string? code)
        {
            switch (code)
            {
                case "c":
                case "B":
                    return NativeNumberKind.Boolean;
                case "s":
                case "i":
                case "l":
                case "q":
                case "S":
                case "I":
                case "L":
                case "Q":
                    return NativeNumberKind.Integer;
                case "f":
                case "d":
                    return NativeNumberKind.Floating;
                default:
                    return NativeNumberKind.Unknown;
            }
        }

        /// <summary>A validated leaf or container as string, bool, long, double, a dictionary or a list; anything else becomes null.</summary>
        public static object? Normalize(object? value)
        {
            switch (value)
            {
                case null:
                    return null;
                case string _:
                case bool _:
                    return value;
                case sbyte i: return (long)i;
                case byte i: return (long)i;
                case short i: return (long)i;
                case ushort i: return (long)i;
                case int i: return (long)i;
                case uint i: return (long)i;
                case long i: return i;
                case ulong i: return i <= long.MaxValue ? (object)(long)i : (double)i;
                case float f: return (double)f;
                case double d: return d;
                case decimal m: return (double)m;
                case IEnumerable<KeyValuePair<string, object?>> members:
                    return NormalizeMembers(members);
                case System.Collections.IEnumerable items:
                {
                    var list = new List<object?>();
                    foreach (var item in items)
                    {
                        list.Add(Normalize(item));
                    }
                    return list;
                }
                default:
                    return null;
            }
        }

        public static IReadOnlyDictionary<string, object?>? NormalizeTree(IReadOnlyDictionary<string, object?>? tree) =>
            tree == null ? null : NormalizeMembers(tree);

        /// <summary>The shortest overload that carries every given argument; urgent and fields need the severity, which then defaults.</summary>
        public static NotifyCall PlanNotify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
        {
            var value = severity.HasValue ? (int)severity.Value : DefaultNotifySeverity;
            NotifyShape shape;
            if (urgent)
            {
                shape = NotifyShape.Urgent;
            }
            else if (fields != null)
            {
                shape = NotifyShape.Fields;
            }
            else if (severity.HasValue)
            {
                shape = NotifyShape.Severity;
            }
            else if (body != null)
            {
                shape = NotifyShape.Body;
            }
            else
            {
                shape = NotifyShape.Title;
            }
            return new NotifyCall(shape, title, body, value, fields, urgent);
        }

        public static string? AndroidSeverityName(int value) =>
            BugseePlugin.Internal.Reports.NativeEnumTable.MemberName(
                BugseePlugin.Internal.Safety.NativePlatform.Android,
                BugseePlugin.Internal.Reports.NativeEnumTable.AndroidSeverityEnum,
                value);

        public static string? AndroidLogLevelName(BugseeLogLevel level) => level switch
        {
            BugseeLogLevel.Error => "Error",
            BugseeLogLevel.Warning => "Warning",
            BugseeLogLevel.Info => "Info",
            BugseeLogLevel.Debug => "Debug",
            BugseeLogLevel.Verbose => "Verbose",
            _ => null,
        };

        public static int? IosLogLevelValue(BugseeLogLevel level) => level switch
        {
            BugseeLogLevel.Error => 1,
            BugseeLogLevel.Warning => 2,
            BugseeLogLevel.Info => 3,
            BugseeLogLevel.Debug => 4,
            BugseeLogLevel.Verbose => 5,
            _ => null,
        };

        public static string? AndroidBreadcrumbLevel(string? name) =>
            BugseePlugin.Internal.Adapters.Droid.AndroidNativeNames.BreadcrumbLevel(name);

        public static int? IosBreadcrumbLevel(string? name) =>
            BugseePlugin.Internal.Channel.BreadcrumbLevelTable.TryToNative(BugseePlugin.Internal.Channel.ChannelPlatform.Ios, name, out var native)
                ? native
                : (int?)null;

        private static Dictionary<string, object?> NormalizeMembers(IEnumerable<KeyValuePair<string, object?>> members)
        {
            var copy = new Dictionary<string, object?>(System.StringComparer.Ordinal);
            foreach (var member in members)
            {
                copy[member.Key] = Normalize(member.Value);
            }
            return copy;
        }
    }
}
