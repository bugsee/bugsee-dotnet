namespace Bugsee.Playground.Core;

/// <summary>One line of the lifecycle log.</summary>
public sealed record LifecycleEntry(DateTimeOffset At, string Text);

/// <summary>A ring buffer of lifecycle and status lines (newest first), shown on Home. Thread-safe: the SDK raises events on its own threads.</summary>
public sealed class LifecycleLog
{
    private readonly object _gate = new();
    private readonly LinkedList<LifecycleEntry> _entries = new();
    private readonly Func<DateTimeOffset> _clock;

    public LifecycleLog(int capacity = 100, Func<DateTimeOffset>? clock = null)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }
        Capacity = capacity;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    public int Capacity { get; }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>A snapshot, newest first.</summary>
    public IReadOnlyList<LifecycleEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    /// <summary>Raised after every change, possibly on a non-UI thread.</summary>
    public event EventHandler? Changed;

    public void Add(string text)
    {
        lock (_gate)
        {
            _entries.AddFirst(new LifecycleEntry(_clock(), text));
            while (_entries.Count > Capacity)
            {
                _entries.RemoveLast();
            }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
