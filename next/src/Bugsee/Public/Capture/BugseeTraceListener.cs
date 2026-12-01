using System;
using System.Diagnostics;
using System.Text;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    /// <summary>
    /// A <see cref="TraceListener"/> that records <c>Trace</c> and <c>Debug</c> output as Bugsee log lines (source "custom").
    /// Add it to <c>Trace.Listeners</c> yourself, or call <see cref="Bugsee.InstallTraceListener"/>.
    /// </summary>
    /// <remarks>
    /// Plain <c>Write</c>/<c>WriteLine</c> output is recorded at <see cref="BugseeLogLevel.Debug"/>; structured trace events keep
    /// their severity (critical and error become error, warning, information become info, the rest debug) and the trace
    /// source name becomes the tag. Without a native SDK: the lines are dropped. Never throws.
    /// </remarks>
    public sealed class BugseeTraceListener : TraceListener
    {
        private readonly object _gate = new object();
        private readonly StringBuilder _pending = new StringBuilder();

        /// <summary>Creates a listener. It records to Bugsee as soon as it is in <c>Trace.Listeners</c>.</summary>
        public BugseeTraceListener()
        {
        }

        /// <inheritdoc />
        public override void Write(string? message)
        {
            if (message == null)
            {
                return;
            }
            Guard.Run(() =>
            {
                lock (_gate)
                {
                    _pending.Append(message);
                }
            });
        }

        /// <inheritdoc />
        public override void WriteLine(string? message) => Guard.Run(() => Emit(null, BugseeLogLevel.Debug, TakeLine(message)));

        /// <inheritdoc />
        public override void Write(string? message, string? category) => Write(message);

        /// <inheritdoc />
        public override void WriteLine(string? message, string? category) => Guard.Run(() => Emit(category, BugseeLogLevel.Debug, TakeLine(message)));

        /// <inheritdoc />
        public override void Fail(string? message) => Guard.Run(() => Emit(null, BugseeLogLevel.Error, message));

        /// <inheritdoc />
        public override void Fail(string? message, string? detailMessage)
            => Guard.Run(() => Emit(null, BugseeLogLevel.Error, string.IsNullOrEmpty(detailMessage) ? message : message + " " + detailMessage));

        /// <inheritdoc />
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
            => Guard.Run(() =>
            {
                if (Filter != null && !Filter.ShouldTrace(eventCache, source, eventType, id, message, null, null, null))
                {
                    return;
                }
                Emit(source, LevelOf(eventType), message);
            });

        /// <inheritdoc />
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? format, params object?[]? args)
            => Guard.Run(() =>
            {
                if (Filter != null && !Filter.ShouldTrace(eventCache, source, eventType, id, format, args, null, null))
                {
                    return;
                }
                string? text;
                try
                {
                    text = args == null || args.Length == 0 || format == null ? format : string.Format(format, args);
                }
                catch (FormatException)
                {
                    // A format that does not fit its arguments is the app's bug; the line is dropped, nothing leaks.
                    return;
                }
                Emit(source, LevelOf(eventType), text);
            });

        /// <inheritdoc />
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id)
        {
            // No message, nothing to record (the base class would write a header line).
        }

        private string? TakeLine(string? message)
        {
            lock (_gate)
            {
                if (_pending.Length == 0)
                {
                    return message;
                }
                var line = _pending.ToString() + message;
                _pending.Clear();
                return line;
            }
        }

        private static void Emit(string? tag, BugseeLogLevel level, string? text)
        {
            if (text == null)
            {
                return;
            }
            var engine = FacadeRuntime.Current.CaptureEngine;
            if (!engine.IsAvailable)
            {
                return;
            }
            engine.AddTraceLog(string.IsNullOrEmpty(tag) ? null : tag, text, CaptureConversions.ToChannelLevel(level));
        }

        private static BugseeLogLevel LevelOf(TraceEventType type)
        {
            switch (type)
            {
                case TraceEventType.Critical:
                case TraceEventType.Error:
                    return BugseeLogLevel.Error;
                case TraceEventType.Warning:
                    return BugseeLogLevel.Warning;
                case TraceEventType.Information:
                    return BugseeLogLevel.Info;
                default:
                    return BugseeLogLevel.Debug;
            }
        }
    }
}
