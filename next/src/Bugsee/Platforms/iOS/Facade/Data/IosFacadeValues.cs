using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;
using Foundation;

namespace BugseePlugin.Platforms.Ios.Facade
{
    /// <summary>Conversions only: the normalised values of <see cref="NativeDataMarshal"/> to Foundation objects and back. No decisions.</summary>
    internal static class IosFacadeValues
    {
        /// <summary>A null leaf becomes <c>NSNull</c> (whether the SDK accepts it is listed as unverified).</summary>
        public static NSObject ToNS(object? value)
        {
            switch (NativeDataMarshal.Normalize(value))
            {
                case string s: return new NSString(s);
                case bool b: return NSNumber.FromBoolean(b);
                case long l: return NSNumber.FromInt64(l);
                case double d: return NSNumber.FromDouble(d);
                case IReadOnlyDictionary<string, object?> map: return ToDictionary(map);
                case IReadOnlyList<object?> list:
                {
                    var items = new NSObject[list.Count];
                    for (var i = 0; i < items.Length; i++) items[i] = ToNS(list[i]);
                    return NSArray.FromNSObjects(items);
                }
                default: return NSNull.Null;
            }
        }

        public static NSDictionary<NSString, NSObject> ToDictionary(IReadOnlyDictionary<string, object?> map)
        {
            var keys = new List<NSString>(map.Count);
            var values = new List<NSObject>(map.Count);
            foreach (var pair in map)
            {
                keys.Add(new NSString(pair.Key));
                values.Add(ToNS(pair.Value));
            }
            return NSDictionary<NSString, NSObject>.FromObjectsAndKeys(values.ToArray(), keys.ToArray());
        }

        public static NSDictionary<NSString, NSString> ToStringDictionary(IReadOnlyDictionary<string, string> map)
        {
            var keys = new List<NSString>(map.Count);
            var values = new List<NSString>(map.Count);
            foreach (var pair in map)
            {
                keys.Add(new NSString(pair.Key));
                values.Add(new NSString(pair.Value ?? string.Empty));
            }
            return NSDictionary<NSString, NSString>.FromObjectsAndKeys(values.ToArray(), keys.ToArray());
        }

        public static object? FromNS(NSObject? value)
        {
            switch (value)
            {
                case null: return null;
                case NSString s: return s.ToString();
                case NSNumber n:
                    switch (NativeDataMarshal.NumberKindForObjCType(n.ObjCType))
                    {
                        case NativeNumberKind.Boolean: return n.BoolValue;
                        case NativeNumberKind.Integer: return n.Int64Value;
                        case NativeNumberKind.Floating: return n.DoubleValue;
                        default: return null;
                    }
                default: return null;
            }
        }
    }
}
