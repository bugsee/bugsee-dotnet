using System;
using System.Collections.Generic;
using System.Text;

namespace BugseePlugin.Internals.Net
{
    internal partial class ManagedBugseeNetworkEvent : IBugseeNetworkEvent
    {
        public ManagedBugseeNetworkEvent() : this("") { }
        public ManagedBugseeNetworkEvent(string id) : this(id, false) { }
        public ManagedBugseeNetworkEvent(string id, bool isOverride)
        {
            Id = id;
            IsOverride = isOverride;

            // initialize to defaults
            ByteSize = 0;
            Timestamp = 0;
            IsSupplement = false;
            IsFiltered = false;
        }

        /// <summary>
        /// Makes shallow copy of members except of (*changed) members.
        /// </summary>
        /// <param name="instance"></param>
        public ManagedBugseeNetworkEvent(ManagedBugseeNetworkEvent instance) : this(instance, false) { }
        public ManagedBugseeNetworkEvent(ManagedBugseeNetworkEvent instance, bool isOverride)
        {
            Id = instance.Id;
            Url = instance.Url;
            RedirectedFromURL = instance.RedirectedFromURL;
            Body = instance.Body;
            Error = instance.Error;
            Headers = instance.Headers;
            Method = instance.Method;
            NoBodyReason = instance.NoBodyReason;
            BugseeNetworkEventType = instance.BugseeNetworkEventType;
            ResponseCode = instance.ResponseCode;
            IsSupplement = instance.IsSupplement;
            ByteSize = instance.ByteSize;
            Timestamp = instance.Timestamp;
            ShortError = instance.ShortError;
            IsFiltered = instance.IsFiltered;
            IsOverride = isOverride;
        }

        public string Id { get; set; }

        public string? Url { get; set; }
        public string? RedirectedFromURL { get; set; }
        public object? Body { get; set; }
        public IDictionary<string, string>? Error { get; set; }
        public IDictionary<string, string>? Headers { get; set; }
        public string? Method { get; set; }
        public BugseeNetworkEventNoBodyReason? NoBodyReason { get; set; }
        public BugseeNetworkEventType? BugseeNetworkEventType { get; set; }
        public int ResponseCode { get; set; }
        public long ByteSize { get; set; }
        public long Timestamp { get; set; }
        public bool IsOverride { get; private set; }

        public bool IsSupplement { get; set; }
        public string? ShortError { get; set; }

        public bool IsFiltered { get; set; }

        public T? GetBodyAs<T>()
        {
            return (Body == null) ? default(T) : (T)Body;
        }
    }
}
