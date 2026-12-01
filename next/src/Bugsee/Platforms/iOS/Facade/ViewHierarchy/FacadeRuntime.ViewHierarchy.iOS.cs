using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using BugseePlugin.Platforms.Ios;
using Foundation;
using UIKit;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateViewHierarchyNative(ref INativeViewHierarchy? native) => native = new IosViewHierarchy();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>THIN: the native halves of the view-hierarchy seam. The walk, caps and privacy are under Internal/Facade/ViewHierarchy.</summary>
    internal sealed class IosViewHierarchy : INativeViewHierarchy
    {
        public IosViewHierarchy()
        {
            Host = new IosViewHierarchyHost();
            Probe = new IosGeometryProbe();
            // iOS records the default display only (display 0).
            SecureRegions = new RegistrySecureRegions(() => new[] { 0 }, display => IosPlatformHost.EnsureStarted().SecureRegions.GetSnapshot(display));
        }

        public IViewHierarchyHost Host { get; }

        public IGeometryProbe Probe { get; }

        public ISecureRegions SecureRegions { get; }

        public bool CaptureNow()
        {
            BGSNetBridge.CaptureViewHierarchy(); // inline on main, an asynchronous hop otherwise (inside the glue)
            return true;
        }

        // IosAdapterCore builds the router without a source (a P2 file); the router reads this slot when it answers "vh" (inline, no timer).
        public void SetManagedSource(IViewHierarchySource? source) => IosViewHierarchySlot.Set(source);
    }

    internal sealed class IosViewHierarchyHost : IViewHierarchyHost
    {
        public bool IsOnMainThread() => NSThread.IsMain;

        // The SDK checks blackout on main right before it asks for the managed tree (design 5.2), so no second read is made here.
        public bool IsBlackout() => false;
    }

    /// <summary>
    /// The geometry probe over UIKit (model layer). The batch loop and the per-handle isolation are the tested internals; this class only
    /// reads views and converts to the screen space the native tree uses (<c>screenRectForRect:inView:</c>).
    /// </summary>
    internal sealed class IosGeometryProbe : IGeometryProbe
    {
        public BoundsRounding Rounding => BoundsRounding.TwoDecimals;

        public ProbeResult[] Probe(IReadOnlyList<object> handles) => GuardedProbeBatch.Run(handles, ReadOne);

        private static ProbeResult ReadOne(object handle)
        {
            var view = handle as UIView ?? throw new ArgumentException("handle");
            var window = view as UIWindow ?? view.Window; // a UIWindow has no window above it: it is its own
            var rect = window == null ? view.Bounds : ToScreen(view, window);
            return new ProbeResult(
                true,
                ProbeAttachment.IsAttached(view is UIWindow, view.Window != null),
                !view.Hidden,
                (double)rect.X,
                (double)rect.Y,
                (double)rect.Width,
                (double)rect.Height,
                (float)view.Alpha,
                view.ClipsToBounds,
                view is UITextField field && field.SecureTextEntry,
                false,
                view.Class.Name);
        }

        private static CoreGraphics.CGRect ToScreen(UIView view, UIWindow window)
        {
            if (NSProcessInfo.ProcessInfo.IsiOSApplicationOnMac)
            {
                var inWindow = view.ConvertRectToView(view.Bounds, null);
                return new CoreGraphics.CGRect(inWindow.X + window.Frame.X, inWindow.Y + window.Frame.Y, inWindow.Width, inWindow.Height);
            }
            var screen = window.WindowScene?.Screen ?? UIScreen.MainScreen;
            var fixedRect = view.ConvertRectToCoordinateSpace(view.Bounds, screen.FixedCoordinateSpace);
            return screen.FixedCoordinateSpace.ConvertRectToCoordinateSpace(fixedRect, screen.CoordinateSpace);
        }
    }
}
