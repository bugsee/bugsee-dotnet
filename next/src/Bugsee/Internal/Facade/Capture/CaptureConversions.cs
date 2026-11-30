using System.Collections.Generic;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Conversions between the public capture types and the wrapper-layer records. Values cross by NAME (design rule 7).
    /// Pure functions, no state, no native calls.
    /// </summary>
    internal static class CaptureConversions
    {
        public static LogLevel? ToChannelLevel(BugseeLogLevel level)
        {
            switch (level)
            {
                case BugseeLogLevel.Error: return LogLevel.Error;
                case BugseeLogLevel.Warning: return LogLevel.Warning;
                case BugseeLogLevel.Info: return LogLevel.Info;
                case BugseeLogLevel.Debug: return LogLevel.Debug;
                case BugseeLogLevel.Verbose: return LogLevel.Verbose;
                default: return null;
            }
        }

        public static BugseeLogLevel FromChannelLevel(LogLevel? level)
        {
            switch (level)
            {
                case LogLevel.Error: return BugseeLogLevel.Error;
                case LogLevel.Warning: return BugseeLogLevel.Warning;
                case LogLevel.Info: return BugseeLogLevel.Info;
                case LogLevel.Debug: return BugseeLogLevel.Debug;
                case LogLevel.Verbose: return BugseeLogLevel.Verbose;
                default: return BugseeLogLevel.Invalid;
            }
        }

        public static BugseeLogEvent ToPublic(LogEvent line)
            => new BugseeLogEvent(line.Text, FromChannelLevel(line.Level));

        /// <summary>The line after a filter decided: null result drops (returns null); otherwise the original with the filter's text and level.</summary>
        public static LogEvent? ApplyLog(LogEvent original, IBugseeLogEvent? result)
        {
            if (result == null) return null;
            var level = ToChannelLevel(result.Level) ?? original.Level;
            return new LogEvent(original.Tag, result.Text ?? string.Empty, level, original.Source, original.TimestampMillis, original.ProducedAtMs);
        }

        public static BugseeNetworkEventInfo ToPublic(NetworkEventRecord record)
        {
            return new BugseeNetworkEventInfo(record.Id)
            {
                Method = record.Method,
                Url = record.Url,
                BugseeNetworkEventType = ParseStage(record.Stage),
                ResponseCode = record.ResponseCode,
                Body = record.Body,
                ByteSize = record.Size,
                ShortError = record.ShortError,
                NoBodyReason = ParseNoBodyReason(record.NoBodyReason),
                Timestamp = record.TimestampMillis,
                Headers = CopyHeaders(record.Headers),
            };
        }

        public static NetworkEventRecord? ApplyNetwork(NetworkEventRecord original, IBugseeNetworkEvent? result)
        {
            if (result == null) return null;
            return Build(original.Id, result, original.StatusText);
        }

        public static NetworkEventRecord ToRecord(IBugseeNetworkEvent networkEvent)
            => Build(networkEvent.Id ?? string.Empty, networkEvent, null);

        private static NetworkEventRecord Build(string id, IBugseeNetworkEvent e, string? statusText)
        {
            IReadOnlyDictionary<string, string>? headers = null;
            var copy = CopyHeaders(e.Headers);
            if (copy != null) headers = new Dictionary<string, string>(copy);
            return new NetworkEventRecord(
                id,
                e.Method,
                e.Url,
                StageName(e.BugseeNetworkEventType),
                e.ResponseCode,
                statusText,
                headers,
                BodyText(e.Body),
                e.ByteSize,
                e.ShortError,
                NoBodyReasonName(e.NoBodyReason),
                e.Timestamp);
        }

        private static string? BodyText(object? body)
        {
            if (body == null) return null;
            return body as string ?? body.ToString();
        }

        private static IDictionary<string, string>? CopyHeaders(IEnumerable<KeyValuePair<string, string>>? headers)
        {
            if (headers == null) return null;
            var copy = new Dictionary<string, string>();
            foreach (var pair in headers)
            {
                if (pair.Key != null) copy[pair.Key] = pair.Value ?? string.Empty;
            }
            return copy;
        }

        public static string StageName(BugseeNetworkEventType type)
        {
            switch (type)
            {
                case BugseeNetworkEventType.Complete: return "Complete";
                case BugseeNetworkEventType.Cancel: return "Cancel";
                case BugseeNetworkEventType.Error: return "Error";
                default: return "Before";
            }
        }

        public static BugseeNetworkEventType ParseStage(string? name)
        {
            switch (name)
            {
                case "Complete": return BugseeNetworkEventType.Complete;
                case "Cancel": return BugseeNetworkEventType.Cancel;
                case "Error": return BugseeNetworkEventType.Error;
                default: return BugseeNetworkEventType.Before;
            }
        }

        public static string? NoBodyReasonName(BugseeNetworkEventNoBodyReason reason)
        {
            switch (reason)
            {
                case BugseeNetworkEventNoBodyReason.SizeTooLarge: return "SizeTooLarge";
                case BugseeNetworkEventNoBodyReason.UnsupportedContentType: return "UnsupportedContentType";
                case BugseeNetworkEventNoBodyReason.NoContentType: return "NoContentType";
                case BugseeNetworkEventNoBodyReason.CantReadData: return "CantReadData";
                default: return null;
            }
        }

        public static BugseeNetworkEventNoBodyReason ParseNoBodyReason(string? name)
        {
            switch (name)
            {
                case "SizeTooLarge": return BugseeNetworkEventNoBodyReason.SizeTooLarge;
                case "UnsupportedContentType": return BugseeNetworkEventNoBodyReason.UnsupportedContentType;
                case "NoContentType": return BugseeNetworkEventNoBodyReason.NoContentType;
                case "CantReadData": return BugseeNetworkEventNoBodyReason.CantReadData;
                default: return BugseeNetworkEventNoBodyReason.None;
            }
        }
    }
}
