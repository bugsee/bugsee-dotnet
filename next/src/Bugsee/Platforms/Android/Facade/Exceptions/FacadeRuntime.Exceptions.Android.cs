using System;
using Android.Runtime;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Exceptions;
using Com.Bugsee.Library;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateExceptionsNative(ref INativeExceptions? native) => native = new NativeExceptionsAdapter(
            new BugseePlugin.Platforms.Droid.AndroidExceptionsNative(),
            new ClrExceptionHooks(new PlatformHookRelay(new BugseePlugin.Platforms.Droid.AndroidUnhandledEvent())),
            new LibcProcessTerminator());
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>THIN: the Java carrier and the two <c>Bugsee.logException</c> calls (conversions only; the completion rules live in <c>NativeExceptionsAdapter</c>).</summary>
    internal sealed class AndroidExceptionsNative : IExceptionsNativeApi
    {
        public bool IsLaunched => NativeBugsee.Launched;

        // The Java calls have no completion; the adapter completes after the call returns.
        public bool CompletesNatively => false;

        public void LogHandled(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool>? completion)
        {
            using var carrier = new DotnetManagedException(payload.ReasonJson);
            NativeBugsee.LogException(carrier, domain, skipFrames);
        }

        public void LogUnhandled(ManagedExceptionPayload payload, Action<bool>? completion)
        {
            using var carrier = new DotnetManagedException(payload.ReasonJson);
            NativeBugsee.LogUnhandledException(carrier, null);
        }
    }

    /// <summary><c>AndroidEnvironment.UnhandledExceptionRaiser</c> as a platform event. Observes only: <c>Handled</c> is never touched.</summary>
    internal sealed class AndroidUnhandledEvent : IPlatformUnhandledEvent
    {
        private EventHandler<RaiseThrowableEventArgs>? _handler;

        public void Subscribe(Action<Exception> handler)
        {
            Unsubscribe();
            _handler = (sender, args) =>
            {
                if (args.Exception != null)
                {
                    handler(args.Exception);
                }
            };
            AndroidEnvironment.UnhandledExceptionRaiser += _handler;
        }

        public void Unsubscribe()
        {
            var current = _handler;
            _handler = null;
            if (current != null)
            {
                AndroidEnvironment.UnhandledExceptionRaiser -= current;
            }
        }
    }
}
