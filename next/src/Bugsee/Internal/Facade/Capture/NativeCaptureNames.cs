using System;
using System.Globalization;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Pure name mappings and limits the Android and iOS capture files need, kept here so the host tests reach them.
    /// Nothing is invented: a value the table does not know passes through (stages) or becomes null (body reasons).
    /// </summary>
    internal static class NativeCaptureNames
    {
        /// <summary>The Android SDK's stage string (<c>NetworkEventStage.toString()</c>) as a managed stage name.</summary>
        public static string? AndroidStage(string? wire)
        {
            if (wire == null) return null;
            if (Is(wire, "before")) return "Before";
            if (Is(wire, "complete")) return "Complete";
            if (Is(wire, "error")) return "Error";
            if (Is(wire, "abort")) return "Cancel";
            return wire;
        }

        /// <summary>The iOS SDK's <c>bugseeNetworkEventType</c> string as a managed stage name.</summary>
        public static string? IosStage(string? native)
        {
            if (native == null) return null;
            if (Is(native, "before")) return "Before";
            if (Is(native, "complete")) return "Complete";
            if (Is(native, "cancel")) return "Cancel";
            if (Is(native, "error")) return "Error";
            return native;
        }

        /// <summary>A Java <c>NetworkBodyAbsenceReason</c> name as a managed reason name; None and the ones with no managed twin are null.</summary>
        public static string? AndroidBodyReason(string? javaName)
        {
            switch (javaName)
            {
                case "SizeTooLarge":
                case "UnsupportedContentType":
                case "NoContentType":
                case "CantReadData":
                    return javaName;
                default:
                    return null;
            }
        }

        /// <summary>A managed reason name as the Java enum constant name; anything else is <c>None</c>.</summary>
        public static string ToAndroidBodyReason(string? managed) => AndroidBodyReason(managed) ?? "None";

        /// <summary>An iOS SDK no-body reason (snake_case, as in the previous SDK's Utils.ParseNoBodyReason) as a managed reason name; anything else is null.</summary>
        public static string? IosBodyReason(string? native)
        {
            switch (native)
            {
                case "size_too_large": return "SizeTooLarge";
                case "unsupported_content_type": return "UnsupportedContentType";
                case "no_content_type": return "NoContentType";
                case "cant_read_data": return "CantReadData";
                default: return null;
            }
        }

        /// <summary>A managed reason name in the iOS SDK's snake_case spelling; anything else is null.</summary>
        public static string? ToIosBodyReason(string? managed)
        {
            switch (managed)
            {
                case "SizeTooLarge": return "size_too_large";
                case "UnsupportedContentType": return "unsupported_content_type";
                case "NoContentType": return "no_content_type";
                case "CantReadData": return "cant_read_data";
                default: return null;
            }
        }

        /// <summary>
        /// The capture limit for one body from the launch option value (<c>MaxNetworkBodySize</c>, bytes): any whole or decimal
        /// number or numeric text, clamped to int. Missing, negative or not a number falls back to the default.
        /// </summary>
        public static int BodyLimit(object? raw)
        {
            double value;
            switch (raw)
            {
                case null:
                case bool _:
                    return NeutralCapture.DefaultMaxNetworkBodyBytes;
                case string text:
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return NeutralCapture.DefaultMaxNetworkBodyBytes;
                    break;
                case IConvertible convertible:
                    try
                    {
                        value = convertible.ToDouble(CultureInfo.InvariantCulture);
                    }
                    catch (Exception)
                    {
                        return NeutralCapture.DefaultMaxNetworkBodyBytes;
                    }
                    break;
                default:
                    return NeutralCapture.DefaultMaxNetworkBodyBytes;
            }
            if (double.IsNaN(value) || value < 0) return NeutralCapture.DefaultMaxNetworkBodyBytes;
            return value >= int.MaxValue ? int.MaxValue : (int)value;
        }

        /// <summary>
        /// <see cref="BodyLimit(object)"/> over a native read that may throw (the SDK is not launched, the option container is gone):
        /// any failure is the default, and nothing about it is kept.
        /// </summary>
        public static int BodyLimitFrom(Func<object?> read)
        {
            try
            {
                return BodyLimit(read());
            }
            catch (Exception)
            {
                return NeutralCapture.DefaultMaxNetworkBodyBytes;
            }
        }

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
