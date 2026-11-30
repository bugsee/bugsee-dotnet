using System;
using System.Threading;
using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// The process-wide slot the router reads when it was built without an explicit source (as <c>IosAdapterCore</c> builds it). The
    /// view-hierarchy hub fills it, so the iOS router needs no change in the lifecycle files (request to P2 in docs/facade/p6-ui-requests.md).
    /// </summary>
    internal static class IosViewHierarchySlot
    {
        private static IViewHierarchySource? s_source;

        public static IViewHierarchySource? Current => System.Threading.Volatile.Read(ref s_source);

        public static void Set(IViewHierarchySource? source) => System.Threading.Volatile.Write(ref s_source, source);
    }

    /// <summary>
    /// Answers the SDK's <c>requestData</c> (workbook Part 7). The only type the iOS SDK sends is "vh" (view hierarchy),
    /// and it is answered by the managed view-hierarchy source when one is registered (nil when none is, so the SDK captures
    /// without managed data). An unknown type is answered nil. Contract: the SDK asks on the MAIN thread and arms a 500 ms timer after we return, so
    /// the reply is given INLINE, exactly once, with no hop, no wait and no allocation of work for another thread. A reply
    /// callback that throws is swallowed (nothing from it is kept).
    /// </summary>
    internal sealed class IosDataRequestRouter
    {
        /// <summary>BGSManagedHierarchyDataType (BGSCaptureDataProviderViewHierarchy.m:24).</summary>
        public const string ViewHierarchyType = "vh";

        private readonly Func<IViewHierarchySource?> _source;
        private long _viewHierarchyRequests;
        private long _unknownRequests;

        public IosDataRequestRouter(Func<IViewHierarchySource?>? source = null)
        {
            _source = source ?? (() => IosViewHierarchySlot.Current);
        }

        public long ViewHierarchyRequestCount => Interlocked.Read(ref _viewHierarchyRequests);
        public long UnknownRequestCount => Interlocked.Read(ref _unknownRequests);

        public void Handle(string? dataType, Action<string?> reply)
        {
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (string.Equals(dataType, ViewHierarchyType, StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _viewHierarchyRequests);
            }
            else
            {
                Interlocked.Increment(ref _unknownRequests);
            }

            var once = new Once(reply);
            IViewHierarchySource? source = null;
            if (string.Equals(dataType, ViewHierarchyType, StringComparison.Ordinal))
            {
                try
                {
                    source = _source();
                }
                catch (Exception)
                {
                    // a broken factory answers nil
                }
            }

            if (source == null)
            {
                once.Reply(null);
                return;
            }

            try
            {
                // Inline, on the caller's (main) thread: no hop, no wait, no timer. A source that answers later is forwarded once;
                // the SDK's own 500 ms timer covers a source that never answers.
                source.Capture(once.Reply);
            }
            catch (Exception)
            {
                once.Reply(null);
            }
        }

        private sealed class Once
        {
            private readonly Action<string?> _reply;
            private int _done;

            public Once(Action<string?> reply) => _reply = reply;

            public void Reply(string? data)
            {
                if (Interlocked.Exchange(ref _done, 1) != 0)
                {
                    return;
                }
                try
                {
                    _reply(data);
                }
                catch (Exception)
                {
                    // the glue guards once-only; a throwing reply must not unwind into the SDK
                }
            }
        }
    }
}
