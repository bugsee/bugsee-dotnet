using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using Foundation;
using ObjCRuntime;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateLifecycleNative(ref INativeLifecycle? native) => native = new BugseePlugin.Platforms.Ios.IosLifecycleNative();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>
    /// THIN: the iOS lifecycle seam over <see cref="IosPlatformHost"/>. Every member is one call into the adapter core (where
    /// launch gating, the main-thread hops and identity live) or one type conversion; the logic is <see cref="IosLifecycleSeam"/>.
    /// </summary>
    internal sealed class IosLifecycleNative : IosLifecycleSeam
    {
        public override bool IsAvailable => true;

        protected override void DoEnsureStarted() => IosPlatformHost.EnsureStarted();

        protected override void DoSubscribe(Action<LifecycleEvent> events) => IosPlatformHost.Current.Lifecycle.Subscribe(events);

        protected override IosFrameworkInfo DoReadFrameworkInfo()
        {
            var bundle = NSBundle.FromClass(new Class("Bugsee"));
            return new IosFrameworkInfo(bundle?.BundleIdentifier, bundle?.ObjectForInfoDictionary("CFBundleShortVersionString")?.ToString());
        }

        protected override void DoLaunch(IosLaunchRequest request, Action<bool> started)
            => IosPlatformHost.EnsureStarted().Launcher.Launch(request, started);

        protected override void DoStop(Action stopped) => IosPlatformHost.EnsureStarted().Launcher.Stop(stopped);

        protected override void DoRefineIdentity(string? build, IEnumerable<KeyValuePair<string, object?>> context)
            => IosPlatformHost.EnsureStarted().RefineIdentity(build, context);

        protected override void DoDelete(bool includingIntermediate, bool includingBundles, Action<bool> completed)
            => IosPlatformHost.EnsureStarted().DeleteCollectedData(includingIntermediate, includingBundles, completed);

        protected override IReadOnlyDictionary<string, object?>? DoReadOptions(bool host)
            => ToManagedMap(host ? BugseeNative.GetHostLaunchOptions() : BugseeNative.GetLaunchOptions());

        private static IReadOnlyDictionary<string, object?>? ToManagedMap(NSDictionary<NSString, NSObject>? native)
        {
            if (native == null) return null;
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var pair in native)
            {
                map[pair.Key.ToString()] = ToManaged(pair.Value);
            }
            return map;
        }

        private static object? ToManaged(NSObject? value)
        {
            switch (value)
            {
                case NSString s: return s.ToString();
                case NSNumber n:
                    switch (IosNativeValues.ClassifyObjCType(n.ObjCType))
                    {
                        case NativeNumberKind.Bool: return n.BoolValue;
                        case NativeNumberKind.Integer: return n.Int64Value;
                        case NativeNumberKind.Floating: return n.DoubleValue;
                        default: return null;
                    }
                default: return null;
            }
        }
    }
}
