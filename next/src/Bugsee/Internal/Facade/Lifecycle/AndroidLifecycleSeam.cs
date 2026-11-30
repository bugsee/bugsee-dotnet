using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>
    /// The Android lifecycle seam's logic. The platform class (Platforms/Android/Facade/Lifecycle) derives from it and only
    /// overrides the <c>Do*</c> primitives, each one native call or type conversion, plus <see cref="IsAvailable"/> and
    /// <see cref="ReleaseStartupHold"/> (the pairing guard reads those two in the platform source). Throws other than from the
    /// launch path propagate: the lifecycle controller wraps every seam call. Completions run at most once and never throw
    /// into the SDK thread.
    /// </summary>
    internal abstract class AndroidLifecycleSeam : INativeLifecycle
    {
        private readonly object _gate = new object();
        private bool _subscribed;

        public abstract bool IsAvailable { get; }

        public bool AndroidNdkPresent => DoProbeNdk();

        public string? NativeSdkVersion => NullIfBlank(DoReadSdkVersion());

        public string? NativeSdkBuild => NullIfBlank(DoReadSdkBuild());

        /// <summary>Subscribes once (before the adapter starts, so no event is missed), then starts the adapter (idempotent, retried on a later call).</summary>
        public void Start(Action<LifecycleEvent> events)
        {
            bool subscribe;
            lock (_gate)
            {
                subscribe = !_subscribed;
                _subscribed = true;
            }
            if (subscribe) DoSubscribe(events);
            DoEnsureStarted();
        }

        public SdkStatus? ReadStatus() => AndroidStatusSeeder.FromNativeName(DoReadStatusName());

        public void Launch(NativeLaunchRequest request, Action<bool> started)
        {
            var once = Once.Of(started);
            try
            {
                var conversion = AndroidLaunchOptionConverter.Convert(request.Plan.Options);
                DoLaunch(request.Token, conversion.Options, once);
            }
            catch (Exception)
            {
                // Nothing of the exception is kept: it may carry option values.
                once(false);
            }
        }

        public void Stop(Action stopped) => DoStop(Once.Of(stopped));

        public abstract bool ReleaseStartupHold();

        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context)
            => DoRefineIdentity(version, build, context.Select(p => new KeyValuePair<string, object?>(p.Key, p.Value)).ToList());

        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed)
            => DoDelete(includingIntermediate, includingBundles, Once.Of(completed));

        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => DoReadOptions(host);

        protected abstract void DoEnsureStarted();
        protected abstract void DoSubscribe(Action<LifecycleEvent> events);
        protected abstract string? DoReadStatusName();
        protected abstract bool DoProbeNdk();
        protected abstract string? DoReadSdkVersion();
        protected abstract string? DoReadSdkBuild();
        protected abstract void DoLaunch(string token, IReadOnlyList<AndroidNativeOption> options, Action<bool> started);
        protected abstract void DoStop(Action stopped);
        protected abstract void DoRefineIdentity(string version, string? build, IEnumerable<KeyValuePair<string, object?>> context);
        protected abstract void DoDelete(bool includingIntermediate, bool includingBundles, Action<bool> completed);
        protected abstract IReadOnlyDictionary<string, object?>? DoReadOptions(bool host);

        private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>Completion wrappers shared by the platform seams: at most once, never throwing into the native thread.</summary>
    internal static class Once
    {
        public static Action<bool> Of(Action<bool> callback)
        {
            var done = 0;
            return value =>
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                try { callback(value); }
                catch (Exception) { /* a caller's callback never unwinds into the SDK thread */ }
            };
        }

        public static Action Of(Action callback)
        {
            var done = 0;
            return () =>
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                try { callback(); }
                catch (Exception) { }
            };
        }
    }
}
