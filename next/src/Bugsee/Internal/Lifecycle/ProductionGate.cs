using System;
using System.Threading;

namespace BugseePlugin.Internal.Lifecycle
{
    /// <summary>
    /// The "discarding" window after a USER-initiated stop. While it is open, nothing the app records (events, traces, logs,
    /// breadcrumbs, attributes, network, exceptions, reports, spans) may be kept for a later launch or uploaded.
    ///
    /// Opens when <c>Stop</c> actually stops a running or starting SDK (<see cref="Begin"/>), closes when the next launch is
    /// accepted (<see cref="End"/>). A stop that has nothing to stop (never launched, already stopped) does not open it, and
    /// neither does a stop the SDK did on its own (a native <c>Stopped</c> event with no user stop). Items produced before the
    /// first launch are therefore still kept.
    ///
    /// Thread-safe: the flag is volatile and <see cref="Begin"/> publishes it BEFORE it runs the listeners, so a listener that
    /// takes a lock (the channel holder's) and a producer that reads the flag under that same lock can never both miss it.
    /// </summary>
    internal sealed class ProductionGate
    {
        private readonly object _gate = new object();
        private int _discarding;
        private long _discarded;
        private Action? _onBegin;

        /// <summary>True while items are discarded.</summary>
        public bool IsDiscarding => Volatile.Read(ref _discarding) != 0;

        /// <summary>How many items were refused by the facade layers while the window was open (counters only, no content).</summary>
        public long DiscardedCount => Interlocked.Read(ref _discarded);

        /// <summary>Registers a listener run (outside any gate lock) every time the window opens.</summary>
        public void OnBegin(Action listener)
        {
            if (listener == null) throw new ArgumentNullException(nameof(listener));
            lock (_gate) { _onBegin += listener; }
        }

        /// <summary>Opens the window and tells the listeners (the channel holder drops what it still queues).</summary>
        public void Begin()
        {
            Action? listeners;
            lock (_gate)
            {
                Volatile.Write(ref _discarding, 1);
                listeners = _onBegin;
            }
            if (listeners == null) return;
            foreach (var l in listeners.GetInvocationList())
            {
                try { ((Action)l)(); }
                catch (Exception) { /* a listener never breaks a stop */ }
            }
        }

        /// <summary>Closes the window: the next launch starts clean.</summary>
        public void End() => Volatile.Write(ref _discarding, 0);

        /// <summary>
        /// Asks whether the item the caller is about to record must be refused. Returns true (and counts it) while the window is open.
        /// </summary>
        public bool Refuse()
        {
            if (!IsDiscarding) return false;
            Interlocked.Increment(ref _discarded);
            return true;
        }
    }
}
