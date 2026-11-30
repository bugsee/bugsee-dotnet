using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>The Android lifecycle seam's logic over thin platform primitives. Not implemented yet.</summary>
    internal abstract class AndroidLifecycleSeam : INativeLifecycle
    {
        public abstract bool IsAvailable { get; }
        public bool AndroidNdkPresent => false;
        public string? NativeSdkVersion => null;
        public string? NativeSdkBuild => null;
        public void Start(Action<LifecycleEvent> events) { }
        public SdkStatus? ReadStatus() => null;
        public void Launch(NativeLaunchRequest request, Action<bool> started) { }
        public void Stop(Action stopped) { }
        public abstract bool ReleaseStartupHold();
        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context) { }
        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed) { }
        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => null;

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
    }
}
