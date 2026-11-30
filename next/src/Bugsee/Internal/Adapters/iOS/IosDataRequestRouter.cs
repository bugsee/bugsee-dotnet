using System;
using System.Threading;
using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// Answers the SDK's <c>requestData</c> (workbook Part 7). The only type the iOS SDK sends is "vh" (view hierarchy),
    /// and it is NOT in scope for this wrapper: the answer is nil, so the SDK captures without managed data. An unknown
    /// type is answered nil too. Contract: the SDK asks on the MAIN thread and arms a 500 ms timer after we return, so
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
            _source = source ?? (() => null);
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

            try
            {
                reply(null);
            }
            catch (Exception)
            {
                // the glue guards once-only; a throwing reply must not unwind into the SDK
            }
        }
    }
}
