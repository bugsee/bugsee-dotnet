using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Privacy;

namespace BugseePlugin.Platforms
{
    /// <summary>
    /// Android-only secure-view calls (plan K4): hide a native view, a WebView or a whole Activity window in recordings and
    /// screenshots. One-line forwarders; the argument handling is in the shared core. They forward to the native SDK
    /// calls; not yet verified on a device (see docs/facade/p3-data.md).
    /// </summary>
    public static partial class BugseeSecureViews
    {
        /// <summary>Hides a view; its pixels are blacked out wherever it is on screen.</summary>
        /// <param name="view">The view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool AddSecureView(global::Android.Views.View view) =>
            Guard.Run(() => PrivacyOperations.AddSecureView(FacadeRuntime.Current, view), false);

        /// <summary>Stops hiding a view added with <see cref="AddSecureView"/>.</summary>
        /// <param name="view">The view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool RemoveSecureView(global::Android.Views.View view) =>
            Guard.Run(() => PrivacyOperations.RemoveSecureView(FacadeRuntime.Current, view), false);

        /// <summary>Hides a web view, including content drawn by the web engine.</summary>
        /// <param name="webView">The web view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool AddSecureWebView(global::Android.Webkit.WebView webView) =>
            Guard.Run(() => PrivacyOperations.AddSecureWebView(FacadeRuntime.Current, webView), false);

        /// <summary>Hides every window of an Activity class.</summary>
        /// <param name="activityType">The Activity type (for example <c>typeof(MyActivity)</c>).</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool AddSecureActivity(Type activityType) =>
            Guard.Run(() => PrivacyOperations.AddSecureActivity(FacadeRuntime.Current, activityType), false);
    }
}
