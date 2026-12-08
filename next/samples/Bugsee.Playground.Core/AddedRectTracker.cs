namespace Bugsee.Playground.Core;

/// <summary>
/// Remembers the secure rects this tab added, so "Remove rect" can take back the most recent one and "Remove all" forgets every one.
/// Generic over the rect type so it is tested without the Bugsee types.
/// </summary>
public sealed class AddedRectTracker<T>
    where T : class
{
    private readonly Stack<T> _rects = new();

    public int Count => _rects.Count;

    public void Added(T rect) => _rects.Push(rect);

    /// <summary>The most recently added rect that is still registered, or null when there is none.</summary>
    public T? TakeLast()
    {
        return _rects.Count > 0 ? _rects.Pop() : null;
    }

    public void Clear() => _rects.Clear();
}
