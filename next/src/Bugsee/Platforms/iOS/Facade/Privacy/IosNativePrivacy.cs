using System;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Internal.Privacy;
using UIKit;
using WebKit;

namespace BugseePlugin.Platforms.Ios.Facade
{
    /// <summary>
    /// iOS implementation of <see cref="INativePrivacy"/>. Blackout is a public SDK call; the native secure views go through the
    /// glue (<c>BGSNetBridge</c>), which hops to the main thread; the rectangles are the registry of the iOS adapter, which the SDK
    /// pulls through the wrapper delegate. Conversions only. Not verified on a device.
    /// </summary>
    internal sealed class IosNativePrivacy : INativePrivacy
    {
        // Reading the registry starts the iOS adapter (IosPlatformHost.EnsureStarted, idempotent): there is no hook that exposes it without starting.
        public SecureRegionRegistry Registry => IosPlatformHost.EnsureStarted().SecureRegions;

        // The SDK pulls the rectangles itself (secureRectanglesForDisplay: through the glue), so there is nothing to push.
        public void PublishSecureRectangles()
        {
        }

        public void StartBlackout() => BugseeNative.StartBlackout();

        public void EndBlackout() => BugseeNative.EndBlackout();

        public bool IsBlackout => BugseeNative.IsBlackout();

        public bool AddSecureView(object view)
        {
            if (!(view is UIView native)) return false;
            BGSNetBridge.AddSecureView(native);
            return true;
        }

        public bool RemoveSecureView(object view)
        {
            if (!(view is UIView native)) return false;
            BGSNetBridge.RemoveSecureView(native);
            return true;
        }

        public bool AddSecureWebView(object webView)
        {
            if (!(webView is WKWebView native)) return false;
            BGSNetBridge.AddSecureWebView(native);
            return true;
        }

        public bool AddSecureActivity(Type activityType) => false;
    }
}
