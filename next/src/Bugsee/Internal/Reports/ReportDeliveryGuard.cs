using System;
using System.Collections.Generic;

namespace Bugsee.Internal.Reports;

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

    public bool HasApplied(string key)
    {
        lock (_gate)
        {
            return _applied.Contains(key);
        }
    }
}
