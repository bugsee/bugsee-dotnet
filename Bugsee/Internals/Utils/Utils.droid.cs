using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
// using System.Runtime.Remoting.Messaging;
using JL = Java.Lang;
using NativeAttachments = Com.Bugsee.Library.Attachment;
using System.Text;
using System.Collections.Specialized;
using NativeData = Com.Bugsee.Library.Data;
using NativeEvents = Com.Bugsee.Library.Events;
using NativeNetworkData = Com.Bugsee.Library.Network.Data;
using Com.Bugsee.Library.Exchange;
using System.Text.Json;

namespace BugseePlugin.Internals
{
	internal static partial class Utils
	{
        public static JL.Object ToJavaObject(object value)
        {
            if (value != null)
            {
                var type = value.GetType();

                switch (Type.GetTypeCode(type))
                {
                    case TypeCode.Boolean:
                        return ToJavaObject((bool)value);

                    case TypeCode.Byte:
                        return ToJavaObject((byte)value);

                    case TypeCode.Char:
                        return ToJavaObject((char)value);

                    case TypeCode.DateTime:
                        return ToJavaObject((DateTime)value);

                    case TypeCode.Double:
                        return ToJavaObject((double)value);

                    case TypeCode.Int16:
                        return ToJavaObject((short)value);

                    case TypeCode.Int32:
                        return ToJavaObject((int)value);

                    case TypeCode.Int64:
                        return ToJavaObject((long)value);

                    case TypeCode.SByte:
                        return ToJavaObject((sbyte)value);

                    case TypeCode.Single:
                        return ToJavaObject((float)value);

                    case TypeCode.String:
                        return ToJavaObject((string)value);

                    case TypeCode.UInt16:
                        return ToJavaObject((ushort)value);

                    case TypeCode.UInt32:
                        return ToJavaObject((uint)value);

                    case TypeCode.UInt64:
                        return ToJavaObject((ulong)value);

                    case TypeCode.Decimal:
                    case TypeCode.DBNull:
                    case TypeCode.Object:
                    case TypeCode.Empty:
                        // Unsupported
                        break;

                    default:
                        break;
                }
            }

            var serializationResult = System.Text.Json.JsonSerializer.Serialize(value, new JsonSerializerOptions
            {
                IncludeFields = true
            });

            return ToJavaObject(serializationResult ?? "");
        }

        public static JL.Object ToJavaObject(string value)
        {
            return new JL.String(value.ToCharArray());
        }

        public static JL.Object ToJavaObject(bool value)
        {
            return new JL.Boolean(value);
        }

        public static JL.Object ToJavaObject(DateTime value)
        {
            return new Java.Util.Date(value.Ticks);
        }

        public static JL.Object ToJavaObject(double value)
        {
            return new JL.Double(value);
        }

        public static JL.Object ToJavaObject(float value)
        {
            return new JL.Float(value);
        }

        public static JL.Object ToJavaObject(long value)
        {
            return new JL.Long(value);
        }

        public static JL.Object ToJavaObject(ulong value)
        {
            return new JL.Long((long)value);
        }

        public static JL.Object ToJavaObject(int value)
        {
            return new JL.Integer(value);
        }

        public static JL.Object ToJavaObject(uint value)
        {
            return new JL.Integer((int)value);
        }

        public static JL.Object ToJavaObject(short value)
        {
            return JL.Short.ValueOf(value)!;
        }

        public static JL.Object ToJavaObject(ushort value)
        {
            return JL.Short.ValueOf((short)value)!;
        }

        public static JL.Object ToJavaObject(byte value)
        {
            return JL.Byte.ValueOf((sbyte)value);
        }

        public static JL.Object ToJavaObject(sbyte value)
        {
            return JL.Byte.ValueOf(value);
        }

        public static JL.Object ToJavaObject(char value)
        {
            return new JL.Character(value);
        }

        public static object? FromJavaObject(JL.Object? obj)
        {
            if (obj == null)
                return null;

            var typeName = obj.GetType().Name;

            switch (typeName)
            {
                case "Boolean":
                    return ((JL.Boolean)obj).BooleanValue();

                case "Byte":
                    return ((JL.Byte)obj).ByteValue();

                case "Character":
                    return ((JL.Character)obj).CharValue();

                case "Date":
                    return new DateTime(((Java.Util.Date)obj).Time);

                case "Double":
                    return ((JL.Double)obj).DoubleValue();

                case "Float":
                    return ((JL.Float)obj).FloatValue();

                case "Integer":
                    return ((JL.Integer)obj).IntValue();

                case "Long":
                    return ((JL.Long)obj).LongValue();

                case "Short":
                    return ((JL.Short)obj).ShortValue();

                case "String":
                    return ((JL.String)obj).ToString();

                default:
                    break;
            }

