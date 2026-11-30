using System;
using System.Collections;
using System.Collections.Generic;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// Deep, validated copy of an app-supplied payload (event parameters, breadcrumb data), plan C1. The result is a tree
    /// of <see cref="Dictionary{TKey,TValue}"/> and <see cref="List{T}"/> holding only strings, booleans, numbers and nulls,
    /// so the native layer never sees an app object and a later change by the app cannot alter what was sent.
    /// Limits: <see cref="MaxDepth"/> container levels (a cycle therefore fails), <see cref="MaxNodes"/> values, string
    /// keys that are not empty, finite numbers below 2^63 in magnitude (the shared <see cref="AttributeValidator"/> bound).
    /// A payload that does not validate is rejected as a whole; nothing is partially copied.
    /// </summary>
    internal static class PayloadCopier
    {
        public const int MaxDepth = 16;

        public const int MaxNodes = 10000;

        public static bool TryCopy(IEnumerable<KeyValuePair<string, object?>>? source, out IReadOnlyDictionary<string, object?>? copy)
        {
            copy = null;
            if (source == null)
            {
                return true;
            }

            var nodes = 0;
            if (TryCopyObject(source, 1, ref nodes, out var result))
            {
                copy = result;
                return true;
            }
            return false;
        }

        private static bool TryCopyObject(IEnumerable<KeyValuePair<string, object?>> members, int depth, ref int nodes, out Dictionary<string, object?>? result)
        {
            result = null;
            if (depth > MaxDepth)
            {
                return false;
            }

            var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var member in members)
            {
                if (string.IsNullOrEmpty(member.Key))
                {
                    return false;
                }
                var key = SurrogateSanitizer.Sanitize(member.Key)!;
                if (copy.ContainsKey(key) || !TryCopyValue(member.Value, depth, ref nodes, out var value))
                {
                    return false;
                }
                copy[key] = value;
            }
            result = copy;
            return true;
        }

        private static bool TryCopyValue(object? value, int depth, ref int nodes, out object? copy)
        {
            copy = null;
            if (++nodes > MaxNodes)
            {
                return false;
            }

            switch (value)
            {
                case null:
                    return true;
                case string text:
                    copy = SurrogateSanitizer.Sanitize(text);
                    return true;
                case bool:
                    copy = value;
                    return true;
                case IDictionary dictionary:
                    return TryStringKeyed(dictionary, out var typed) && TryCopyObject(typed!, depth + 1, ref nodes, out var o) && Assign(o, out copy);
                case IEnumerable<KeyValuePair<string, object?>> pairs:
                    return TryCopyObject(pairs, depth + 1, ref nodes, out var p) && Assign(p, out copy);
                case IEnumerable sequence:
                    return TryCopyList(sequence, depth + 1, ref nodes, out copy);
                default:
                    if (!AttributeValidator.Validate("value", value).IsValid)
                    {
                        return false;
                    }
                    copy = value;
                    return true;
            }
        }

        private static bool Assign(object? from, out object? to)
        {
            to = from;
            return from != null;
        }

        private static bool TryCopyList(IEnumerable sequence, int depth, ref int nodes, out object? copy)
        {
            copy = null;
            if (depth > MaxDepth)
            {
                return false;
            }

            var list = new List<object?>();
            foreach (var item in sequence)
            {
                if (!TryCopyValue(item, depth, ref nodes, out var element))
                {
                    return false;
                }
                list.Add(element);
            }
            copy = list;
            return true;
        }

        /// <summary>Views a non-generic dictionary as string-keyed pairs; false when a key is not a string.</summary>
        private static bool TryStringKeyed(IDictionary dictionary, out List<KeyValuePair<string, object?>>? pairs)
        {
            pairs = new List<KeyValuePair<string, object?>>(dictionary.Count);
            foreach (DictionaryEntry entry in dictionary)
            {
                if (entry.Key is not string key)
                {
                    pairs = null;
                    return false;
                }
                pairs.Add(new KeyValuePair<string, object?>(key, entry.Value));
            }
            return true;
        }
    }
}
