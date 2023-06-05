using System;
using System.Collections.Generic;
using Foundation;

namespace BugseePlugin.Internals.Net
{
    internal sealed partial class ManagedBugseeNetworkEventIOS : IBugseeNetworkEvent
    {
        private iOS.Bindings.BugseeNetworkEvent? nativeEvent = null;
        private bool isFiltered = false;

        internal ManagedBugseeNetworkEventIOS(iOS.Bindings.BugseeNetworkEvent networkEvent)
        {
            nativeEvent = networkEvent;
        }

        public T? GetBodyAs<T>()
        {
            if (nativeEvent?.Body == null)
            {
                return default(T);
            }

            return nativeEvent.Body.ToObject<T>() ?? default(T);
        }

        public string Id => nativeEvent?.ID ?? "";

        public string? Url
        {
            get => nativeEvent?.Url;
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.Url = value;
                }
            }
        }
        public string? RedirectedFromURL
        {
            get => nativeEvent?.RedirectedFromURL;
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.RedirectedFromURL = value;
                }
            }
        }
        public object? Body
        {
            get => nativeEvent?.Body?.ToObject();
            set
            {
                if (nativeEvent != null)
                {
                    try
                    {
                        nativeEvent.Body = Utils.ToNativeData(value);
                    }
                    catch (Exception)
                    {
                        // Safety first: reset data if we fail to cast
                        nativeEvent.Body = NSData.FromString("");
                    }
                }
            }
        }
        public IDictionary<string, string>? Error
        {
            get => Utils.FromNSDictionary<string, string>(nativeEvent?.Error);
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.Error = Utils.ToNSDictionary(value);
                }
            }
        }
        public IDictionary<string, string>? Headers
        {
            get => Utils.FromNSDictionary<string, string>(nativeEvent?.Headers);
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.Headers = Utils.ToNSDictionary(value);
                }
            }
        }
        public string? Method
        {
            get => nativeEvent?.Method;
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.Method = value ?? "";
                }
            }
        }
        public BugseeNetworkEventNoBodyReason? NoBodyReason
        {
            get => Utils.ParseNoBodyReason(nativeEvent?.NoBodyReason);
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.NoBodyReason = Utils.SerializeNoBodyReason(value);
                }
            }
        }
        public BugseeNetworkEventType? BugseeNetworkEventType
        {
            get => Utils.ParseNetworkType(nativeEvent?.BugseeNetworkEventType);
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.BugseeNetworkEventType = Utils.SerializeNetworkType(value);
                }
            }
        }
        public int ResponseCode
        {
            get => (int)(nativeEvent?.ResponseCode ?? 0);
            set
            {
                if (nativeEvent != null)
                {
                    nativeEvent.ResponseCode = value;
                }
            }
        }

        // This one is no-op in iOS
        public string? ShortError
        {
            get => null;
            set { }
        }

        public bool IsFiltered
        {
            get => isFiltered;
            set => isFiltered = value;
        }

        public bool IsOverride => nativeEvent?.Override ?? false;

        public long ByteSize
        {
            get => (long)(nativeEvent?.ByteSize ?? 0L);
            set { }
        }

        public long Timestamp => nativeEvent != null
            ? (long)Math.Round(nativeEvent.Timestamp * 1000)
            : 0L;
    }
}