            return obj;
        }

        public static T? FromJavaObject<T>(JL.Object? obj)
        {
            return (T?)FromJavaObject(obj);
        }

        public static IDictionary<string, JL.Object>? ToJavaObjectsDictinary<T>(IDictionary<string, T>? dict) where T: class
        {
            if (dict == null)
            {
                return null;
            }

            var javaObjDict = new Dictionary<string, JL.Object>();

            foreach (KeyValuePair<string, T> kvp in dict)
            {
                if (kvp.Value is IDictionary<string, object> valueDict)
                {
                    var javaDict = new global::Android.Runtime.JavaDictionary<string, JL.Object>(ToJavaObjectsDictinary(valueDict)!);

                    javaObjDict.Add(kvp.Key, javaDict);
                }
                else
                {
                    javaObjDict.Add(kvp.Key, ToJavaObject(kvp.Value));
                }

            }

            return javaObjDict;
        }

        public static IDictionary<string, T>? FromJavaObjectsDictionary<T>(IDictionary<string, JL.Object>? dict) where T : class
        {
            if (dict == null)
            {
                return null;
            }

            var javaObjDict = new Dictionary<string, T>();

            foreach (KeyValuePair<string, JL.Object> kvp in dict)
            {
                javaObjDict.Add(kvp.Key, FromJavaObject<T>(kvp.Value)!);
            }

            return javaObjDict;
        }

        internal static IBugseeColor ToBugseeColor(Java.Lang.Integer? color)
        {
            if (color == null)
            {
                return Appearance.BugseeColor.Black;
            }

            return Appearance.BugseeColor.FromArgb(color.IntValue());
        }

        internal static global::Android.Graphics.Rect ToNativeAndroidRect(IBugseeSecureRect bugseeRect)
        {
            return new global::Android.Graphics.Rect(
                bugseeRect.X,
                bugseeRect.Y,
                bugseeRect.X + bugseeRect.Width,
                bugseeRect.Y + bugseeRect.Height
            );
        }

        internal static NativeEvents.BugseeLogLevel ToNativeLogLevel(BugseeLogLevel? level)
        {
            var nativeLevel = NativeEvents.BugseeLogLevel.Info;

            if (level != null)
            {
                switch (level)
                {
                    case BugseeLogLevel.Error:
                        nativeLevel = NativeEvents.BugseeLogLevel.Error;
                        break;
                    case BugseeLogLevel.Warning:
                        nativeLevel = NativeEvents.BugseeLogLevel.Warning;
                        break;
                    case BugseeLogLevel.Info:
                        nativeLevel = NativeEvents.BugseeLogLevel.Info;
                        break;
                    case BugseeLogLevel.Debug:
                        nativeLevel = NativeEvents.BugseeLogLevel.Debug;
                        break;
                    case BugseeLogLevel.Verbose:
                        nativeLevel = NativeEvents.BugseeLogLevel.Verbose;
                        break;

                    default:
                        break;
                }
            }

            return nativeLevel!;
        }


        // Below are the NativeBugsee types conversion utils

        internal static NativeData.IssueSeverity ToNativeSeverity(BugseeSeverityLevel severity)
        {
            var nativeSeverity = NativeData.IssueSeverity.Blocker;

            switch (severity)
            {
                case BugseeSeverityLevel.Low:
                    nativeSeverity = NativeData.IssueSeverity.VeryLow;
                    break;
                case BugseeSeverityLevel.Medium:
                    nativeSeverity = NativeData.IssueSeverity.Medium;
                    break;
                case BugseeSeverityLevel.High:
                    nativeSeverity = NativeData.IssueSeverity.High;
                    break;
                case BugseeSeverityLevel.Critical:
                    nativeSeverity = NativeData.IssueSeverity.Critical;
                    break;
                case BugseeSeverityLevel.Blocker:
                    nativeSeverity = NativeData.IssueSeverity.Blocker;
                    break;

                default:
                    break;
            }

            return nativeSeverity!;
        }

        internal static BugseeSeverityLevel FromNativeSeverity(NativeData.IssueSeverity? nativeSeverity)
        {
            // TODO: Validate .Name() result. Not sure it returns the right thing
            if (nativeSeverity == null || nativeSeverity.Name() == "VeryLow")
                return BugseeSeverityLevel.Low;

            return (BugseeSeverityLevel)Enum.Parse(typeof(BugseeSeverityLevel), nativeSeverity.Name());
        }


