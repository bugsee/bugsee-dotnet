using System;
using System.Threading;

namespace BugseePlugin.Internal.Channel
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
    /// - At <c>maxPending</c> open tickets OF THAT KIND <see cref="Begin"/> returns null. The adapter then leaves the request
    ///   unanswered, which is a drop (fail closed), never a pass-through.
    /// </summary>
    internal sealed class SdkFilterRequests
    {
        private readonly IScheduler _scheduler;
        private readonly int _maxPending;
        private readonly int[] _pendingByKind = new int[16];
        private int _pending;

        public SdkFilterRequests(IScheduler scheduler, int maxPending = 1024)
        {
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _maxPending = maxPending;
        }

        public int PendingCount => Volatile.Read(ref _pending);

        public Ticket? Begin(FilterKind kind, ChannelPlatform platform)
        {
            // One cap per kind: a stalled breadcrumb filter (no timer on Android) must not starve log and network.
            var k = (int)kind;
            if (Interlocked.Increment(ref _pendingByKind[k]) > _maxPending)
            {
                Interlocked.Decrement(ref _pendingByKind[k]);
                return null;
            }
            Interlocked.Increment(ref _pending);
            var ticket = new Ticket(this, k);
            var deadline = FilterDeadlinePolicy.For(kind, platform);
            if (deadline.HasValue)
            {
                ticket.Gate.Arm(_scheduler, deadline.Value, () => Release(k));
            }
            return ticket;
        }

        private void Release(int k)
        {
            Interlocked.Decrement(ref _pendingByKind[k]);
            Interlocked.Decrement(ref _pending);
        }

        internal sealed class Ticket
        {
            private readonly SdkFilterRequests _owner;
            private readonly int _kind;

            internal Ticket(SdkFilterRequests owner, int kind)
            {
                _owner = owner;
                _kind = kind;
                Gate = new DeadlineGate();
            }

            internal DeadlineGate Gate { get; }

            /// <summary>True exactly once, and only while the request is still remembered. False after the deadline or a first answer.</summary>
            public bool TryComplete()
            {
                if (!Gate.TryFinish()) return false;
                _owner.Release(_kind);
                return true;
            }
        }
    }
}
