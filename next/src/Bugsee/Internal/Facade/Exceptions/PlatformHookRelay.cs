using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>The platform's own unhandled-exception event (Android <c>UnhandledExceptionRaiser</c>, iOS <c>MarshalManagedException</c>).</summary>
    internal interface IPlatformUnhandledEvent
    {
        /// <summary>Subscribes <paramref name="handler"/> (one subscription at a time).</summary>
        void Subscribe(Action<Exception> handler);

        /// <summary>Removes the subscription made by <see cref="Subscribe"/>; safe when there is none.</summary>
        void Unsubscribe();
    }

    /// <summary>
    /// The <see cref="BugseeExceptionHandlers.Platform"/> hook over a platform event: observes only (the exception travels on),
    /// never throws into the platform, and forwards as terminating because the runtime ends the process after the event.
    /// </summary>
    internal sealed class PlatformHookRelay : IExceptionHookSource
    {
        private readonly IPlatformUnhandledEvent _source;
        private readonly object _gate = new object();
        private IExceptionHookSink? _sink;
        private bool _subscribed;

        public PlatformHookRelay(IPlatformUnhandledEvent source)
        {
            _source = source;
        }

        public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which)
        {
            lock (_gate)
            {
                DetachLocked();
                if ((which & BugseeExceptionHandlers.Platform) == 0)
                {
                    return;
                }
                _sink = sink;
                _subscribed = true;
                _source.Subscribe(OnRaised);
            }
        }

        public void Detach()
        {
            lock (_gate)
            {
                DetachLocked();
            }
        }

        private void DetachLocked()
        {
            _sink = null;
            if (_subscribed)
            {
                _subscribed = false;
                _source.Unsubscribe();
            }
        }

        private void OnRaised(Exception exception)
        {
            try
            {
                IExceptionHookSink? sink;
                lock (_gate)
                {
                    sink = _sink;
                }
                sink?.OnPlatformUnhandled(exception, true);
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Platform hook", error));
            }
        }
    }
}
