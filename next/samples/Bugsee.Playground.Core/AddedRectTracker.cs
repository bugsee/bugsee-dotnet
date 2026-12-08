namespace Bugsee.Playground.Core;

/// <summary>
/// Remembers the secure rects this tab added, so "Remove rect" can take back the most recent one and "Remove all" forgets every one.
/// Generic over the rect type so it is tested without the Bugsee types.
/// </summary>
public sealed class AddedRectTracker<T>
    where T : class
{
    private T? _last;

    public int Count => _last == null ? 0 : 1;

    public void Added(T rect) => _last = rect;

    /// <summary>The most recently added rect that is still registered, or null when there is none.</summary>
    public T? TakeLast()
    {
        var r = _last;
        _last = null;
        return r;
    }

    public void Clear() => _last = null;
}
