using System;
using System.Collections.Generic;
using System.Threading;

namespace Bugsee.Internal.Channel
{
    /// <summary>
    /// Hands managed log lines to the channel (workbook 5.2). Logs have no filtering flag: everything on the
    /// channel goes through the customer's native log filter anyway; the managed filter, if any, runs first.
    ///
    /// Rules:
    /// - A missing or unrecognised source becomes <see cref="LogSource.Custom"/> (5.2.1, 5.2.2). Only the five
    ///   sources in <see cref="AcceptedSources"/> can be expressed.
    /// - The line is stamped when it is PRODUCED with the SDK clock (5.2.5); -1 (TIMESTAMP_NOW) when the clock is
    ///   unavailable or the caller supplied nothing usable (5.2.6). The stamp is taken before the filter, so a
    ///   slow filter does not move the line.
    /// - When the receiving SDK predates the five-argument log (5.2.8) the four-argument form is used: the line
    ///   is stamped by the SDK when it is submitted. No substitute time is ever made up.
    /// </summary>
    internal sealed class LogSubmitter
    {
        /// <summary>The sources the SDK accepts on the channel (5.2.1). Anything else is recorded as Custom.</summary>
        public static readonly IReadOnlyCollection<LogSource> AcceptedSources = new[]
        {
            LogSource.Custom, LogSource.WebView, LogSource.StdOut, LogSource.StdErr, LogSource.Unknown,
        };

        private readonly ChannelHolder _holder;
        private readonly FilterPipeline<LogEvent> _pipeline;
        private ManagedFilter<LogEvent>? _filter;

        public LogSubmitter(ChannelHolder holder, FilterPipeline<LogEvent> pipeline)
        {
            _holder = holder ?? throw new ArgumentNullException(nameof(holder));
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
        }

        /// <summary>
        /// The managed log filter, or null. Install it BEFORE the next line is produced: the adapter's setter
        /// is synchronous (see the ordering contract in README.md).
        /// </summary>
        public void SetFilter(ManagedFilter<LogEvent>? filter) => Volatile.Write(ref _filter, filter);

        public static LogSource ResolveSource(LogSource? source)
        {
            if (!source.HasValue) return LogSource.Custom;
            foreach (var accepted in AcceptedSources)
            {
                if (accepted == source.Value) return accepted;
            }
            return LogSource.Custom;
        }

        /// <summary>Produce one line. A supplied time must be on the SDK clock; null, NaN or infinite means unknown (-1).</summary>
        public void Log(string? tag, string? message, LogLevel? level, LogSource? source, double? suppliedTimestampMillis = null)
        {
            var channel = _holder.Current;
            var stamp = suppliedTimestampMillis.HasValue
                ? SdkClock.NormalizeSupplied(suppliedTimestampMillis)
                : SdkClock.StampAtProduction(channel);
            var line = new LogEvent(tag, message, level, ResolveSource(source), stamp);

            var filter = Volatile.Read(ref _filter);
            if (filter == null)
            {
                Deliver(line);
                return;
            }
            _pipeline.Run(line, filter, Deliver, FilterDeadlinePolicy.For(FilterKind.Log, channel?.Platform.Platform));
        }

        private void Deliver(LogEvent line)
            => _holder.Submit(SubmissionKind.Log, channel => Send(channel, line));

        internal static void Send(IWrapperChannel channel, LogEvent line)
        {
            if ((channel.Capabilities & ChannelCapabilities.TimestampedLog) != 0)
            {
                channel.Log(line.Tag, line.Message, line.Level, line.Source, line.TimestampMillis);
            }
            else
            {
                channel.Log(line.Tag, line.Message, line.Level, line.Source);
            }
        }
    }
}
