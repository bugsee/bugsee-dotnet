using System;
using System.Collections.Generic;
using Android.App;
using Android.OS;
using Android.Text.Method;
using Android.Views;
using Android.Widget;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using BugseePlugin.Platforms.Droid;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateViewHierarchyNative(ref INativeViewHierarchy? native) => native = new AndroidViewHierarchy();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>THIN: the native halves of the view-hierarchy seam. The walk, caps and privacy are under Internal/Facade/ViewHierarchy.</summary>
    internal sealed class AndroidViewHierarchy : INativeViewHierarchy
    {
        private readonly AndroidDisplayMetrics _displays = new AndroidDisplayMetrics();

        public AndroidViewHierarchy()
        {
            Host = new AndroidViewHierarchyHost();
            Probe = new AndroidGeometryProbe();
            SecureRegions = new RegistrySecureRegions(() => _displays.DisplayIds, display => AndroidPlatformHost.Instance.SecureRegions.GetSnapshot(display));
        }

        public IViewHierarchyHost Host { get; }

        public IGeometryProbe Probe { get; }

        public ISecureRegions SecureRegions { get; }

        public bool CaptureNow()
        {
            NativeBugsee.CaptureViewHierarchy();
            return true;
        }

        public void SetManagedSource(IViewHierarchySource? source) => AndroidPlatformHost.Instance.SetViewHierarchySource(source);
    }

    internal sealed class AndroidViewHierarchyHost : IViewHierarchyHost
    {
        public bool IsOnMainThread() => Looper.MyLooper() == Looper.MainLooper;

        public bool IsBlackout() => NativeBugsee.IsBlackout;
    }

    /// <summary>
    /// The geometry probe over <c>android.view.View</c>, the exact reads the SDK's native walk makes, so bounds match the native tree.
    /// The batch loop, the per-handle isolation and the per-window cache are the tested internals; this class only reads views.
    /// A Java <c>ViewProbe</c> that does the loop in one JNI crossing was requested from P1 (p6-ui-requests.md); until it exists each read is
    /// its own crossing.
    /// </summary>
    internal sealed class AndroidGeometryProbe : IGeometryProbe
    {
        public BoundsRounding Rounding => BoundsRounding.Integer;

        public ProbeResult[] Probe(IReadOnlyList<object> handles)
        {
            var windows = new OncePerRoot(root => (((root as View)?.LayoutParameters as WindowManagerLayoutParams)?.Flags ?? 0) .HasFlag(WindowManagerFlags.Secure));
            return GuardedProbeBatch.Run(handles, handle => ReadOne(handle, windows));
        }

        private static ProbeResult ReadOne(object handle, OncePerRoot windows)
        {
            var view = handle as View ?? (handle as Activity)?.Window?.DecorView ?? throw new ArgumentException("handle");
            var location = new int[2];
            view.GetLocationOnScreen(location);
            var secure = view is EditText edit
                ? AndroidInputTypes.IsPassword((int)edit.InputType)
                : view is TextView text && text.TransformationMethod is PasswordTransformationMethod;
            return new ProbeResult(
                true,
                view.IsAttachedToWindow,
                view.IsShown,
                location[0],
                location[1],
                view.Width,
                view.Height,
                view.Alpha,
                (view as ViewGroup)?.ClipChildren ?? false,
                secure,
                windows.Get(view.RootView),
                view.Class.Name);
        }
    }
}
