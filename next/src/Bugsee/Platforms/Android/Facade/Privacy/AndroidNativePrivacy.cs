using System;
using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Internal.Privacy;
using Native = global::Com.Bugsee.Library;

namespace BugseePlugin.Platforms.Droid.Facade
{
    /// <summary>
    /// Android implementation of <see cref="INativePrivacy"/>. Blackout and the native secure views are public SDK calls; the
    /// rectangles are the registry the wrapper serves (never the public <c>addSecureRectangle</c>). Conversions only. Not verified on a device.
    /// </summary>
    internal sealed class AndroidNativePrivacy : INativePrivacy
    {
        public SecureRegionRegistry Registry => AndroidPlatformHost.Instance.SecureRegions;

        public void PublishSecureRectangles() => AndroidPlatformHost.Instance.PublishSecureRectangles();

        public void StartBlackout() => Native.Bugsee.StartBlackout();

        public void EndBlackout() => Native.Bugsee.EndBlackout();

        public bool IsBlackout => Native.Bugsee.IsBlackout;

        public bool AddSecureView(object view)
        {
            if (!(view is global::Android.Views.View native)) return false;
            Native.Bugsee.AddSecureView(native);
            return true;
        }

        public bool RemoveSecureView(object view)
        {
            if (!(view is global::Android.Views.View native)) return false;
            Native.Bugsee.RemoveSecureView(native);
            return true;
        }

        public bool AddSecureWebView(object webView)
        {
            if (!(webView is global::Android.Webkit.WebView native)) return false;
            Native.Bugsee.AddSecureWebView(native);
            return true;
        }

        public bool AddSecureActivity(Type activityType)
        {
            // A .NET Activity has a generated Java class; its name is what the SDK takes (to verify on a device).
            using var javaClass = Java.Lang.Class.FromType(activityType);
            var name = javaClass.Name;
            if (string.IsNullOrEmpty(name)) return false;
            Native.Bugsee.AddSecureActivity(name);
            return true;
        }
    }
}
