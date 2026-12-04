using System;
using BugseePlugin.Bindings.iOS;
using NativeSdk = BugseePlugin.Bindings.iOS.BugseeNative;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Exceptions;
using BugseePlugin.Internal.Lifecycle;
using ObjCRuntime;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateExceptionsNative(ref INativeExceptions? native) => native = new NativeExceptionsAdapter(
            new BugseePlugin.Platforms.Ios.IosExceptionsNative(),
            new ClrExceptionHooks(new PlatformHookRelay(new BugseePlugin.Platforms.Ios.IosUnhandledEvent())),
            new LibcProcessTerminator());
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>THIN: the two <c>Bugsee</c> exception calls (conversions only; the completion rules live in <c>NativeExceptionsAdapter</c>).</summary>
    internal sealed class IosExceptionsNative : IExceptionsNativeApi
    {
        public bool IsLaunched => IosLaunchState.IsLaunched;

        // The Objective-C calls report completion themselves, on any thread.
        public bool CompletesNatively => true;

        public void LogHandled(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool>? completion) =>
            NativeSdk.LogException(payload.Name, payload.ReasonJson, domain, skipFrames, Completion(completion));

        public void LogUnhandled(ManagedExceptionPayload payload, Action<bool>? completion) =>
            NativeSdk.LogUnhandledException(payload.Name, payload.ReasonJson, Completion(completion));

        private static BGSNetCompletionHandler? Completion(Action<bool>? completion) =>
            completion == null ? null : new BGSNetCompletionHandler(() => completion(true));
    }

    /// <summary>What the iOS seams read as "the SDK is launched": the status the lifecycle events keep (no status getter is bound).</summary>
    internal static class IosLaunchState
    {
        public static bool IsLaunched => IosPlatformHost.EnsureStarted().Channel.Status == SdkStatus.Launched;
    }

    /// <summary><c>Runtime.MarshalManagedException</c> as a platform event. Observes only: the exception mode is never changed.</summary>
    internal sealed class IosUnhandledEvent : IPlatformUnhandledEvent
    {
        private MarshalManagedExceptionHandler? _handler;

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
            Runtime.MarshalManagedException += _handler;
        }

        public void Unsubscribe()
        {
            var current = _handler;
            _handler = null;
            if (current != null)
            {
                Runtime.MarshalManagedException -= current;
            }
        }
    }
}
