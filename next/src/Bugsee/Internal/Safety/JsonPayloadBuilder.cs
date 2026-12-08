using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BugseePlugin.Internal.Safety;

/// <summary>
/// Builds JSON text for object payloads that cross the bridge (workbook 1.5.2). Explicit <c>null</c> members are
/// KEPT (a patch where null means "clear" must survive), and every key and string value is passed through
/// <see cref="SurrogateSanitizer"/> first (1.5.3). Supports null, string, bool, integral and finite floating point
/// numbers, string-keyed dictionaries, and non-string sequences. Anything else is refused naming only the type.
/// Not public API; the facade will hide it.
/// </summary>
internal static class JsonPayloadBuilder
{
    private const int MaxDepth = 32;

    public static string Build(IEnumerable<KeyValuePair<string, object?>> members)
    {
        if (members == null) throw new ArgumentNullException(nameof(members));
        var sb = new StringBuilder();
        WriteObject(sb, members, 0);
        return sb.ToString();
    }

    public static string BuildValue(object? value)
    {
        var sb = new StringBuilder();
        WriteValue(sb, value, 0);
        return sb.ToString();
    }

    private static void WriteValue(StringBuilder sb, object? value, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new ArgumentException("JSON payload is nested too deeply.");
        }

        switch (value)
        {
            case null:
                sb.Append("null");
                return;
            case string s:
                WriteString(sb, s);
                return;
            case bool b:
                sb.Append(b ? "true" : "false");
                return;
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case float f:
                WriteDouble(sb, f, true);
                return;
            case double d:
                WriteDouble(sb, d, false);
                return;
            case decimal m:
                sb.Append(m.ToString(CultureInfo.InvariantCulture));
                return;
            case IEnumerable<KeyValuePair<string, object?>> obj:
                WriteObject(sb, obj, depth);
                return;
            case IDictionary dict:
                WriteObject(sb, EnumerateUntyped(dict), depth);
                return;
            case IEnumerable seq:
                sb.Append('[');
                var first = true;
                foreach (var item in seq)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteValue(sb, item, depth + 1);
                }
                sb.Append(']');
                return;
            default:
                throw new ArgumentException("Unsupported JSON value type " + value.GetType().Name + ".");
        }
    }

    private static IEnumerable<KeyValuePair<string, object?>> EnumerateUntyped(IDictionary dict)
    {
        foreach (DictionaryEntry e in dict)
        {
            if (e.Key is not string key)
            {
                throw new ArgumentException("JSON object keys must be strings.");
            }
            yield return new KeyValuePair<string, object?>(key, e.Value);
        }
    }

    private static void WriteObject(StringBuilder sb, IEnumerable<KeyValuePair<string, object?>> members, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new ArgumentException("JSON payload is nested too deeply.");
        }

        sb.Append('{');
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var first = true;
        foreach (var kv in members)
        {
            var key = SurrogateSanitizer.Sanitize(kv.Key ?? string.Empty)!;
            if (!seen.Add(key))
            {
                throw new ArgumentException("JSON object has duplicate keys after sanitisation.");
            }
            if (!first) sb.Append(',');
            first = false;
            WriteString(sb, key);
            sb.Append(':');
            WriteValue(sb, kv.Value, depth + 1);
        }
        sb.Append('}');
    }

    private static void WriteDouble(StringBuilder sb, double d, bool single)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
        {
            throw new ArgumentException("JSON numbers must be finite.");
        }
        sb.Append(single ? ((float)d).ToString("R", CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture));
    }

    private static void WriteString(StringBuilder sb, string? raw)
    {
        var s = SurrogateSanitizer.Sanitize(raw) ?? string.Empty;
        sb.Append('"');
        foreach (var c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
        sb.Append('"');
    }
}
