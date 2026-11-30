using System;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>Sets the log filter: it runs on every log line the SDK records, before the line is stored. Pass null to clear it (cast it: <c>(BugseeLogEventFilterHandler?)null</c>, or call <see cref="ClearLogFilter"/>).</summary>
        /// <param name="handler">Decides through its callback: the event to keep, or null to drop. A handler that throws, or does not answer within about nine seconds, drops the line.</param>
        /// <remarks>Without a native SDK: the filter is stored and never invoked. Never throws.</remarks>
        public static void SetLogFilter(BugseeLogEventFilterHandler? handler)
        {
        }

        /// <summary>Sets a synchronous log filter: return the event to keep (you may change it), or null to drop the line.</summary>
        /// <param name="filter">The filter. If it throws, the line is dropped.</param>
        /// <remarks>Without a native SDK: the filter is stored and never invoked. Never throws.</remarks>
        public static void SetLogFilter(Func<BugseeLogEvent, BugseeLogEvent?>? filter)
        {
        }

        /// <summary>Removes the log filter.</summary>
        /// <remarks>Without a native SDK: clears the stored filter. Never throws.</remarks>
        public static void ClearLogFilter()
        {
        }

        /// <summary>Sets the network event filter: it runs on every captured network event (redact or drop). Built-in redaction still applies.</summary>
        /// <param name="handler">Decides through its callback: the event to keep, or null to drop. A handler that throws, or does not answer within about nine seconds, drops the event.</param>
        /// <remarks>Without a native SDK: the filter is stored and never invoked. Never throws.</remarks>
        public static void SetNetworkEventFilter(BugseeNetworkEventFilterHandler? handler)
        {
        }

        /// <summary>Sets a synchronous network event filter: return the event to keep (you may change it), or null to drop it.</summary>
        /// <param name="filter">The filter. If it throws, the event is dropped.</param>
        /// <remarks>Without a native SDK: the filter is stored and never invoked. Never throws.</remarks>
        public static void SetNetworkEventFilter(Func<BugseeNetworkEvent, BugseeNetworkEvent?>? filter)
        {
        }

        /// <summary>Removes the network event filter.</summary>
        /// <remarks>Without a native SDK: clears the stored filter. Never throws.</remarks>
        public static void ClearNetworkEventFilter()
        {
        }

        /// <summary>
        /// Adds one captured log line (a line your own logging produced, as opposed to <c>Log</c>, which is the app's own entry). The line is
        /// stamped when it is produced, goes through the log filters, and is recorded with source "custom".
        /// </summary>
        /// <param name="tag">A short category; used on Android, dropped on iOS.</param>
        /// <param name="message">The text. Null is refused.</param>
        /// <param name="level">The level; the default is <see cref="BugseeLogLevel.Debug"/>.</param>
        /// <returns>True when the line was handed over (before launch it is kept and sent after launch); false when it was refused or dropped.</returns>
        /// <remarks>Without a native SDK: drops the line and returns false. Never throws.</remarks>
        public static bool AddLogEntry(string? tag, string? message, BugseeLogLevel level = BugseeLogLevel.Debug) => false;

        /// <summary>Adds one network event you captured yourself (a custom client). It goes through the network filter and the built-in redaction.</summary>
        /// <param name="networkEvent">The event. Null is refused.</param>
        /// <returns>True when the event was handed over; false when refused or dropped.</returns>
        /// <remarks>Without a native SDK: drops the event and returns false. Never throws.</remarks>
        public static bool AddNetworkEvent(BugseeNetworkEvent? networkEvent) => false;
    }
}
