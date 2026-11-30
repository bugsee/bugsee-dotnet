using System;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Conversions between the public capture types and the wrapper-layer records. Values cross by NAME (design rule 7).
    /// Pure functions, no state, no native calls.
    /// </summary>
    internal static class CaptureConversions
    {
        public static LogLevel? ToChannelLevel(BugseeLogLevel level) => throw new NotImplementedException();

        public static BugseeLogLevel FromChannelLevel(LogLevel? level) => throw new NotImplementedException();

        public static BugseeLogEvent ToPublic(LogEvent line) => throw new NotImplementedException();

        /// <summary>The line after a filter decided: null result drops (returns null); otherwise the original with the filter's text and level.</summary>
        public static LogEvent? ApplyLog(LogEvent original, IBugseeLogEvent? result) => throw new NotImplementedException();

        public static BugseeNetworkEvent ToPublic(NetworkEventRecord record) => throw new NotImplementedException();

        public static NetworkEventRecord? ApplyNetwork(NetworkEventRecord original, IBugseeNetworkEvent? result) => throw new NotImplementedException();

        public static NetworkEventRecord ToRecord(IBugseeNetworkEvent networkEvent) => throw new NotImplementedException();

        public static string StageName(BugseeNetworkEventType type) => throw new NotImplementedException();

        public static BugseeNetworkEventType ParseStage(string? name) => throw new NotImplementedException();

        public static string? NoBodyReasonName(BugseeNetworkEventNoBodyReason reason) => throw new NotImplementedException();

        public static BugseeNetworkEventNoBodyReason ParseNoBodyReason(string? name) => throw new NotImplementedException();
    }
}
