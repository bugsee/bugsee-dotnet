using System.Collections.Generic;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>
    /// Log source as the managed layer can express it: exactly the five sources the SDK accepts on
    /// the channel (workbook 5.2.1; Android <c>BugseeWrapperChannelImpl.toWrapperSource</c>, iOS
    /// <c>BGSWrapperChannelImpl.m</c>). No numeric values on purpose: adapters map by NAME to the
    /// native enum (values there are 0, 1, 2, 5, 98 on both platforms but that is the adapter's
    /// business, and a later task extracts them).
    /// </summary>
    internal enum LogSource
    {
        Unknown,
        StdOut,
        StdErr,
        WebView,
        Custom,
    }

    /// <summary>
    /// Log level by name. Both SDKs agree on Error, Warning, Info, Debug, Verbose (Android
    /// <c>LogLevel</c>, iOS <c>BugseeLogLevel</c>); adapters map by name.
    /// </summary>
    internal enum LogLevel
    {
        Error,
        Warning,
        Info,
        Debug,
        Verbose,
    }

    /// <summary>A log line, plain managed data. <see cref="TimestampMillis"/> is on the SDK clock or -1 (TIMESTAMP_NOW).</summary>
    internal sealed class LogEvent
    {
        public LogEvent(string? tag, string? text, LogLevel? level, LogSource source, long timestampMillis, long producedAtMs = -1)
        {
            Tag = tag;
            Text = text;
            Level = level;
            Source = source;
            TimestampMillis = timestampMillis;
            ProducedAtMs = producedAtMs;
        }

        /// <summary>Reaches Android only; iOS drops it (5.2.3).</summary>
        public string? Tag { get; }
        public string? Text { get; }
        public LogLevel? Level { get; }
        public LogSource Source { get; }
        public long TimestampMillis { get; }

        /// <summary>
        /// Managed monotonic reading (<see cref="IClock"/>) taken when the line was produced WITHOUT a readable SDK
        /// clock (no channel yet). -1 when not applicable. Converted to the SDK clock at send time
        /// (<see cref="SdkClock.ConvertAtSend"/>). Never sent to the SDK itself.
        /// </summary>
        public long ProducedAtMs { get; }

        public LogEvent With(string? text, long timestampMillis)
            => new LogEvent(Tag, text, Level, Source, timestampMillis, ProducedAtMs);

        public LogEvent WithProducedAt(long producedAtMs)
            => new LogEvent(Tag, Text, Level, Source, TimestampMillis, producedAtMs);
    }

    /// <summary>
    /// A breadcrumb, plain managed data. <see cref="Level"/> is a managed NAME
    /// (see <see cref="BreadcrumbLevelTable"/>). <see cref="TimestampMillis"/> 0 means "let the SDK stamp it".
    /// </summary>
    internal sealed class BreadcrumbRecord
    {
        public BreadcrumbRecord(
            string? category,
            string? type,
            string? message,
            string? level,
            IReadOnlyDictionary<string, object?>? data,
            long timestampMillis,
            long producedAtMs = -1)
        {
            Category = category;
            Type = type;
            Message = message;
            Level = level;
            Data = data;
            TimestampMillis = timestampMillis;
            ProducedAtMs = producedAtMs;
        }

        public string? Category { get; }
        public string? Type { get; }
        public string? Message { get; }
        public string? Level { get; }
        public IReadOnlyDictionary<string, object?>? Data { get; }
        public long TimestampMillis { get; }

        /// <summary>Managed monotonic reading taken at production when no SDK clock was readable; -1 otherwise. Never sent.</summary>
        public long ProducedAtMs { get; }

        public BreadcrumbRecord With(long timestampMillis)
            => new BreadcrumbRecord(Category, Type, Message, Level, Data, timestampMillis, ProducedAtMs);

        public BreadcrumbRecord WithProducedAt(long producedAtMs)
            => new BreadcrumbRecord(Category, Type, Message, Level, Data, TimestampMillis, producedAtMs);
    }

    /// <summary>
    /// A network event as plain managed data. The set of fields is the minimum the managed layer needs
    /// to hand over; the platform adapters may ask for more once the bindings exist. <see cref="Stage"/>
    /// is a NAME the adapter maps (the SDK stage enums are not extracted yet).
    /// </summary>
    internal sealed class NetworkEventRecord
    {
        public NetworkEventRecord(
            string id,
            string? method,
            string? url,
            string? stage,
            int responseCode,
            string? statusText,
            IReadOnlyDictionary<string, string>? headers,
            string? body,
            long size,
            string? shortError = null,
            string? noBodyReason = null,
            long timestampMillis = 0)
        {
            Id = id;
            Method = method;
            Url = url;
            Stage = stage;
            ResponseCode = responseCode;
            StatusText = statusText;
            Headers = headers;
            Body = body;
            Size = size;
            ShortError = shortError;
            NoBodyReason = noBodyReason;
            TimestampMillis = timestampMillis;
        }

        public string Id { get; }
        public string? Method { get; }
        public string? Url { get; }
        public string? Stage { get; }
        public int ResponseCode { get; }
        public string? StatusText { get; }
        public IReadOnlyDictionary<string, string>? Headers { get; }
        public string? Body { get; }
        public long Size { get; }

        /// <summary>Short error text of a failed exchange (the SDK's own field), or null.</summary>
        public string? ShortError { get; }

        /// <summary>Why the body is absent, as a NAME the adapter maps (see <c>CaptureConversions</c>), or null.</summary>
        public string? NoBodyReason { get; }

        /// <summary>SDK-clock milliseconds, or 0 for "let the SDK stamp it".</summary>
        public long TimestampMillis { get; }
    }
}
