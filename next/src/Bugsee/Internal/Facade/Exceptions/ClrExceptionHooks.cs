using System;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>SKELETON (red): subscribes nothing.</summary>
    internal sealed class ClrExceptionHooks : IExceptionHookSource
    {
        public ClrExceptionHooks(IExceptionHookSource? platform = null)
        {
        }

        public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which)
        {
        }

        public void Detach()
        {
        }

        internal void OnAppDomainEvent(object? sender, UnhandledExceptionEventArgs args)
        {
        }

        internal void OnUnobservedTaskEvent(object? sender, UnobservedTaskExceptionEventArgs args)
        {
        }
    }
}
