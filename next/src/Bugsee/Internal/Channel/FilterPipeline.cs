using System;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>What happened to one item that went through <see cref="FilterPipeline{T}"/>.</summary>
    internal enum FilterOutcome
    {
        Delivered,
        DroppedByFilter,
        DroppedFilterThrew,
        DroppedDeadline,
        DroppedOverCapacity,
        DroppedDeliverThrew,

        /// <summary>A second or late decision arrived. It was ignored; nothing was written.</summary>
        LateReplyIgnored,
    }

    /// <summary>
    /// A managed filter. Decide asynchronously: call <paramref name="decide"/> with the (possibly changed) item to
    /// keep it, or with null to drop it. Only the first decision counts. Not calling it at all drops the item.
    /// </summary>
    internal delegate void ManagedFilter<T>(T item, Action<T?> decide) where T : class;

    internal static class ManagedFilters
    {
        /// <summary>Adapts a synchronous filter. It runs on the calling thread; null drops.</summary>
        public static ManagedFilter<T> FromSync<T>(Func<T, T?> filter) where T : class
            => (item, decide) => decide(filter(item));

        /// <summary>
        /// Adapts a task-returning filter without ever blocking: the continuation decides. A faulted or canceled
        /// task drops the item (fail closed).
        /// </summary>
        public static ManagedFilter<T> FromTask<T>(Func<T, Task<T?>> filter) where T : class
            => (item, decide) =>
            {
                var task = filter(item);
                if (task == null) { decide(null); return; }
                task.ContinueWith(
                    t =>
                    {
                        // Observe the fault so it never reaches TaskScheduler.UnobservedTaskException (1.6, 5.4.2).
                        T? result = null;
                        if (t.IsFaulted) { _ = t.Exception; }
                        else if (t.Status == TaskStatus.RanToCompletion) { result = t.Result; }
                        try { decide(result); } catch (Exception) { }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            };
    }

    /// <summary>
    /// Runs the wrapper's managed filter BEFORE an item is submitted (Flutter style); the native filter still
    /// runs afterwards because the submit passes requiresFiltering = true.
    ///
    /// Guarantees (workbook 5.4, 5.5):
    /// - FAILS CLOSED: a filter that throws, never answers, answers after its deadline, or answers null drops
    ///   the item. The original is never passed on instead (5.5.5).
    /// - The filter runs on the CALLING thread and the call returns as soon as the filter returned: the
    ///   pipeline never waits for a decision (5.4.1). The deliver callback runs on whichever thread decided.
    /// - No lock is taken while the filter or the deliver callback runs (5.4.1); only atomics are used.
    /// - A throwing filter is guarded (5.4.2) and nothing about the exception is kept (1.6).
    /// - A reply after the deadline (or a second reply) is ignored and reported as <see cref="FilterOutcome.LateReplyIgnored"/>.
    /// - At most <c>maxPending</c> undecided items; beyond that new items are dropped (fail closed, bounded memory).
    /// - Items with no deadline (Android breadcrumbs, see <see cref="FilterDeadlinePolicy"/>) are abandoned after
    ///   <c>abandonAfter</c> so a never-answering filter cannot pin memory forever; abandoning drops the item.
    /// </summary>
    internal sealed class FilterPipeline<T> where T : class
    {
        private readonly IScheduler _scheduler;
        private readonly Action<FilterOutcome>? _observer;
        private readonly int _maxPending;
        private readonly TimeSpan _abandonAfter;
        private int _pending;

        public FilterPipeline(
            IScheduler scheduler,
            Action<FilterOutcome>? observer = null,
            int maxPending = 256,
            TimeSpan? abandonAfter = null)
        {
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _observer = observer;
            _maxPending = maxPending;
            _abandonAfter = abandonAfter ?? TimeSpan.FromMinutes(5);
        }

        public int PendingCount => Volatile.Read(ref _pending);

        /// <summary>Runs <paramref name="filter"/> on the calling thread and delivers the decision. <paramref name="deadline"/> comes from <see cref="FilterDeadlinePolicy.For"/>; null means no deadline, abandon later.</summary>
        public void Run(T item, ManagedFilter<T> filter, Action<T> deliver, TimeSpan? deadline)
        {
            if (filter == null) throw new ArgumentNullException(nameof(filter));
            if (deliver == null) throw new ArgumentNullException(nameof(deliver));

            if (Interlocked.Increment(ref _pending) > _maxPending)
            {
                Interlocked.Decrement(ref _pending);
                Report(FilterOutcome.DroppedOverCapacity);
                return;
            }

            var gate = new DeadlineGate();
            gate.Arm(_scheduler, deadline ?? _abandonAfter, () =>
            {
                Interlocked.Decrement(ref _pending);
                Report(FilterOutcome.DroppedDeadline);
            });

            void Decide(T? result)
            {
                if (!gate.TryFinish())
                {
                    Report(FilterOutcome.LateReplyIgnored);
                    return;
                }
                Interlocked.Decrement(ref _pending);
                if (result == null)
                {
                    Report(FilterOutcome.DroppedByFilter);
                    return;
                }
                try { deliver(result); }
                catch (Exception) { Report(FilterOutcome.DroppedDeliverThrew); return; }
                Report(FilterOutcome.Delivered);
            }

            try { filter(item, Decide); }
            catch (Exception)
            {
                if (gate.TryFinish())
                {
                    Interlocked.Decrement(ref _pending);
                    Report(FilterOutcome.DroppedFilterThrew);
                }
            }
        }

        private void Report(FilterOutcome outcome)
        {
            try { _observer?.Invoke(outcome); }
            catch (Exception) { /* an observer must never break submission */ }
        }
    }
}