        public static BugseeNetworkEventNoBodyReason ParseNoBodyReason(NativeNetworkData.NoBodyReason? reason)
        {
            if (reason != null)
            {
                if (reason == NativeNetworkData.NoBodyReason.NoContentType)
                {
                    return BugseeNetworkEventNoBodyReason.NoContentType;
                }
                else if (reason == NativeNetworkData.NoBodyReason.SizeTooLarge)
                {
                    return BugseeNetworkEventNoBodyReason.SizeTooLarge;
                }
                else if (reason == NativeNetworkData.NoBodyReason.UnsupportedContentType)
                {
                    return BugseeNetworkEventNoBodyReason.UnsupportedContentType;
                }
                else if (reason == NativeNetworkData.NoBodyReason.CantReadData)
                {
                    return BugseeNetworkEventNoBodyReason.CantReadData;
                }
            }

            return BugseeNetworkEventNoBodyReason.None;
        }

        public static BugseeNetworkEventType ParseNetworkType(NativeNetworkData.NetworkEventType? networkType)
        {
            if (networkType == null)
            {
                return BugseeNetworkEventType.Before;
            }

            if (networkType == NativeNetworkData.NetworkEventType.Before)
            {
                return BugseeNetworkEventType.Before;
            }
            else if (networkType == NativeNetworkData.NetworkEventType.Complete)
            {
                return BugseeNetworkEventType.Complete;
            }
            else if (networkType == NativeNetworkData.NetworkEventType.Errors)
            {
                return BugseeNetworkEventType.Error;
            }

            return BugseeNetworkEventType.Before;
        }

        internal static ExchangeNetworkEvent ToNativeNetworkEvent(IBugseeNetworkEvent sourceEvent)
        {
            return new ExchangeNetworkEvent()
            {
                Id = sourceEvent.Id,
                NoBodyReason = Utils.SerializeNoBodyReason(sourceEvent.NoBodyReason),
                Method = sourceEvent.Method,
                Body = sourceEvent.Body?.ToString(),
                IsSupplement = sourceEvent.IsOverride,
                Headers = sourceEvent.Headers != null ? (IDictionary)sourceEvent.Headers : null,
                CustomError = sourceEvent.Error != null ? (IDictionary)sourceEvent.Error : null,
                Error = sourceEvent.ShortError,
                Url = sourceEvent.Url,
                Status = sourceEvent.ResponseCode,
                Size = sourceEvent.ByteSize,
                Timestamp = sourceEvent.Timestamp,
                Type = Utils.SerializeNetworkType(sourceEvent.BugseeNetworkEventType),
                IsFiltered = sourceEvent.IsFiltered
                // TODO: WebSocketEventType = 
            };
        }

        internal static IBugseeNetworkEvent FromNativeNetworkEvent(NativeNetworkData.IBugseeNetworkEvent sourceEvent)
        {
            return new Net.ManagedBugseeNetworkEvent()
            {
                Url = sourceEvent.Url,
                NoBodyReason = ParseNoBodyReason(sourceEvent.NoBodyReason),
                Method = sourceEvent.Method,
                Body = sourceEvent.Body,
                Headers = FromJavaObjectsDictionary<string>(sourceEvent.Headers),
                ShortError = sourceEvent.ErrorShortMessage,
                BugseeNetworkEventType = ParseNetworkType(sourceEvent.EventType),
                ByteSize = 0,
                Timestamp = DateTime.Now.Ticks,
                IsFiltered = false
            };
        }

        internal static Com.Bugsee.Library.Attachment.CustomAttachment? ToNativeAttachment(IBugseeAttachment managedAttachment)
        {
            NativeAttachments.CustomAttachment? nativeAttachment = null;

            if (managedAttachment.DataBytes != null)
            {
                nativeAttachment = NativeAttachments.CustomAttachment.FromDataBytes(managedAttachment.DataBytes);
            }
            else if (!string.IsNullOrEmpty(managedAttachment.DataPath))
            {
                nativeAttachment = NativeAttachments.CustomAttachment.FromDataFilePath(managedAttachment.DataPath);
                nativeAttachment?.SetFileName(managedAttachment.DataPath);
            }
            else if (!string.IsNullOrEmpty(managedAttachment.DataString))
            {
                nativeAttachment = NativeAttachments.CustomAttachment.FromDataString(managedAttachment.DataString);
            }

            if (nativeAttachment != null)
            {
                nativeAttachment.Name = managedAttachment.Name;

                if (!string.IsNullOrEmpty(managedAttachment.FileName))
                {
                    nativeAttachment.SetFileName(managedAttachment.FileName);
                }

                return nativeAttachment;
            }

            return null;
        }
    }
}

