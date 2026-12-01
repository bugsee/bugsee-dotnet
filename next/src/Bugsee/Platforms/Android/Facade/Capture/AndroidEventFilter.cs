using System;
using Android.Runtime;
using Com.Bugsee.Library.Contracts.Common;
using Com.Bugsee.Library.Contracts.Exchange;

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// The Java <c>EventFilter</c> the SDK calls: hands the event (as the Java object) and the decision callback to the handler.
    /// The SDK's generic parameters are erased, so one proxy class serves all three filters. Runs on the SDK's thread, inline.
    /// </summary>
    internal sealed class AndroidEventFilter : Java.Lang.Object, IEventFilter
    {
        private readonly Action<Java.Lang.Object, ICallback1> _handler;

        public AndroidEventFilter(Action<Java.Lang.Object, ICallback1> handler)
        {
            _handler = handler;
        }

        public void Filter(Java.Lang.Object p0, ICallback1 p1) => _handler(p0, p1);
    }
}
