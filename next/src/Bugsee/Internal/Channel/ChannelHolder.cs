using System;
using System.Collections.Generic;
using System.Threading;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Channel
{
    internal enum SubmissionKind
    {
        Log = 0,
        Breadcrumb = 1,
        Network = 2,
    }

    /// <summary>Runs backlog drain work off the producer and lifecycle threads.</summary>
    internal interface IBacklogScheduler
    {
        void Post(Action work);
    }

    /// <summary>Production scheduler: the thread pool.</summary>
    internal sealed class ThreadPoolBacklogScheduler : IBacklogScheduler
    {
        public static readonly ThreadPoolBacklogScheduler Instance = new ThreadPoolBacklogScheduler();

        public void Post(Action work) => ThreadPool.UnsafeQueueUserWorkItem(_ => work(), null);
    }

    /// <summary>
    /// Stores the LATEST native channel and is the single gate every submission passes through.
    ///
    /// Rules it keeps:
    /// - A new channel always REPLACES the stored one (5.1, the superseded-channel trap): a new wrapper
    ///   instance retires the old channel, which then silently drops everything.
    /// - <see cref="OnChannelAvailable"/> only stores and returns. It takes no lock and sends nothing: it
    ///   runs inside native <c>setWrapper</c>, under the native registration lock (5.1.1).
    /// - Buffered items are flushed only after <c>setWrapper</c> returned: the adapter wraps the call in
    ///   <see cref="EnterRegistration"/>; sending is suspended while any registration is open and resumes
    ///   when the last one is disposed.
    /// - No lock is ever held while the native channel is called (5.4.1): the native side may run the
    ///   customer's filter on this thread. An item that is deliverable now, with no older backlog of its kind,
    ///   is sent inline on the producer's thread. Only items that cannot go yet are queued. The backlog is NEVER
    ///   drained on a producer or lifecycle thread: <see cref="Submit"/>, <see cref="SetStatus"/> and registration
    ///   dispose only ask the <see cref="IBacklogScheduler"/> for a drain job. At most one job exists at a time (so
    ///   FIFO per kind holds); each job sends a bounded slice and reschedules itself while eligible work remains.
    ///   Items are therefore sent on the scheduler's thread (the thread pool), not the producer's.
    /// - A send that throws drops that item and nothing else; no message is kept (1.6).
    /// - Network events on iOS are held until Launched (5.3.3), per <see cref="ChannelPlatformFacts"/>.
    /// </summary>
    internal sealed class ChannelHolder
    {
        private const int KindCount = 3;

        private readonly object _gate = new object();
        private readonly Queue<Action<IWrapperChannel>>[] _queues =
        {
            new Queue<Action<IWrapperChannel>>(),
            new Queue<Action<IWrapperChannel>>(),
            new Queue<Action<IWrapperChannel>>(),
        };
        private readonly long[] _dropped = new long[KindCount];
        private readonly int _maxBufferedPerKind;

        private IWrapperChannel? _channel;
        private int _status; // SdkStatus, guarded by _gate for writes, volatile reads
        private int _registering;
        private readonly bool[] _backlogInFlight = new bool[KindCount];
        private long _sendFailures;
        private ProductionGate? _production;
        private readonly long[] _discardedAfterStop = new long[KindCount];

        public ChannelHolder(int maxBufferedPerKind = 1000, IBacklogScheduler? scheduler = null, int sliceSize = 32)
        {
            if (maxBufferedPerKind < 1) throw new ArgumentOutOfRangeException(nameof(maxBufferedPerKind));
            if (sliceSize < 1) throw new ArgumentOutOfRangeException(nameof(sliceSize));
            _maxBufferedPerKind = maxBufferedPerKind;
            _scheduler = scheduler ?? ThreadPoolBacklogScheduler.Instance;
            _sliceSize = sliceSize;
        }

        private readonly IBacklogScheduler _scheduler;
        private readonly int _sliceSize;
        private bool _drainScheduled;

        /// <summary>The latest channel, or null if none arrived yet (or it was cleared).</summary>
        public IWrapperChannel? Current => Volatile.Read(ref _channel);

        public SdkStatus Status => (SdkStatus)Volatile.Read(ref _status);

        /// <summary>
        /// Items thrown away for this kind: queue overflow (oldest first). Items produced before the first launch are
        /// kept; items produced after a USER stop are not (see <see cref="DiscardedAfterStopCount"/>).
        /// </summary>
        public long DroppedCount(SubmissionKind kind) => Interlocked.Read(ref _dropped[(int)kind]);

        /// <summary>
        /// Items discarded because the user stopped the SDK: produced after the stop, or still queued when it happened.
        /// Counted per kind, never kept.
        /// </summary>
        public long DiscardedAfterStopCount(SubmissionKind kind) => Interlocked.Read(ref _discardedAfterStop[(int)kind]);

        /// <summary>
        /// Connects the holder to the facade's "user stopped" window (<see cref="ProductionGate"/>). While it is open every
        /// <see cref="Submit"/> is discarded, and when it opens whatever is still queued is dropped: the native stop ends the
        /// session those items belong to, so they must not reach a later launch. The check and the enqueue happen under the
        /// holder's lock, and the drop takes the same lock after the flag was published, so a producer racing the stop either
        /// is dropped here or is cleared by the drop; nothing can slip into the queue afterwards.
        /// </summary>
        public void AttachProductionGate(ProductionGate gate)
        {
            if (gate == null) throw new ArgumentNullException(nameof(gate));
            if (ReferenceEquals(Interlocked.Exchange(ref _production, gate), gate)) return;
            gate.OnBegin(DropQueuedAfterStop);
            if (gate.IsDiscarding) DropQueuedAfterStop();
        }

        private void DropQueuedAfterStop()
        {
            lock (_gate)
            {
                for (var i = 0; i < KindCount; i++)
                {
                    var n = _queues[i].Count;
                    if (n == 0) continue;
                    _queues[i].Clear();
                    _discardedAfterStop[i] += n;
                }
            }
        }

        /// <summary>Sends that threw. The item is gone; the exception is not kept.</summary>
        public long SendFailureCount => Interlocked.Read(ref _sendFailures);

        public int BufferedCount(SubmissionKind kind)
        {
            lock (_gate) { return _queues[(int)kind].Count; }
        }

        /// <summary>
        /// The body of the native <c>onWrapperChannelAvailable</c>. Stores the channel (always replacing) and
        /// returns. Never call anything else from the callback.
        /// </summary>
        public void OnChannelAvailable(IWrapperChannel channel)
        {
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            Volatile.Write(ref _channel, channel);
        }

        /// <summary>
        /// The adapter's <c>setWrapper(null)</c> (5.1.3 recovery path): forget the channel. Buffered items stay.
        /// </summary>
        public void OnWrapperCleared() => Volatile.Write(ref _channel, null);

        /// <summary>
        /// Wrap the native <c>setWrapper</c> call: <c>using (holder.EnterRegistration()) { SetWrapper(w); }</c>.
        /// Nothing is sent until the call returned; disposing the last open scope flushes (5.1.1).
        /// </summary>
        public IDisposable EnterRegistration()
        {
            Interlocked.Increment(ref _registering);
            return new RegistrationScope(this);
        }

        /// <summary>Feeds a lifecycle event (4.6). Only the four transitions change the status.</summary>
        public void OnLifecycle(LifecycleEvent lifecycleEvent)
        {
            if (lifecycleEvent == null) throw new ArgumentNullException(nameof(lifecycleEvent));
            if (lifecycleEvent.StatusChange.HasValue) SetStatus(lifecycleEvent.StatusChange.Value);
        }

        /// <summary>
        /// Seeds or sets the status (for the managed layer that started after the SDK already launched and
        /// missed the event, 4.4).
        /// </summary>
        public void SetStatus(SdkStatus status)
        {
            lock (_gate) { Volatile.Write(ref _status, (int)status); }
            RequestDrain();
        }

        /// <summary>Send what is buffered and eligible. Deferred while a registration is open.</summary>
        public void Flush() => RequestDrain();

        /// <summary>
        /// Hand one item over. <paramref name="send"/> is invoked with the channel current at SEND time (never the
        /// one current at production time) so a replaced channel is always the one used.
        /// </summary>
        public void Submit(SubmissionKind kind, Action<IWrapperChannel> send)
        {
            if (send == null) throw new ArgumentNullException(nameof(send));
            IWrapperChannel? inline = null;
            lock (_gate)
            {
                var status = (SdkStatus)_status;
                var queue = _queues[(int)kind];
                var channel = Volatile.Read(ref _channel);
                if (Volatile.Read(ref _production)?.IsDiscarding == true)
                {
                    // Produced after a user stop: never queued, never sent (see ProductionGate).
                    _discardedAfterStop[(int)kind]++;
                    return;
                }
                if (queue.Count == 0 && !_backlogInFlight[(int)kind] && channel != null
                    && Volatile.Read(ref _registering) == 0 && Accepts(kind, status, channel))
                {
                    inline = channel;
                }
                else if (queue.Count >= _maxBufferedPerKind)
                {
                    queue.Dequeue();
                    _dropped[(int)kind]++;
                }
                if (inline == null) queue.Enqueue(send);
            }
            if (inline != null)
            {
                // Deliverable and nothing older of this kind pending: send on the PRODUCER's thread, no lock held,
                // not on the backlog drain job. Program order per thread holds and the native filter runs on the caller (5.4, 5.6).
                try { send(inline); }
                catch (Exception) { Interlocked.Increment(ref _sendFailures); }
                return;
            }
            RequestDrain();
        }

        private void RequestDrain()
        {
            lock (_gate)
            {
                if (_drainScheduled || !HasEligibleWork()) return;
                _drainScheduled = true;
            }
            try { _scheduler.Post(DrainSlice); }
            catch (Exception)
            {
                lock (_gate) { _drainScheduled = false; }
            }
        }

        // Caller holds _gate.
        private bool HasEligibleWork()
        {
            if (Volatile.Read(ref _registering) != 0) return false;
            var channel = Volatile.Read(ref _channel);
            if (channel == null) return false;
            for (var i = 0; i < KindCount; i++)
            {
                if (_queues[i].Count > 0 && Accepts((SubmissionKind)i, (SdkStatus)_status, channel)) return true;
            }
            return false;
        }

        /// <summary>One bounded slice on the scheduler's thread. The only place a backlog item is sent.</summary>
        private void DrainSlice()
        {
            var lastKind = -1;
            for (var sent = 0; ; sent++)
            {
                Action<IWrapperChannel>? next = null;
                IWrapperChannel? channel = null;
                var nextKind = -1;
                var more = false;
                lock (_gate)
                {
                    if (lastKind >= 0) _backlogInFlight[lastKind] = false;
                    lastKind = -1;
                    if (sent < _sliceSize && Volatile.Read(ref _registering) == 0)
                    {
                        channel = Volatile.Read(ref _channel);
                        if (channel != null)
                        {
                            for (var i = 0; i < KindCount && next == null; i++)
                            {
                                if (_queues[i].Count > 0 && Accepts((SubmissionKind)i, (SdkStatus)_status, channel))
                                {
                                    next = _queues[i].Dequeue();
                                    nextKind = i;
                                    _backlogInFlight[i] = true;
                                }
                            }
                        }
                    }
                    if (next == null)
                    {
                        more = HasEligibleWork();
                        if (!more) _drainScheduled = false;
                    }
                }

                if (next == null)
                {
                    if (more)
                    {
                        try { _scheduler.Post(DrainSlice); }
                        catch (Exception) { lock (_gate) { _drainScheduled = false; } }
                    }
                    return;
                }
                lastKind = nextKind;
                try { next(channel!); }
                catch (Exception) { Interlocked.Increment(ref _sendFailures); }
            }
        }

        private static bool Accepts(SubmissionKind kind, SdkStatus status, IWrapperChannel channel)
        {
            switch (status)
            {
                case SdkStatus.Launched:
                    return true;
                case SdkStatus.Launching:
                    // iOS accepts log and breadcrumbs here but drops network events (5.3.3).
                    return kind != SubmissionKind.Network || !channel.Platform.HoldsNetworkUntilLaunched;
                default:
                    return false;
            }
        }

        private sealed class RegistrationScope : IDisposable
        {
            private ChannelHolder? _owner;

            public RegistrationScope(ChannelHolder owner) { _owner = owner; }

            public void Dispose()
            {
                var owner = Interlocked.Exchange(ref _owner, null);
                if (owner == null) return;
                Interlocked.Decrement(ref owner._registering);
                owner.RequestDrain();
            }
        }
    }
}
