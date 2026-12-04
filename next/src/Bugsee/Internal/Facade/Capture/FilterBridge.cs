using System;
using System.Threading;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Runs a managed (user) filter for a decision the NATIVE side asked for, and ALWAYS answers the native side exactly
    /// once: with the filter's decision, or with null (drop) when the filter throws, misses its deadline or the wrapper is
    /// over capacity. Fail closed, never pass the original through (workbook 5.5.5). Unlike
    /// <see cref="FilterPipeline{T}"/> (which guards a wrapper-side submit and has no one to answer) a native decision
    /// callback is released at once instead of waiting for the SDK's own 10 s timeout.
    /// The filter runs on the calling thread, no lock is held while it or the callback runs, and nothing waits for a decision.
    /// </summary>
    internal sealed class FilterBridge<T> where T : class
    {
        private static readonly TimeSpan AbandonAfter = TimeSpan.FromMinutes(5);

        private readonly IScheduler _scheduler;
        private readonly int _maxPending;
        private int _pending;

        public FilterBridge(IScheduler scheduler, int maxPending = 256)
        {
            _scheduler = scheduler;
            _maxPending = maxPending;
        }

        public int PendingCount => Volatile.Read(ref _pending);

        /// <summary>Runs the filter for one native decision. Deadline: from <see cref="FilterDeadlinePolicy.For"/>; null (Android breadcrumbs) abandons after five minutes.</summary>
        public void Run(T item, ManagedFilter<T> filter, Action<T?> decide, TimeSpan? deadline)
        {
            if (Interlocked.Increment(ref _pending) > _maxPending)
            {
                Interlocked.Decrement(ref _pending);
                Answer(decide, null);
                return;
            }

            var gate = new DeadlineGate();
            gate.Arm(_scheduler, deadline ?? AbandonAfter, () =>
            {
                Interlocked.Decrement(ref _pending);
                Answer(decide, null);
            });

            void Decide(T? result)
            {
                if (!gate.TryFinish())
                {
                    return;
                }
                Interlocked.Decrement(ref _pending);
                Answer(decide, result);
            }

            try
            {
                filter(item, Decide);
            }
            catch (Exception)
            {
                Decide(null);
            }
        }

        private static void Answer(Action<T?> decide, T? result)
        {
            try
            {
                decide(result);
            }
            catch (Exception)
            {
                // The native callback is not ours to break the filter's thread with.
            }
        }
    }
}
