using System;

namespace Bugsee.Internal.Channel
{
    /// <summary>
    /// Timestamp helpers (workbook 5.2.5 to 5.2.8). Every time that reaches the SDK is on the SDK clock
    /// (<see cref="IWrapperChannel.CurrentTimeMillis"/>) or is a sentinel. This code never reads a system
    /// wall clock: a Date-now style value is on a different base on Android (it can be in the future or before
    /// the session) and is exactly what this layer exists to avoid. A test scans the sources for that.
    /// </summary>
    internal static class SdkClock
    {
        public static bool HasClock(IWrapperChannel? channel)
            => channel != null && (channel.Capabilities & ChannelCapabilities.CurrentTimeMillis) != 0;

        /// <summary>The SDK's now, or false when the channel is missing, too old, or its clock threw or answered with a negative.</summary>
        public static bool TryRead(IWrapperChannel? channel, out long nowMillis)
        {
            nowMillis = 0;
            if (!HasClock(channel)) return false;
            try
            {
                var value = channel!.CurrentTimeMillis();
                if (value < 0) return false;
                nowMillis = value;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The stamp to take when an item is PRODUCED (5.2.5): the SDK clock, or -1 (TIMESTAMP_NOW) when there is
        /// no channel yet or it cannot be read. Never a made-up time (5.2.8).
        /// </summary>
        public static long StampAtProduction(IWrapperChannel? channel)
            => TryRead(channel, out var now) ? now : ChannelConstants.TimestampNow;

        /// <summary>
        /// A time a caller supplied (it must already be on the SDK clock). Null, NaN, infinite, negative or out of
        /// the 64-bit range all become -1, because a runtime that reads an absent number as 0 would otherwise
        /// hand the SDK a real, very old time (5.2.6).
        /// </summary>
        public static long NormalizeSupplied(double? millis)
        {
            if (!millis.HasValue) return ChannelConstants.TimestampNow;
            var v = millis.Value;
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0 || v >= 9.2233720368547758E+18)
                return ChannelConstants.TimestampNow;
            return (long)Math.Floor(v);
        }
    }
}
