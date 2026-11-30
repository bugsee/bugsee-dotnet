using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>Which native overload of the report dialog / upload a request needs (Android has no optional parameters).</summary>
    internal enum ReportCallShape
    {
        /// <summary>No arguments (dialog only).</summary>
        None,

        /// <summary>Summary and description.</summary>
        Text,

        /// <summary>Summary, description and severity.</summary>
        TextSeverity,

        /// <summary>Summary, description, severity and labels.</summary>
        Full,
    }

    /// <summary>The kind a report attribute value crosses as.</summary>
    internal enum ReportValueKind
    {
        Unsupported,
        Text,
        Boolean,
        Integer,
        Number,
    }

    /// <summary>The decisions of the platform report seams, kept off the platform files so they run on the host.</summary>
    internal static class ReportNativeRules
    {
        /// <summary>
        /// The narrowest overload that carries everything given. Labels need the full form (the platform then fills a missing
        /// severity with its own Medium); a severity needs at least the three-argument form.
        /// </summary>
        public static ReportCallShape ShapeFor(bool hasText, int? severity, IReadOnlyList<string>? labels)
        {
            if (labels != null && labels.Count > 0)
            {
                return ReportCallShape.Full;
            }
            if (severity.HasValue)
            {
                return ReportCallShape.TextSeverity;
            }
            return hasText ? ReportCallShape.Text : ReportCallShape.None;
        }

        /// <summary>How an attribute value crosses: text, boolean, any integer as 64-bit, float/double/decimal as double; null and everything else is unsupported (never stringified).</summary>
        public static ReportValueKind Classify(object? value)
        {
            switch (value)
            {
                case string _:
                    return ReportValueKind.Text;
                case bool _:
                    return ReportValueKind.Boolean;
                case sbyte _:
                case byte _:
                case short _:
                case ushort _:
                case int _:
                case uint _:
                case long _:
                    return ReportValueKind.Integer;
                case float _:
                case double _:
                case decimal _:
                    return ReportValueKind.Number;
                default:
                    return ReportValueKind.Unsupported;
            }
        }
    }
}
