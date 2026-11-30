using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;

namespace BugseePlugin.Platforms.Droid.Facade
{
    /// <summary>Conversions only: the normalised values of <see cref="NativeDataMarshal"/> to Java objects and back. No decisions.</summary>
    internal static class AndroidJavaValues
    {
        public static Java.Lang.Object? ToJava(object? value)
        {
            switch (NativeDataMarshal.Normalize(value))
            {
                case string s: return new Java.Lang.String(s);
                case bool b: return Java.Lang.Boolean.ValueOf(b);
                case long l: return Java.Lang.Long.ValueOf(l);
                case double d: return Java.Lang.Double.ValueOf(d);
                case IReadOnlyDictionary<string, object?> map: return ToJavaMap(map);
                case IReadOnlyList<object?> list: return ToJavaList(list);
                default: return null;
            }
        }

        /// <summary>The top-level form the binding takes (<c>IDictionary&lt;string, Java.Lang.Object&gt;</c>); values may be null.</summary>
        public static IDictionary<string, Java.Lang.Object?>? ToJavaDictionary(IReadOnlyDictionary<string, object?>? tree)
        {
            if (tree == null) return null;
            var result = new Dictionary<string, Java.Lang.Object?>(StringComparer.Ordinal);
            foreach (var pair in tree)
            {
                result[pair.Key] = ToJava(pair.Value);
            }
            return result;
        }

        public static Java.Util.HashMap ToJavaMap(IReadOnlyDictionary<string, object?> map)
        {
            var result = new Java.Util.HashMap();
            foreach (var pair in map)
            {
                result.Put(new Java.Lang.String(pair.Key), ToJava(pair.Value));
            }
            return result;
        }

        public static Java.Util.ArrayList ToJavaList(IReadOnlyList<object?> list)
        {
            var result = new Java.Util.ArrayList();
            foreach (var item in list)
            {
                result.Add(ToJava(item));
            }
            return result;
        }

        /// <summary>A stored attribute as string, bool, long or double (Android stores floats and ints in their own Java types).</summary>
        public static object? FromJava(object? value)
        {
            switch (value)
            {
                case null: return null;
                case Java.Lang.Boolean b: return b.BooleanValue();
                case Java.Lang.Float f: return (double)f.FloatValue();
                case Java.Lang.Double d: return d.DoubleValue();
                case Java.Lang.Number n: return n.LongValue();
                case Java.Lang.String s: return s.ToString();
                case string text: return text;
                default: return null;
            }
        }
    }
}
