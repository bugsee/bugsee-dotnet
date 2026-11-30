using System.Threading;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// The managed active span (plan section 6, question 8). The native "active span" is per thread (Android thread-local, iOS
    /// thread-local storage) and an <c>await</c> can resume on another thread, so the facade keeps the active span in an
    /// <see cref="AsyncLocal{T}"/> instead: it follows the async flow, not the thread, a child flow inherits it and a change in a
    /// child flow does not leak back. Parents are passed to native explicitly. Setting is done by a synchronous call, so the
    /// caller's own flow sees it; nothing is ever reset on finish: <see cref="Active"/> walks from the stored span to its nearest
    /// unfinished ancestor instead, which also works when the span was finished from another flow.
    /// </summary>
    internal static class SpanContext
    {
        private static readonly AsyncLocal<ManagedSpan?> Current = new AsyncLocal<ManagedSpan?>();

        public static void Set(ManagedSpan span) => Current.Value = span;

        public static ManagedSpan? Active()
        {
            var span = Current.Value;
            while (span != null && span.IsFinished)
            {
                span = span.Parent;
            }
            return span;
        }
    }
}
