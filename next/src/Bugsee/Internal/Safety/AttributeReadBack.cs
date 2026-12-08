using System;
using System.Globalization;
using System.Numerics;

namespace BugseePlugin.Internal.Safety;

/// <summary>Result of a read-back verification. The message never contains a value.</summary>
internal sealed class ReadBackResult
{
    internal ReadBackResult(bool verified, string? message)
    {
        Verified = verified;
        Text = message;
    }

    public bool Verified { get; }
    public string? Text { get; }
}

/// <summary>
/// Workbook 3.5.4: after every attribute <c>set</c>, read the value back from the SDK and reject visibly when it does
/// not match what was sent; neither SDK reports a dropped value truthfully. The read goes through a delegate so the
/// platform adapter picks the right read path (3.6.1: on Android read the persisted copy that mirrors the bundle).
/// Not public API; the facade will hide it.
/// </summary>
internal static class AttributeReadBack
{
    /// <summary>
    /// Compares <paramref name="sent"/> with what <paramref name="readBack"/> returns.
    /// <paramref name="androidFloatWidening"/>: the Android persisted copy stores a fractional number as a 32-bit
    /// float, so 0.1 reads back as 0.10000000149011612 (3.6.1/3.6.2); accept exactly that widening.
    /// </summary>
    public static ReadBackResult Verify(string name, object sent, Func<object?> readBack, bool androidFloatWidening = false)
    {
        if (readBack == null) throw new ArgumentNullException(nameof(readBack));

        object? actual;
        try
        {
            actual = readBack();
        }
        catch (Exception error)
        {
            return new ReadBackResult(false, SafeError.Describe("Reading back attribute '" + name + "'", error));
        }

        if (Matches(sent, actual, androidFloatWidening))
        {
            return new ReadBackResult(true, null);
        }
        return new ReadBackResult(false, "Attribute '" + name + "' was not stored by the native SDK (the read-back differs).");
    }

    private static bool Matches(object sent, object? actual, bool widening)
    {
        switch (sent)
        {
            case string s:
                return actual is string a && string.Equals(s, a, StringComparison.Ordinal);
            case bool b:
                return actual is bool ab && b == ab;
        }

        if (actual == null || actual is string || actual is bool)
        {
            return false;
        }

        if (!TryToDouble(sent, out var sd) || !TryToDouble(actual, out var ad))
        {
            return false;
        }

        if (IsIntegral(sd) && IsIntegral(ad))
        {
            // Integral on both sides: compare exactly. A 64-bit integer keeps its exact value; a double is converted
            // exactly, so a double that cannot represent the sent integer does not verify.
            return ExactValue(sent, sd) == ExactValue(actual, ad);
        }

        if (sd == ad)
        {
            return true;
        }
        return widening && (double)(float)sd == ad;
    }

    private static BigInteger ExactValue(object v, double asDouble)
    {
        return TryToBigInteger(v, out var exact) ? exact : new BigInteger(asDouble);
    }

    private static bool IsIntegral(double d) => !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

    private static bool TryToBigInteger(object v, out BigInteger result)
    {
        switch (v)
        {
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                result = new BigInteger(Convert.ToDecimal(v, CultureInfo.InvariantCulture));
                return true;
            case decimal m when m == decimal.Truncate(m):
                // A decimal holds integers past 2^53 exactly; going through double would merge neighbours.
                result = new BigInteger(m);
                return true;
            default:
                result = default;
                return false;
        }
    }

    private static bool TryToDouble(object v, out double result)
    {
        switch (v)
        {
            case sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal:
                result = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                return true;
            default:
                result = 0;
                return false;
        }
    }
}
