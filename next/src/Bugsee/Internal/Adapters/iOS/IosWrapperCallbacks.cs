using System;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// The managed receiver of everything the glue's <c>BGSNetWrapperDelegate</c> forwards. It only routes; each concern
    /// has its own class and tests. Nothing here throws into native code, blocks, or hops threads.
    /// </summary>
    internal sealed class IosWrapperCallbacks : IIosWrapperCallbacks
    {
        private readonly LifecycleDispatcher _lifecycle;
        private readonly IosDataRequestRouter _data;
        private readonly IosSecureRectanglesBridge _secure;
        private readonly IosReportHandlerRouter _reports;

        public IosWrapperCallbacks(
            LifecycleDispatcher lifecycle,
            IosDataRequestRouter data,
            IosSecureRectanglesBridge secure,
            IosReportHandlerRouter reports)
        {
            _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _secure = secure ?? throw new ArgumentNullException(nameof(secure));
            _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        }

        /// <summary>The glue already stripped the prefix once; <see cref="LifecycleDispatcher"/> strips it only if it is still there.</summary>
        public void OnLifecycleEvent(string name, object? data) => _lifecycle.OnLifecycleEvent(name, data);

        public void OnRequestData(string dataType, Action<string?> reply) => _data.Handle(dataType, reply);

        public SecureRectanglesAnswer OnSecureRectangles(int display) => _secure.Get(display);

        public void OnBeforeReportCreated(IIosReportNative report, Action completion) => _reports.HandleBefore(report, completion);

        public void OnAfterReportCreated(IIosReportNative report, Action completion) => _reports.HandleAfter(report, completion);
    }
}
