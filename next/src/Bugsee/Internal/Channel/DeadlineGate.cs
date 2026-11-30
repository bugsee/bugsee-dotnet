using System;
using System.Threading;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>
    /// A once-only decision slot with an optional timer. Exactly one of "answered", "deadline", "abandoned"
    /// wins <see cref="TryFinish"/>; every later attempt loses. That is what makes a late reply harmless: it
    /// cannot win, so it cannot write anything.
    /// </summary>
    internal sealed class DeadlineGate
    {
        private int _finished;
        private IDisposable? _timer;

        public bool IsFinished => Volatile.Read(ref _finished) != 0;

        /// <summary>True for the single caller that finishes the gate. Stops the timer.</summary>
        public bool TryFinish()
        {
            if (Interlocked.CompareExchange(ref _finished, 1, 0) != 0) return false;
            var timer = Interlocked.Exchange(ref _timer, null);
            timer?.Dispose();
            return true;
        }

        /// <summary>Arms the timer. <paramref name="onDeadline"/> runs only if the deadline wins the gate.</summary>
        public void Arm(IScheduler scheduler, TimeSpan delay, Action onDeadline)
        {
            var timer = scheduler.Schedule(delay, () =>
            {
                if (TryFinish()) onDeadline();
            });
            Volatile.Write(ref _timer, timer);
            if (IsFinished)
            {
                Interlocked.Exchange(ref _timer, null)?.Dispose();
            }
        }
    }
}
