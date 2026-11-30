using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateLifecycleNative(ref INativeLifecycle? native) => native = new BugseePlugin.Platforms.Droid.AndroidLifecycleNative();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// THIN: the Android lifecycle seam. Every member is one native call or one type conversion; the logic (subscribe once,
    /// option typing, at-most-once completions, status names) is <see cref="AndroidLifecycleSeam"/> and the converter under
    /// Internal/Facade/Lifecycle. The startup hold is released here (the manifest asks for it, so this must exist and forward).
    /// </summary>
    internal sealed class AndroidLifecycleNative : AndroidLifecycleSeam
    {
        public override bool IsAvailable => true;

        public override bool ReleaseStartupHold() => AndroidPlatformHost.Instance.ReleaseStartupHold();

        protected override void DoEnsureStarted() => AndroidPlatformHost.Instance.EnsureStarted();

        protected override void DoSubscribe(Action<LifecycleEvent> events) => AndroidPlatformHost.Instance.Lifecycle.Subscribe(events);

        protected override string? DoReadStatusName() => Com.Bugsee.Library.Bugsee.Status.Name();

        protected override bool DoProbeNdk() => AndroidOptionValues.NdkClassExists();

        protected override string? DoReadSdkVersion() => Com.Bugsee.Library.Bugsee.SdkVersion;

        protected override string? DoReadSdkBuild() => Com.Bugsee.Library.Bugsee.SdkBuild;

        protected override void DoLaunch(string token, IReadOnlyList<AndroidNativeOption> options, Action<bool> started)
            => Com.Bugsee.Library.Bugsee.Launch(Android.App.Application.Context, token, AndroidOptionValues.ToJavaMap(options), new AndroidBoolCallback(started));

        protected override void DoStop(Action stopped) => Com.Bugsee.Library.Bugsee.Stop(new Java.Lang.Runnable(stopped));

        protected override void DoRefineIdentity(string version, string? build, IEnumerable<KeyValuePair<string, object?>> context)
            => AndroidPlatformHost.Instance.RefineIdentity(version, build, context);

        protected override void DoDelete(bool includingIntermediate, bool includingBundles, Action<bool> completed)
            => Com.Bugsee.Library.Bugsee.DeleteCollectedDataOnDevice(includingIntermediate, includingBundles, new AndroidBoolCallback(completed));

        protected override IReadOnlyDictionary<string, object?>? DoReadOptions(bool host)
            => AndroidOptionValues.ToManagedMap(host
                ? Com.Bugsee.Library.Bugsee.HostLaunchOptions
                : Com.Bugsee.Library.Bugsee.LaunchOptions?.ToMap());
    }
}
