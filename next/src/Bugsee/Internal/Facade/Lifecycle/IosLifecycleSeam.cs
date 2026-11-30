using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>The identity of the native framework bundle, as the platform reads it.</summary>
    internal readonly record struct IosFrameworkInfo(string? BundleId, string? Version);

    internal enum NativeNumberKind
    {
        Unknown,
        Bool,
        Integer,
        Floating,
    }

    /// <summary>Small pure rules the iOS platform class needs.</summary>
    internal static class IosNativeValues
    {
        /// <summary>The Objective-C type encoding of an NSNumber (<c>objCType</c>) to the managed kind to read it as.</summary>
        public static NativeNumberKind ClassifyObjCType(string? objCType)
        {
            switch (objCType)
            {
                case "B":
                case "c":
                    return NativeNumberKind.Bool;
                case "f":
                case "d":
                    return NativeNumberKind.Floating;
                case "C":
                case "s":
                case "S":
                case "i":
                case "I":
                case "l":
                case "L":
                case "q":
                case "Q":
                    return NativeNumberKind.Integer;
                default:
                    return NativeNumberKind.Unknown;
            }
        }

        /// <summary>
        /// The version of the Bugsee framework bundle, or null when the bundle that owns the class is not Bugsee's own (a statically
        /// linked SDK lives in the app's bundle, whose version is the app's).
        /// </summary>
        public static string? AcceptFrameworkVersion(IosFrameworkInfo info)
        {
            if (string.IsNullOrWhiteSpace(info.Version)) return null;
            if (info.BundleId == null || !info.BundleId.StartsWith("com.bugsee.", StringComparison.OrdinalIgnoreCase)) return null;
            return info.Version;
        }
    }

    /// <summary>
    /// The iOS lifecycle seam's logic. The platform class (Platforms/iOS/Facade/Lifecycle) derives from it and only overrides the
    /// <c>Do*</c> primitives (each one a call into <c>IosPlatformHost</c> or a type conversion). iOS has no status source, no NDK, no
    /// SDK build and no startup hold.
    /// </summary>
    internal abstract class IosLifecycleSeam : INativeLifecycle
    {
        private readonly object _gate = new object();
        private bool _subscribed;

        public abstract bool IsAvailable { get; }

        public bool AndroidNdkPresent => false;

        public string? NativeSdkVersion => IosNativeValues.AcceptFrameworkVersion(DoReadFrameworkInfo());

        public string? NativeSdkBuild => null;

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

        public SdkStatus? ReadStatus() => null;

        public void Launch(NativeLaunchRequest request, Action<bool> started)
        {
            var once = Once.Of(started);
            try
            {
                DoLaunch(new IosLaunchRequest(request.Token, request.Plan.Options, request.Plan.CrashSignals), once);
            }
            catch (Exception)
            {
                once(false);
            }
        }

        public void Stop(Action stopped) => DoStop(Once.Of(stopped));

        public bool ReleaseStartupHold() => true;

        /// <summary>The version stays the glue's compiled one, so only the build and the context cross.</summary>
        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context)
            => DoRefineIdentity(build, context.Select(p => new KeyValuePair<string, object?>(p.Key, p.Value)).ToList());

        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed)
            => DoDelete(includingIntermediate, includingBundles, Once.Of(completed));

        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => DoReadOptions(host);

        protected abstract void DoEnsureStarted();
        protected abstract void DoSubscribe(Action<LifecycleEvent> events);
        protected abstract IosFrameworkInfo DoReadFrameworkInfo();
        protected abstract void DoLaunch(IosLaunchRequest request, Action<bool> started);
        protected abstract void DoStop(Action stopped);
        protected abstract void DoRefineIdentity(string? build, IEnumerable<KeyValuePair<string, object?>> context);
        protected abstract void DoDelete(bool includingIntermediate, bool includingBundles, Action<bool> completed);
        protected abstract IReadOnlyDictionary<string, object?>? DoReadOptions(bool host);
    }
}
