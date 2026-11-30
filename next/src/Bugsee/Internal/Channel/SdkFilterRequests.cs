using System;
using System.Threading;

namespace Bugsee.Internal.Channel
{
    /// <summary>
    /// Bookkeeping for the other direction: the SDK asks the wrapper's installed filter about a line, network
    /// event or breadcrumb IT captured (workbook 5.5). The adapter calls <see cref="Begin"/> when the request
    /// arrives and, when the managed answer is ready, writes it to the native entry ONLY if
    /// <see cref="Ticket.TryComplete"/> returns true.
    ///
    /// - Log and network: the ticket is forgotten at <see cref="FilterDeadlinePolicy.DefaultDeadline"/>, strictly
    ///   before the SDK's 10 s. After that <see cref="Ticket.TryComplete"/> is false: the adapter must not call the
    ///   callback (a late write to a recycled pooled entry would land on another line). Forgetting discards the
    ///   answer; it never passes the line through.
    /// - Android breadcrumbs: no timer (see <see cref="FilterDeadlinePolicy"/>). The ticket lives until answered.
    /// - At <c>maxPending</c> open tickets <see cref="Begin"/> returns null. The adapter then leaves the request
    ///   unanswered, which is a drop (fail closed), never a pass-through.
    /// </summary>
    internal sealed class SdkFilterRequests
    {
        private readonly IScheduler _scheduler;
        private readonly int _maxPending;
        private int _pending;

        public SdkFilterRequests(IScheduler scheduler, int maxPending = 1024)
        {
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _maxPending = maxPending;
        }

        public int PendingCount => Volatile.Read(ref _pending);

        public Ticket? Begin(FilterKind kind, ChannelPlatform platform)
        {
            if (Interlocked.Increment(ref _pending) > _maxPending)
            {
                Interlocked.Decrement(ref _pending);
                return null;
            }
            var ticket = new Ticket(this);
            var deadline = FilterDeadlinePolicy.For(kind, platform);
            if (deadline.HasValue)
            {
                ticket.Gate.Arm(_scheduler, deadline.Value, () => Interlocked.Decrement(ref _pending));
            }
            return ticket;
        }

        internal sealed class Ticket
        {
            private readonly SdkFilterRequests _owner;

            internal Ticket(SdkFilterRequests owner)
            {
                _owner = owner;
                Gate = new DeadlineGate();
            }

            internal DeadlineGate Gate { get; }

            /// <summary>True exactly once, and only while the request is still remembered. False after the deadline or a first answer.</summary>
            public bool TryComplete()
            {
                if (!Gate.TryFinish()) return false;
                Interlocked.Decrement(ref _owner._pending);
                return true;
            }
        }
    }
}
