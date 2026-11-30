using System;

namespace BugseePlugin
{
    /// <summary>
    /// A log line as a log filter sees it. Change <see cref="Text"/> or <see cref="Level"/> to redact or re-level the
    /// line, then pass the event (or a new one) to the decision handler; pass null to drop the line.
    /// </summary>
    /// <remarks>
    /// The previous SDK named <see cref="Text"/> "Message". The new name is deliberate (see docs/facade/capture.md).
    /// Without a native SDK: filters are stored and never invoked.
    /// </remarks>
    public interface IBugseeLogEvent
    {
        /// <summary>The text of the log line.</summary>
        string Text { get; set; }

        /// <summary>The level of the log line.</summary>
        BugseeLogLevel Level { get; set; }
    }

    /// <summary>The ready-made <see cref="IBugseeLogEvent"/> the SDK hands to a log filter.</summary>
    /// <remarks>Without a native SDK: a plain data object.</remarks>
    public sealed class BugseeLogEvent : IBugseeLogEvent
    {
        /// <summary>Creates an empty event with an invalid level.</summary>
        public BugseeLogEvent()
        {
            Text = string.Empty;
        }

        /// <summary>Creates an event.</summary>
        /// <param name="text">The text of the line.</param>
        /// <param name="level">The level of the line.</param>
        public BugseeLogEvent(string? text, BugseeLogLevel level)
        {
            Text = text ?? string.Empty;
            Level = level;
        }

        /// <inheritdoc />
        public string Text { get; set; }

        /// <inheritdoc />
        public BugseeLogLevel Level { get; set; }
    }

    /// <summary>Delivers the decision of a log filter: the (possibly changed) event to keep it, null to drop it. Only the first call counts.</summary>
    /// <param name="logEvent">The event to record, or null to drop the line.</param>
    public delegate void BugseeLogEventFilterDecisionHandler(IBugseeLogEvent? logEvent);

    /// <summary>A log filter that decides through a callback, possibly later and on another thread.</summary>
    /// <param name="logEvent">The line the SDK is about to record.</param>
    /// <param name="decision">Call it once with the event to keep, or with null to drop the line.</param>
    public delegate void BugseeLogEventFilterHandler(IBugseeLogEvent logEvent, BugseeLogEventFilterDecisionHandler decision);
}
