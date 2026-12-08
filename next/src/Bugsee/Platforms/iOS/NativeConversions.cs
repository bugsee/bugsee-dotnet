using System;
using System.Collections.Generic;
using Foundation;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>Type conversions only (no decisions). Shapes are fixed by the callers in Internal/Adapters/iOS.</summary>
    internal static class NativeConversions
    {
        /// <summary>
        /// A launch option or breadcrumb value as an NSObject. Supports exactly what the option table uses: bool, integers,
        /// double, string, nested string-keyed dictionaries. Anything else throws a fixed message: the value is never
        /// stringified and never echoed (workbook 1.6).
        /// </summary>
        public static NSObject ToNSObject(object? value)
        {
            switch (value)
            {
                case null: return NSNull.Null;
                case string s: return new NSString(s);
                case bool b: return NSNumber.FromBoolean(b);
                case sbyte i: return NSNumber.FromInt64(i);
                case byte i: return NSNumber.FromInt64(i);
                case short i: return NSNumber.FromInt64(i);
                case ushort i: return NSNumber.FromInt64(i);
                case int i: return NSNumber.FromInt64(i);
                case uint i: return NSNumber.FromInt64(i);
                case long i: return NSNumber.FromInt64(i);
                case float f: return NSNumber.FromDouble(f);
                case double d: return NSNumber.FromDouble(d);
                case IReadOnlyDictionary<string, object?> map: return ToDictionary(map);
                default: throw new ArgumentException("Unsupported option value type.");
            }
        }

        public static NSDictionary<NSString, NSObject> ToDictionary(IReadOnlyDictionary<string, object?> map)
        {
            var keys = new List<NSString>(map.Count);
            var values = new List<NSObject>(map.Count);
            foreach (var pair in map)
            {
                keys.Add(new NSString(pair.Key));
                values.Add(ToNSObject(pair.Value));
            }
            return NSDictionary<NSString, NSObject>.FromObjectsAndKeys(values.ToArray(), keys.ToArray());
        }

        public static NSDictionary ToStringDictionary(IReadOnlyDictionary<string, string> map)
        {
            var keys = new List<NSString>(map.Count);
            var values = new List<NSString>(map.Count);
            foreach (var pair in map)
            {
                keys.Add(new NSString(pair.Key));
                values.Add(new NSString(pair.Value ?? string.Empty));
            }
            return NSDictionary.FromObjectsAndKeys(values.ToArray(), keys.ToArray());
        }
    }
}
