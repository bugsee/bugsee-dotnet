using System.Text;

namespace BugseePlugin.Internal.Safety;

/// <summary>
/// Replaces lone UTF-16 surrogates with U+FFFD (workbook 1.5.3). iOS <c>NSJSONSerialization</c> rejects a whole
/// payload that contains a lone surrogate escape, Android accepts it, so the managed side sanitises keys and values
/// BEFORE any JSON text is built. Not public API; the facade will hide it.
/// </summary>
internal static class SurrogateSanitizer
{
    public const char Replacement = '�';

    /// <summary>Returns the input unchanged (same instance) when it holds no lone surrogate.</summary>
    public static string? Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        StringBuilder? sb = null;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            var bad = false;
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    sb?.Append(c).Append(value[i + 1]);
                    i++;
                    continue;
                }
                bad = true;
            }
            else if (char.IsLowSurrogate(c))
            {
                bad = true;
            }

            if (bad)
            {
                sb ??= new StringBuilder(value.Length).Append(value, 0, i);
                sb.Append(Replacement);
            }
            else
            {
                sb?.Append(c);
            }
        }

        return sb?.ToString() ?? value;
    }

    public static bool HasLoneSurrogate(string? value) => !ReferenceEquals(Sanitize(value), value);
}
