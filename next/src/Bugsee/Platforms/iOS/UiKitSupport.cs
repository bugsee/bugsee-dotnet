using System;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Privacy;
using CoreFoundation;
using Foundation;
using UIKit;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>Main-thread access that never blocks: <see cref="Post"/> is an asynchronous dispatch.</summary>
    internal sealed class UiKitMainThread : IIosMainThread
    {
        public bool IsMain => NSThread.IsMain;

        public void Post(Action action) => DispatchQueue.MainQueue.DispatchAsync(action);
    }

    /// <summary>The main screen in POINTS and its scale. Only called on the main thread (<see cref="IosDisplayMetrics"/> ensures it).</summary>
    internal sealed class UiKitScreenProbe : IIosScreenProbe
    {
        public bool TryRead(out DisplayGeometry geometry)
        {
            var screen = UIScreen.MainScreen;
            var bounds = screen.Bounds;
            geometry = new DisplayGeometry(bounds.Width, bounds.Height, screen.Scale);
            return true;
        }
    }
}
