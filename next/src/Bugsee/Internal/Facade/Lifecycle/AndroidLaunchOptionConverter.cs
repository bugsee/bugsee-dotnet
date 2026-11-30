using System.Collections.Generic;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>The Android enum classes an enum-valued launch option is built from.</summary>
    internal enum NativeEnumKind
    {
        FrameRate,
        VideoQuality,
        IssueSeverity,
        LogLevel,
    }

    internal enum AndroidOptionValueKind
    {
        Bool,
        Int,
        Float,
        String,
        Enum,
    }

    /// <summary>One launch option as the Android platform class builds its Java value from. Plain data.</summary>
    internal sealed record AndroidNativeOption(string Key, AndroidOptionValueKind Kind, object Value, NativeEnumKind? EnumKind);

    internal sealed class AndroidOptionConversion
    {
        public AndroidOptionConversion(IReadOnlyList<AndroidNativeOption> options, IReadOnlyList<string> rejected)
        {
            Options = options;
            Rejected = rejected;
        }

        public IReadOnlyList<AndroidNativeOption> Options { get; }

        /// <summary>Keys (names only, never values) that could not be given a native value and were left out.</summary>
        public IReadOnlyList<string> Rejected { get; }
    }

    /// <summary>
    /// Plan options (already gated for Android) to typed values. The Java object is built by the platform class from these
    /// records; every decision (which key is which type, which enum class, what is out of range) is here. A value that does not
    /// fit its key's type is left out and its KEY is reported (never the value).
    /// </summary>
    internal static class AndroidLaunchOptionConverter
    {
        public static AndroidOptionConversion Convert(IReadOnlyDictionary<string, object?> options)
        {
            var accepted = new List<AndroidNativeOption>(options.Count);
            var rejected = new List<string>();
            foreach (var pair in options)
            {
                var converted = ConvertOne(pair.Key, pair.Value);
                if (converted == null) rejected.Add(pair.Key);
                else accepted.Add(converted);
            }
            return new AndroidOptionConversion(accepted, rejected);
        }

        /// <summary>The Android enum class that builds the value of an enum-valued key; null for a key that is not one.</summary>
        public static NativeEnumKind? EnumKindOf(string key)
        {
            if (key == OptionKeys.CaptureVideoFrameRate.Key) return NativeEnumKind.FrameRate;
            if (key == OptionKeys.CaptureVideoQuality.Key) return NativeEnumKind.VideoQuality;
            if (key == OptionKeys.CaptureLogsLevel.Key) return NativeEnumKind.LogLevel;
            if (key == OptionKeys.ReportingDefaultCrashPriority.Key
                || key == OptionKeys.ReportingDefaultErrorPriority.Key
                || key == OptionKeys.ReportingDefaultBugPriority.Key)
            {
                return NativeEnumKind.IssueSeverity;
            }
            return null;
        }

        private static AndroidNativeOption? ConvertOne(string key, object? value)
        {
            var known = OptionKeys.Find(key);
            if (known == null || value == null) return null;
            switch (known.ValueType)
            {
                case OptionValueType.Boolean:
                    return value is bool b ? new AndroidNativeOption(key, AndroidOptionValueKind.Bool, b, null) : null;
                case OptionValueType.Int:
                    return ToInt(value) is int i ? new AndroidNativeOption(key, AndroidOptionValueKind.Int, i, null) : null;
                case OptionValueType.Float:
                    return ToFloat(value) is float f ? new AndroidNativeOption(key, AndroidOptionValueKind.Float, f, null) : null;
                case OptionValueType.String:
                    return value is string s ? new AndroidNativeOption(key, AndroidOptionValueKind.String, s, null) : null;
                case OptionValueType.Enum:
                    var kind = EnumKindOf(key);
                    if (kind == null || ToInt(value) is not int e) return null;
                    // LogLevel is built from a signed byte.
                    if (kind == NativeEnumKind.LogLevel && (e < sbyte.MinValue || e > sbyte.MaxValue)) return null;
                    return new AndroidNativeOption(key, AndroidOptionValueKind.Enum, e, kind);
                default:
                    return null;
            }
        }

        private static int? ToInt(object value)
        {
            switch (value)
            {
                case int i: return i;
                case short s: return s;
                case ushort us: return us;
                case sbyte sb: return sb;
                case byte by: return by;
                case uint ui: return ui <= int.MaxValue ? (int)ui : (int?)null;
                case long l: return l >= int.MinValue && l <= int.MaxValue ? (int)l : (int?)null;
                default: return null;
            }
        }

        private static float? ToFloat(object value)
        {
            switch (value)
            {
                case float f: return float.IsFinite(f) ? f : (float?)null;
                case double d: return double.IsFinite(d) ? (float)d : (float?)null;
                default: return ToInt(value) is int i ? i : (float?)null;
            }
        }
    }
}
