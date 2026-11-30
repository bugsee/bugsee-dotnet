using System;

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
        public PlatformHookRelay(IPlatformUnhandledEvent source)
        {
            throw new NotImplementedException();
        }

        public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which) => throw new NotImplementedException();

        public void Detach() => throw new NotImplementedException();
    }
}
