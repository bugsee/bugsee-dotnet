using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>What the facade hands the native launch: the token and the plan already built for this platform.</summary>
    internal sealed class NativeLaunchRequest
    {
        public NativeLaunchRequest(string token, LaunchPlan plan)
        {
            Token = token;
            Plan = plan;
        }

        public string Token { get; }

        public LaunchPlan Plan { get; }
    }

    /// <summary>
    /// The seam of the lifecycle area (docs/facade/design-rules.md, "Seams"): everything the facade needs from native for
    /// launch, stop, status, lifecycle events, the Android startup hold, identity refinement, data deletion and option
    /// reads. Calls are direct and synchronous; a completion callback may run inline or later on any thread, at most once.
    /// PHASE (b) implements it on Android and iOS over the existing adapter cores; see docs/facade/p2-lifecycle.md.
    /// </summary>
    internal interface INativeLifecycle
    {
        /// <summary>False on plain net8.0 and until phase (b) implements this seam for the platform.</summary>
        bool IsAvailable { get; }

        /// <summary>Whether the Android NDK module is present (decides whether the crash-signals key is accepted).</summary>
        bool AndroidNdkPresent { get; }

        /// <summary>The native SDK version, or null when it cannot be read.</summary>
        string? NativeSdkVersion { get; }

        /// <summary>The native SDK build (Android), or null.</summary>
        string? NativeSdkBuild { get; }

        /// <summary>Idempotent. Attaches the adapter (callbacks, channel) and routes native lifecycle events to <paramref name="events"/>.</summary>
        void Start(Action<LifecycleEvent> events);

        /// <summary>The native status where the SDK can tell (Android), else null.</summary>
        SdkStatus? ReadStatus();

        /// <summary>Calls the native launch inline. <paramref name="started"/>: true = the SDK accepted it.</summary>
        void Launch(NativeLaunchRequest request, Action<bool> started);

        /// <summary>Calls the native stop inline; <paramref name="stopped"/> runs when the SDK is stopped.</summary>
        void Stop(Action stopped);

        /// <summary>
        /// Android: publishes the secure rectangles and tells the SDK the managed side is ready (<c>notifyWrapperReady</c>).
        /// True when released or nothing to release; false when it could not be done (the caller may retry). Not used on iOS.
        /// </summary>
        bool ReleaseStartupHold();

        /// <summary>Tells the wrapper channel the runtime facts (facade plan A13).</summary>
        void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context);

        /// <summary>Deletes collected data; <paramref name="completed"/> gets the success flag.</summary>
        void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed);

        /// <summary>The launch options the SDK holds (<paramref name="host"/>: the host's own), or null.</summary>
        IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host);
    }

    /// <summary>Plain net8.0, and every platform until phase (b): nothing is available, nothing is called.</summary>
    internal sealed class NeutralLifecycle : INativeLifecycle
    {
        public static NeutralLifecycle Instance { get; } = new NeutralLifecycle();

        public bool IsAvailable => false;

        public bool AndroidNdkPresent => false;

        public string? NativeSdkVersion => null;

        public string? NativeSdkBuild => null;

        public void Start(Action<LifecycleEvent> events)
        {
        }

        public SdkStatus? ReadStatus() => null;

        public void Launch(NativeLaunchRequest request, Action<bool> started) => started(false);

        public void Stop(Action stopped) => stopped();

        public bool ReleaseStartupHold() => true;

        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context)
        {
        }

        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed) => completed(false);

        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => null;
    }
}
