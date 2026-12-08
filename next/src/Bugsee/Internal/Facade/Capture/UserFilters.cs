using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Adapts the app's public filter delegates to the managed filter shape the capture engine runs. A callback the app wrote
    /// runs inside <see cref="Guard.Callback{T}"/>: if it throws, the item is dropped (fail closed) and the developer gets one
    /// warning that carries the exception class and never its message.
    /// </summary>
    internal static class UserFilters
    {
        private const string LogMember = "SetLogFilter";
        private const string NetworkMember = "SetNetworkEventFilter";

        public static ManagedFilter<LogEvent> FromHandler(Action<IBugseeLogEvent, Action<IBugseeLogEvent?>> handler) => (line, decide) =>
        {
            var ok = Guard.Callback(
                () =>
                {
                    handler(CaptureConversions.ToPublic(line), result => decide(CaptureConversions.ApplyLog(line, result)));
                    return true;
                },
                false,
                LogMember);
            if (!ok)
            {
                decide(null);
            }
        };

        public static ManagedFilter<LogEvent> FromFunc(Func<BugseeLogEvent, BugseeLogEvent?> filter) => (line, decide) =>
        {
            var result = Guard.Callback(() => filter(CaptureConversions.ToPublic(line)), null, LogMember);
            decide(CaptureConversions.ApplyLog(line, result));
        };

        public static ManagedFilter<NetworkEventRecord> FromHandler(Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>> handler) => (record, decide) =>
        {
            var ok = Guard.Callback(
                () =>
                {
                    handler(CaptureConversions.ToPublic(record), result => decide(CaptureConversions.ApplyNetwork(record, result)));
                    return true;
                },
                false,
                NetworkMember);
            if (!ok)
            {
                decide(null);
            }
        };

        public static ManagedFilter<NetworkEventRecord> FromFunc(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?> filter) => (record, decide) =>
        {
            var result = Guard.Callback(() => filter(CaptureConversions.ToPublic(record)), null, NetworkMember);
            decide(CaptureConversions.ApplyNetwork(record, result));
        };
    }
}
