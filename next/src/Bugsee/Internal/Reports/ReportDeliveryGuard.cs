using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Reports;

internal enum DeliveryOutcome
{
    /// <summary>The work ran and completed now.</summary>
    Applied = 0,
    /// <summary>This report key was already applied; nothing ran.</summary>
    AlreadyApplied,
    /// <summary>Another delivery of the same key is running right now; nothing ran.</summary>
    InProgress,
    /// <summary>The work threw; the key stays eligible so a re-delivery retries it.</summary>
    Faulted,
}

/// <summary>
/// onAfter is AT LEAST ONCE (workbook 8.2.2; onBefore is at most once and may be skipped), so enrichment must be
/// idempotent per report. The adapter supplies an opaque key that is stable across deliveries of the same report
/// (a report id, or a handle identity); this guard runs the work for a key at most once successfully, skips
/// duplicates, lets a faulted attempt retry, and forgets the oldest applied keys beyond its capacity so it cannot
/// grow without bound in a long-lived process. Not public API; the facade will hide it.
/// </summary>
internal sealed class ReportDeliveryGuard
{
    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly HashSet<string> _applied = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);

    public ReportDeliveryGuard(int capacity = 256)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
    }

    public DeliveryOutcome Run(string key, Action work)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (work == null) throw new ArgumentNullException(nameof(work));

        lock (_gate)
        {
            if (_applied.Contains(key))
            {
                return DeliveryOutcome.AlreadyApplied;
            }
            if (!_running.Add(key))
            {
                return DeliveryOutcome.InProgress;
            }
        }

        var ok = false;
        try
        {
            work();
            ok = true;
        }
        catch (Exception)
        {
            return DeliveryOutcome.Faulted;
        }
        finally
        {
            lock (_gate)
            {
                _running.Remove(key);
                if (ok)
                {
                    _applied.Add(key);
                    _order.Enqueue(key);
                    while (_order.Count > _capacity)
                    {
                        _applied.Remove(_order.Dequeue());
                    }
                }
            }
        }
        return DeliveryOutcome.Applied;
    }

    /// <summary>
    /// Two-phase variant for work that finishes asynchronously: claims the key now, and the caller marks it applied
    /// only when the work really completed (<see cref="DeliveryTicket.Succeed"/>) or releases it
    /// (<see cref="DeliveryTicket.Abandon"/>) so a re-delivery retries. <paramref name="ticket"/> is non-null only for
    /// <see cref="DeliveryOutcome.Applied"/>, which here means "claimed, you own it".
    /// </summary>
    public DeliveryOutcome Begin(string key, out DeliveryTicket? ticket)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        ticket = null;
        lock (_gate)
        {
            if (_applied.Contains(key)) return DeliveryOutcome.AlreadyApplied;
            if (!_running.Add(key)) return DeliveryOutcome.InProgress;
        }
        ticket = new DeliveryTicket(this, key);
        return DeliveryOutcome.Applied;
    }

    private void Finish(string key, bool ok)
    {
        lock (_gate)
        {
            _running.Remove(key);
            if (!ok) return;
            _applied.Add(key);
            _order.Enqueue(key);
            while (_order.Count > _capacity)
            {
                _applied.Remove(_order.Dequeue());
            }
        }
    }

    /// <summary>One claim on a key; the first of Succeed/Abandon wins, later calls do nothing.</summary>
    internal sealed class DeliveryTicket
    {
        private readonly ReportDeliveryGuard _owner;
        private readonly string _key;
        private int _done;

        internal DeliveryTicket(ReportDeliveryGuard owner, string key)
        {
            _owner = owner;
            _key = key;
        }

        public void Succeed() { if (System.Threading.Interlocked.Exchange(ref _done, 1) == 0) _owner.Finish(_key, true); }

        public void Abandon() { if (System.Threading.Interlocked.Exchange(ref _done, 1) == 0) _owner.Finish(_key, false); }
    }

    public bool HasApplied(string key)
    {
        lock (_gate)
        {
            return _applied.Contains(key);
        }
    }
}
