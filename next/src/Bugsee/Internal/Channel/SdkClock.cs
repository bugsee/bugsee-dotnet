using System;

namespace BugseePlugin.Internal.Channel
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
        /// The stamp to take when an item is PRODUCED (5.2.5): the SDK clock when it is readable, else -1
        /// (TIMESTAMP_NOW). <paramref name="producedAtMs"/> is ALWAYS the managed monotonic reading at production
        /// (<see cref="IClock"/>); the caller keeps it on the item so that a line produced before any channel exists
        /// (early host console output, before <c>setWrapper</c> delivered one) is converted at send time by
        /// <see cref="ConvertAtSend"/> instead of landing at the instant of the flush. Never a made-up wall time (5.2.8).
        /// </summary>
        public static long StampAtProduction(IWrapperChannel? channel, IClock clock, out long producedAtMs)
        {
            producedAtMs = clock.NowMs;
            return TryRead(channel, out var now) ? now : ChannelConstants.TimestampNow;
        }

        /// <summary>
        /// Converts a managed production reading to the SDK clock at SEND time: sdkNow minus the managed age of the
        /// item (both read now, so it is right even if the SDK clock base is epoch-derived and the managed clock is
        /// not, and no offset is stored that could go stale when the device clock is adjusted, 5.2.5). Returns -1
        /// when there is nothing to convert or no readable SDK clock (the platform cannot supply one: the SDK
        /// stamps with its own "now", 5.2.8).
        /// </summary>
        public static long ConvertAtSend(long producedAtMs, IWrapperChannel? channel, IClock clock)
        {
            if (producedAtMs < 0 || !TryRead(channel, out var now)) return ChannelConstants.TimestampNow;
            var age = Math.Max(0, clock.NowMs - producedAtMs);
            var converted = now - age;
            return converted < 0 ? ChannelConstants.TimestampNow : converted;
        }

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
