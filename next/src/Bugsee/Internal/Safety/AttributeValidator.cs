using System;
using System.Globalization;
using System.Numerics;

namespace BugseePlugin.Internal.Safety;

internal enum AttributeRejection
{
    None = 0,
    NameMissing,
    UnsupportedType,
    NonFinite,
    OutOfRange,
    StringTooLong,
}

/// <summary>How safely a string value fits the platforms' limits (workbook 3.5.3, trap after 3.5.4).</summary>
internal enum StringFit
{
    /// <summary>Not a string.</summary>
    NotApplicable = 0,
    /// <summary>Up to ~800 ASCII characters: safe on both platforms.</summary>
    Safe,
    /// <summary>Within Android's 1024-unit cap but outside the documented iOS-safe band; iOS may drop it silently.</summary>
    MayBeDroppedOnIos,
    /// <summary>Over 1024 UTF-16 units: rejected.</summary>
    TooLong,
}

/// <summary>Outcome of <see cref="AttributeValidator.Validate"/>. The message never contains the value.</summary>
internal sealed class AttributeValidation
{
    internal AttributeValidation(AttributeRejection reason, string? message, StringFit fit)
    {
        Reason = reason;
        Text = message;
        Fit = fit;
    }

    public bool IsValid => Reason == AttributeRejection.None;
    public AttributeRejection Reason { get; }
    /// <summary>Text naming the identifier and the rule; null when valid. Never contains the value.</summary>
    public string? Text { get; }
    public StringFit Fit { get; }
}

/// <summary>
/// Custom attribute domain and bounds (workbook 3.5.1-3.5.3): only string | number | boolean; numbers must be finite
/// and |v| &lt; 2^63; strings at most 1024 UTF-16 units. Messages name the identifier and print the bound as an exact
/// decimal derived from <see cref="BigInteger"/> (a double or an interpolated 1e19 would round and lie); they NEVER
/// echo the value. Not public API; the facade will hide it.
/// </summary>
internal static class AttributeValidator
{
    /// <summary>Android's per-value cap, in UTF-16 units.</summary>
    public const int MaxStringUnits = 1024;

    /// <summary>
    /// Documented safe boundary for plain ASCII on both platforms. iOS drops a value whose archive exceeds a byte limit
    /// while still reporting success, with no clean character cutoff; do not promise more than this.
    /// </summary>
    public const int SafeAsciiStringLength = 800;

    /// <summary>2^63, the exclusive magnitude bound.</summary>
    public static readonly BigInteger MagnitudeBound = BigInteger.Pow(2, 63);

    /// <summary>2^63 as an exact decimal string: 9223372036854775808.</summary>
    public static string MagnitudeBoundText => MagnitudeBound.ToString(CultureInfo.InvariantCulture);

    private static readonly double MagnitudeBoundDouble = 9223372036854775808.0; // 2^63, exactly representable

    public static AttributeValidation Validate(string? name, object? value)
    {
        if (string.IsNullOrEmpty(name))
        {
            return Reject(AttributeRejection.NameMissing, "Attribute name must not be empty.");
        }

        var label = "Attribute '" + name + "'";
        switch (value)
        {
            case bool:
                return Ok(StringFit.NotApplicable);
            case string s:
                return ValidateString(label, s);
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                return ValidateInteger(label, new BigInteger(Convert.ToDecimal(value, CultureInfo.InvariantCulture)));
            case float f:
                return ValidateDouble(label, f);
            case double d:
                return ValidateDouble(label, d);
            case decimal m:
                return ValidateInteger(label, new BigInteger(decimal.Truncate(m)));
            default:
                return Reject(
                    AttributeRejection.UnsupportedType,
                    label + " was rejected: only string, number and boolean values are supported.");
        }
    }

    /// <summary>Classifies a string against the safe band without rejecting anything.</summary>
    public static StringFit ClassifyString(string value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        if (value.Length > MaxStringUnits)
        {
            return StringFit.TooLong;
        }
        if (value.Length <= SafeAsciiStringLength && IsAscii(value))
        {
            return StringFit.Safe;
        }
        return StringFit.MayBeDroppedOnIos;
    }

    private static AttributeValidation ValidateString(string label, string value)
    {
        var fit = ClassifyString(value);
        return fit == StringFit.TooLong
            ? Reject(
                AttributeRejection.StringTooLong,
                label + " was rejected: string values are limited to " + MaxStringUnits.ToString(CultureInfo.InvariantCulture) + " UTF-16 units.")
            : Ok(fit);
    }

    private static AttributeValidation ValidateInteger(string label, BigInteger value) =>
        BigInteger.Abs(value) >= MagnitudeBound ? OutOfRange(label) : Ok(StringFit.NotApplicable);

    private static AttributeValidation ValidateDouble(string label, double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return Reject(AttributeRejection.NonFinite, label + " was rejected: numbers must be finite.");
        }
        return Math.Abs(value) >= MagnitudeBoundDouble ? OutOfRange(label) : Ok(StringFit.NotApplicable);
    }

    private static AttributeValidation OutOfRange(string label) =>
        Reject(
            AttributeRejection.OutOfRange,
            label + " was rejected: the magnitude must be below " + MagnitudeBoundText + ".");

    private static bool IsAscii(string s)
    {
        foreach (var c in s)
        {
            if (c > 0x7F) return false;
        }
        return true;
    }

    private static AttributeValidation Ok(StringFit fit) => new AttributeValidation(AttributeRejection.None, null, fit);

    private static AttributeValidation Reject(AttributeRejection reason, string message) =>
        new AttributeValidation(reason, message, StringFit.NotApplicable);
}
