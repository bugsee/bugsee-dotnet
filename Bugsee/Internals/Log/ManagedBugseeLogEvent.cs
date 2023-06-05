using System;

namespace BugseePlugin.Log
{
    internal sealed class ManagedBugseeLogEvent : IBugseeLogEvent
    {
        public string Message { get; set; } = "";
        public BugseeLogLevel Level { get; set; } = BugseeLogLevel.Info;
    }
}
