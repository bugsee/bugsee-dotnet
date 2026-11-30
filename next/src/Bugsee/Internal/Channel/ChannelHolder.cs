using System;
using System.Collections.Generic;
using System.Threading;
using Bugsee.Internal.Lifecycle;

namespace Bugsee.Internal.Channel
{
    internal enum SubmissionKind
    {
        Log = 0,
        Breadcrumb = 1,
        Network = 2,
    }

    /// <summary>
    /// What to do with items produced while the SDK cannot take them: before launch, after stop, between a
    /// stop and a relaunch (workbook 5.1.4, 5.2.7). The SDK drops such calls silently, so the managed layer
    /// has to choose.
    /// </summary>
    internal enum PreLaunchPolicy
    {
        /// <summary>
        /// DEFAULT. Keep the items (they were stamped with the SDK clock when produced, 5.2.5) and submit them
        /// when the SDK accepts them. They are recorded at the session start as a burst. Early host console
        /// output is why the channel exists.
        /// </summary>
        KeepWithStamp = 0,

        /// <summary>
        /// Drop items produced while the SDK is not running, and discard anything still queued the moment
        /// <c>Launching</c> arrives, before submitting anything (5.2.7, second bullet).
        /// </summary>
        Drop = 1,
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
    ///   is sent inline on the producer's thread. Only items that cannot go yet are queued; the single drainer
    ///   flushes that backlog (FIFO per kind) on registration dispose or status change.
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
        private bool _draining;
        private readonly bool[] _backlogInFlight = new bool[KindCount];
        private long _sendFailures;

        public ChannelHolder(PreLaunchPolicy policy = PreLaunchPolicy.KeepWithStamp, int maxBufferedPerKind = 1000)
        {
            if (maxBufferedPerKind < 1) throw new ArgumentOutOfRangeException(nameof(maxBufferedPerKind));
            Policy = policy;
            _maxBufferedPerKind = maxBufferedPerKind;
        }

        public PreLaunchPolicy Policy { get; }

        /// <summary>The latest channel, or null if none arrived yet (or it was cleared).</summary>
        public IWrapperChannel? Current => Volatile.Read(ref _channel);

        public SdkStatus Status => (SdkStatus)Volatile.Read(ref _status);

        /// <summary>Items thrown away for this kind: policy drops, queue overflow (oldest first).</summary>
        public long DroppedCount(SubmissionKind kind) => Interlocked.Read(ref _dropped[(int)kind]);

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
        /// missed the event, 4.4). Entering Launching under <see cref="PreLaunchPolicy.Drop"/> discards the queue.
        /// </summary>
        public void SetStatus(SdkStatus status)
        {
            lock (_gate)
            {
                var previous = (SdkStatus)_status;
                Volatile.Write(ref _status, (int)status);
                if (status == SdkStatus.Launching && previous != SdkStatus.Launching && Policy == PreLaunchPolicy.Drop)
                {
                    for (var i = 0; i < KindCount; i++)
                    {
                        _dropped[i] += _queues[i].Count;
                        _queues[i].Clear();
                    }
                }
            }
            Pump();
        }

        /// <summary>Send what is buffered and eligible. Deferred while a registration is open.</summary>
        public void Flush() => Pump();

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
                var runningOrStarting = status == SdkStatus.Launching || status == SdkStatus.Launched;
                if (!runningOrStarting && Policy == PreLaunchPolicy.Drop)
                {
                    _dropped[(int)kind]++;
                    return;
                }

                var queue = _queues[(int)kind];
                var channel = Volatile.Read(ref _channel);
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
                // outside the drainer. Program order per thread holds and the native filter runs on the caller (5.4, 5.6).
                try { send(inline); }
                catch (Exception) { Interlocked.Increment(ref _sendFailures); }
                return;
            }
            Pump();
        }

        private void Pump()
        {
            lock (_gate)
            {
                if (_draining) return;
                _draining = true;
            }

            var lastKind = -1;
            int budget;
            lock (_gate)
            {
                budget = 0;
                for (var i = 0; i < KindCount; i++) budget += _queues[i].Count;
            }
            while (true)
            {
                Action<IWrapperChannel>? next = null;
                IWrapperChannel? channel = null;
                var nextKind = -1;
                var reschedule = false;
                lock (_gate)
                {
                    if (lastKind >= 0) _backlogInFlight[lastKind] = false;
                    lastKind = -1;
                    if (budget > 0 && Volatile.Read(ref _registering) == 0)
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
                                    budget--;
                                    _backlogInFlight[i] = true;
                                }
                            }
                        }
                    }
                    if (next == null)
                    {
                        _draining = false;
                        // Budget used up while eligible work remains (an item queued mid-send found _draining set
                        // and returned): hand the rest to a fresh pass so nothing is left without a drainer.
                        if (budget <= 0 && Volatile.Read(ref _registering) == 0)
                        {
                            var ch = Volatile.Read(ref _channel);
                            if (ch != null)
                            {
                                for (var i = 0; i < KindCount; i++)
                                {
                                    if (_queues[i].Count > 0 && Accepts((SubmissionKind)i, (SdkStatus)_status, ch))
                                    {
                                        reschedule = true;
                                        break;
                                    }
                                }
                            }
                        }
                        if (!reschedule) return;
                    }
                }

                if (reschedule)
                {
                    ThreadPool.UnsafeQueueUserWorkItem(_ => Pump(), null);
                    return;
                }
                lastKind = nextKind;
                try { next!(channel!); }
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
                owner.Pump();
            }
        }
    }
}
