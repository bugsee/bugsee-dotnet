using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>Plain net8.0 (documented neutral behavior, design rule 9): nothing is recorded, every call answers false, no hook is installed and nothing is aborted.</summary>
    internal sealed class NeutralExceptions : INativeExceptions
    {
        public static NeutralExceptions Instance { get; } = new NeutralExceptions();

        public bool IsRunning => false;

        public void LogException(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool> completion) => completion(false);

        public void LogUnhandledException(ManagedExceptionPayload payload, bool processIsTerminating, Action<bool> completion) => completion(false);

        public IExceptionHookSource Hooks => NoHooks.Instance;

        public IProcessTerminator Terminator => NoTerminator.Instance;

        private sealed class NoHooks : IExceptionHookSource
        {
            public static NoHooks Instance { get; } = new NoHooks();

            public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which)
            {
            }

            public void Detach()
            {
            }
        }

        private sealed class NoTerminator : IProcessTerminator
        {
            public static NoTerminator Instance { get; } = new NoTerminator();

            public void Abort()
            {
            }
        }
    }
}
