using System.Collections.Generic;

namespace Bugsee.Internal.Channel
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
        public LogEvent(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis)
        {
            Tag = tag;
            Text = message;
            Level = level;
            Source = source;
            TimestampMillis = timestampMillis;
        }

        /// <summary>Reaches Android only; iOS drops it (5.2.3).</summary>
        public string? Tag { get; }
        /// <summary>The log line text (not an exception message).</summary>
        public string? Text { get; }
        public LogLevel? Level { get; }
        public LogSource Source { get; }
        public long TimestampMillis { get; }

        public LogEvent With(string? message, long timestampMillis)
            => new LogEvent(Tag, message, Level, Source, timestampMillis);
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
            long timestampMillis)
        {
            Category = category;
            Type = type;
            Message = message;
            Level = level;
            Data = data;
            TimestampMillis = timestampMillis;
        }

        public string? Category { get; }
        public string? Type { get; }
        public string? Message { get; }
        public string? Level { get; }
        public IReadOnlyDictionary<string, object?>? Data { get; }
        public long TimestampMillis { get; }

        public BreadcrumbRecord With(long timestampMillis)
            => new BreadcrumbRecord(Category, Type, Message, Level, Data, timestampMillis);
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
            long size)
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
    }
}
