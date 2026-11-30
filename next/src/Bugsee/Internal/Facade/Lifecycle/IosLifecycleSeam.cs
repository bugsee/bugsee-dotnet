using System;
using System.Collections.Generic;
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

    /// <summary>Small pure rules the iOS platform class needs. Not implemented yet.</summary>
    internal static class IosNativeValues
    {
        public static NativeNumberKind ClassifyObjCType(string? objCType) => NativeNumberKind.Unknown;

        public static string? AcceptFrameworkVersion(IosFrameworkInfo info) => null;
    }

    /// <summary>The iOS lifecycle seam's logic over thin platform primitives. Not implemented yet.</summary>
    internal abstract class IosLifecycleSeam : INativeLifecycle
    {
        public abstract bool IsAvailable { get; }
        public bool AndroidNdkPresent => false;
        public string? NativeSdkVersion => null;
        public string? NativeSdkBuild => null;
        public void Start(Action<LifecycleEvent> events) { }
        public SdkStatus? ReadStatus() => null;
        public void Launch(NativeLaunchRequest request, Action<bool> started) { }
        public void Stop(Action stopped) { }
        public bool ReleaseStartupHold() => false;
        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context) { }
        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed) { }
        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => null;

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
