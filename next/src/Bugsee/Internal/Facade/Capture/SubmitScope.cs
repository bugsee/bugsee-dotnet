using System;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Marks the calling thread as "the wrapper is submitting a line right now". The SDK runs its log filter on the thread that
    /// called the channel (Android sync report, "Network/log filters: invoked on the thread that called the channel"), so the
    /// native adapter can read <see cref="IsActive"/> inside the filter to tell a wrapper-submitted line (never an echo of the
    /// process output, exempt from the echo drop) from one the SDK captured itself. If the SDK filters on another thread the
    /// flag is simply false there; that case is unverified on a device (docs/facade/capture.md).
    /// </summary>
    internal static class SubmitScope
    {
        [ThreadStatic]
        private static int s_depth;

        public static bool IsActive => s_depth > 0;

        public static Token Enter()
        {
            s_depth++;
            return default;
        }

        internal readonly struct Token : IDisposable
        {
            public void Dispose()
            {
                if (s_depth > 0) s_depth--;
            }
        }
    }
}
