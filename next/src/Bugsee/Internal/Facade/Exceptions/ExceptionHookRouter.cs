using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>SKELETON (red): receives what the hooks observe and does nothing.</summary>
    internal sealed class ExceptionHookRouter : IExceptionHookSink
    {
        public ExceptionHookRouter(ExceptionService service, INativeExceptions native)
        {
        }

        public void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating)
        {
        }

        public void OnUnobservedTask(AggregateException exception)
        {
        }

        public void OnPlatformUnhandled(Exception exception, bool isTerminating)
        {
        }
    }
}
