using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Foundation;

namespace BugseePlugin.Internals
{
	internal static partial class Utils
	{
        internal class NSObjectWrapper : NSObject
        {
            public NSObjectWrapper(ObjCRuntime.NativeHandle handle) : base(handle) {}
            public NSObjectWrapper(IntPtr handle) : this(new ObjCRuntime.NativeHandle(handle)) { }
        }

        internal static NSDictionary? ToNSDictionary<K, V>(IDictionary<K, V>? dict)
        {
            if (dict != null)
            {
                var keys = new NSObject[dict.Count];
                var values = new NSObject?[dict.Count];

                var i = 0;
                foreach (KeyValuePair<K, V> pair in dict)
                {
                    keys[i] = NSObject.FromObject(pair.Key);

                    if (pair.Value is IDictionary<string, object> valueDict)
                    {
                        values[i] = ToNSDictionary<string, object>(valueDict);
                    }
                    else
                    {
                        values[i] = NSObject.FromObject(pair.Value);
                    }

                    ++i;
                }

                return NSDictionary.FromObjectsAndKeys(values, keys);
            }

            return null;
        }

        internal static IDictionary<K, V>? FromNSDictionary<K, V>(NSDictionary? dict)
            where K : class
            where V : class
        {
            if (dict != null)
            {
                var result = new Dictionary<K, V>();

                foreach (KeyValuePair<NSObject, NSObject> pair in dict)
                {
                    var key = pair.Key.ToObject<K>();
                    var val = pair.Value.ToObject<V>();

                    result.Add(key, val);
                }

                return result;
            }

            return null;
        }

        internal static NSData? ToNativeData(object? data)
        {
            if (data == null)
            {
                return null;
            }

            if (data is string)
            {
                return NSData.FromString((string)data);
            }
            else if (data is byte[])
            {
                return NSData.FromArray((byte[])data);
            }
            else if (data is Stream)
            {
                return NSData.FromStream((Stream)data);
            }

            NSData? fallback = null;

            try
            {
                fallback = NSData.FromObject(data) as NSData;
            }
            catch (Exception) { }

            return fallback;
        }

        internal static NSObject? ToNativeObject(object value)
        {
            NSObject? result = null;

            if (value != null)
            {
                var type = value.GetType();

                if (type.IsPrimitive)
                {
                    try
                    {
                        result = NSObject.FromObject(value);
                    }
                    catch (Exception) { }
                }

                if (value is DateTime)
                {
                    // Convert date to ISO string
                    result = NSData.FromString(((DateTime)value).ToString("o"));
                }

                try
                {
                    result = NSObject.FromObject(System.Text.Json.JsonSerializer.Serialize(value, new JsonSerializerOptions
                    {
                        IncludeFields = true
                    }));
                }
                catch (Exception) { }
            }

            return result;
        }

        internal static UIKit.UIColor? ToUiColor(IBugseeColor color)
        {
            if (color != null)
            {
                return UIKit.UIColor.FromRGBA(color.R, color.G, color.B, color.A);
            }

            return null;
        }

        internal static IBugseeColor FromUiColor(UIKit.UIColor color)
        {
            if (color == null)
            {
                // Just return black in this case
                return Appearance.BugseeColor.FromArgb(255, 0, 0, 0);
            }

            NFloat fr, fg, fb, fa;

            color.GetRGBA(out fr, out fg, out fb, out fa);

            int r = (int)Math.Round(fr * 255);
            int g = (int)Math.Round(fg * 255);
            int b = (int)Math.Round(fb * 255);
            int a = (int)Math.Round(fa * 255);

            return Appearance.BugseeColor.FromArgb(a, r, g, b);
        }

        internal static CoreGraphics.CGRect ToNativeIosRect(IBugseeSecureRect rect)
        {
            return new CoreGraphics.CGRect(rect.X, rect.Y, rect.Width, rect.Height);
        }

        internal static IBugseeNetworkEvent FromNativeNetworkEvent(iOS.Bindings.BugseeNetworkEvent nativeEvent)
        {
            return new Net.ManagedBugseeNetworkEventIOS(nativeEvent);
        }

        internal static iOS.Bindings.BugseeNetworkEvent? ToNativeNetworkEvent(IBugseeNetworkEvent netEvent)
        {
            return ToNativeNetworkEvent(netEvent, false);
        }

        internal static iOS.Bindings.BugseeNetworkEvent? ToNativeNetworkEvent(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            if (netEvent == null)
                return null;

            try
            {
                var nsData = Utils.ToNativeData(netEvent.Body);
                var dataSize = (nsData != null) ? (nint)nsData.Length : (nint)netEvent.ByteSize;
                var responseCode = (nint)netEvent.ResponseCode;
                var networkType = SerializeNetworkType(netEvent.BugseeNetworkEventType);
                var noBodyReason = SerializeNoBodyReason(netEvent.NoBodyReason);
                var errorData = Utils.ToNSDictionary<string, string>(netEvent.Error);
                var httpHeaders = Utils.ToNSDictionary<string, string>(netEvent.Headers);

                var nativeEvent = iOS.Bindings.BugseeNetworkEvent.Create(
                        netEvent.Id,
                        netEvent.Method,
                        // FIXME: This one must not be hardcoded (change when WebSocket will be implemented)!
                        iOS.Bindings.BugseeNetworkType.Network,
                        networkType,
                        netEvent.Url,
                        netEvent.RedirectedFromURL,
                        nsData,
                        errorData,
                        httpHeaders,
                        noBodyReason,
                        dataSize,
                        responseCode
                    );

                if (nativeEvent != null)
                {
                    nativeEvent.Timestamp = netEvent.Timestamp;
                    nativeEvent.Override = isOverride;
                    nativeEvent.ResponseCode = responseCode;
                    nativeEvent.ByteSize = (ulong)dataSize;
                }

                return nativeEvent;
            }
            catch (Exception e)
            {
                global::BugseePlugin.Bugsee.Log($"Bugsee: Network event was not handled due to an error: {e.Message}", BugseeLogLevel.Error);
            }

            return null;
        }
    }
}

