// Old-style customer code for the privacy area (blackout, manual secure rectangles).
using BugseePlugin;

namespace MyApp
{
    internal static class PrivacyProbe
    {
        internal static void Run()
        {
            Bugsee.StartBlackout();
            bool active = Bugsee.IsBlackout;
            Bugsee.EndBlackout();
            _ = active;
#pragma warning disable CS0618
            Bugsee.Pause();
            Bugsee.Resume();
#pragma warning restore CS0618

            var rect = new BugseeSecureRect(10, 20, 100, 50);
            Bugsee.AddSecureRect(rect);
            IBugseeSecureRect[] all = Bugsee.GetAllSecureRects();
            Bugsee.RemoveSecureRect(rect);
            Bugsee.RemoveAllSecureRects();
            _ = all;

#if ANDROID
            BugseePlugin.Platforms.BugseeSecureViews.AddSecureView((global::Android.Views.View)null!);
            BugseePlugin.Platforms.BugseeSecureViews.AddSecureActivity(typeof(object));
#endif
#if IOS
            BugseePlugin.Platforms.BugseeSecureViews.AddSecureView((global::UIKit.UIView)null!);
#endif
        }
    }
}
