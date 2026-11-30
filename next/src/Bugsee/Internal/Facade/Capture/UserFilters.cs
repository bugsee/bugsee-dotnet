using System;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>Adapts the app's public filter delegates to the managed filter shape the capture engine runs (fail closed, guarded).</summary>
    internal static class UserFilters
    {
        public static ManagedFilter<LogEvent> FromHandler(BugseeLogEventFilterHandler handler) => (line, decide) => throw new NotImplementedException();

        public static ManagedFilter<LogEvent> FromFunc(Func<BugseeLogEvent, BugseeLogEvent?> filter) => (line, decide) => throw new NotImplementedException();

        public static ManagedFilter<NetworkEventRecord> FromHandler(BugseeNetworkEventFilterHandler handler) => (e, decide) => throw new NotImplementedException();

        public static ManagedFilter<NetworkEventRecord> FromFunc(Func<BugseeNetworkEvent, BugseeNetworkEvent?> filter) => (e, decide) => throw new NotImplementedException();
    }
}
