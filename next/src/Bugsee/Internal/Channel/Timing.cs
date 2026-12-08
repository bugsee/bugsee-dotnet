using System;
using System.Diagnostics;
using System.Threading;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>
    /// A monotonic millisecond reading used for deadlines, echo credit expiry, and to measure an
    /// item's age when no SDK clock was readable at production (<c>SdkClock.ConvertAtSend</c>). Only the age is
    /// used: a managed reading is never sent as a timestamp. Stamps come from the SDK clock
    /// (<see cref="IWrapperChannel.CurrentTimeMillis"/>), workbook 5.2.5.
    /// </summary>
    internal interface IClock
    {
        long NowMs { get; }
    }

    /// <summary>Runs the callback once after the delay unless the returned handle is disposed first.</summary>
    internal interface IScheduler
    {
        IDisposable Schedule(TimeSpan delay, Action callback);
    }

    /// <summary>Production implementation of both, on <see cref="Stopwatch"/> and <see cref="Timer"/>.</summary>
    internal sealed class SystemTimeSource : IClock, IScheduler
    {
        public static readonly SystemTimeSource Instance = new SystemTimeSource();

        public long NowMs => (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);

        public IDisposable Schedule(TimeSpan delay, Action callback)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            Timer? timer = null;
            timer = new Timer(_ =>
            {
                try { callback(); }
                finally { timer?.Dispose(); }
            }, null, delay, Timeout.InfiniteTimeSpan);
            return timer;
        }
    }
}
