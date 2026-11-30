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

    internal static class NativeDataMarshal
    {
        public const int DefaultNotifySeverity = 2;

        public static object? Normalize(object? value) => null;

        public static IReadOnlyDictionary<string, object?>? NormalizeTree(IReadOnlyDictionary<string, object?>? tree) => null;

        public static NotifyCall PlanNotify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent) =>
            default;

        public static string? AndroidSeverityName(int value) => null;

        public static string? AndroidLogLevelName(BugseeLogLevel level) => null;

        public static int? IosLogLevelValue(BugseeLogLevel level) => null;

        public static string? AndroidBreadcrumbLevel(string? name) => null;

        public static int? IosBreadcrumbLevel(string? name) => null;
    }
}
