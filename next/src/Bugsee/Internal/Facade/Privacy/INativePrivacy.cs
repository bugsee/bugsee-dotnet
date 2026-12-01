using System;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>
    /// PHASE (b) SEAM. What the privacy area needs from the platform: blackout (public SDK API), the secure-region
    /// registry the SDK pulls rectangles from through the wrapper (never the public <c>addSecureRectangle</c>, plan K2) and
    /// the native secure-view calls (plan K4). The Android and iOS implementations (Platforms/*/Facade/Privacy) are
    /// conversions only; the Android one hands out <c>AndroidPlatformHost.SecureRegions</c> and publishes through
    /// <c>PublishSecureRectangles</c>. Plain net8.0 uses <see cref="NeutralPrivacy"/>.
    /// </summary>
    internal interface INativePrivacy
    {
        /// <summary>The one registry the wrapper serves rectangles from. Manual rectangles are one owner ("manual") in it.</summary>
        SecureRegionRegistry Registry { get; }

        /// <summary>Tells the SDK the served rectangles may have changed (Android <c>PublishSecureRectangles</c>; iOS: invalidation call). Inline, never posted.</summary>
        void PublishSecureRectangles();

        void StartBlackout();

        void EndBlackout();

        bool IsBlackout { get; }

        /// <summary>The view is a platform view (<c>Android.Views.View</c> / <c>UIKit.UIView</c>); the facade only checks it is not null.</summary>
        bool AddSecureView(object view);

        bool RemoveSecureView(object view);

        /// <summary>Android <c>WebView</c> / iOS <c>WKWebView</c>.</summary>
        bool AddSecureWebView(object webView);

        /// <summary>Android only: an Activity class whose whole window is secure. False on iOS.</summary>
        bool AddSecureActivity(Type activityType);
    }
}
