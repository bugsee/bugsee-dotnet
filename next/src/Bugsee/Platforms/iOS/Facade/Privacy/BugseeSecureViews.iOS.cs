using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Privacy;

namespace BugseePlugin.Platforms
{
    /// <summary>
    /// iOS-only secure-view calls (plan K4): hide a native view or a web view in recordings and screenshots. One-line
    /// forwarders; the argument handling is in the shared core. They forward to the native SDK calls; not yet verified on a device (see docs/facade/p3-data.md).
    /// </summary>
    public static partial class BugseeSecureViews
    {
        /// <summary>Hides a view; its pixels are blacked out wherever it is on screen.</summary>
        /// <param name="view">The view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer and the call may be dispatched to the main thread and not have run yet, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool AddSecureView(global::UIKit.UIView view) =>
            Guard.Run(() => PrivacyOperations.AddSecureView(FacadeRuntime.Current, view), false);

        /// <summary>Stops hiding a view added with <see cref="AddSecureView"/>.</summary>
        /// <param name="view">The view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer and the call may be dispatched to the main thread and not have run yet, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool RemoveSecureView(global::UIKit.UIView view) =>
            Guard.Run(() => PrivacyOperations.RemoveSecureView(FacadeRuntime.Current, view), false);

        /// <summary>Hides a web view.</summary>
        /// <param name="webView">The web view.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer and the call may be dispatched to the main thread and not have run yet, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        public static bool AddSecureWebView(global::WebKit.WKWebView webView) =>
            Guard.Run(() => PrivacyOperations.AddSecureWebView(FacadeRuntime.Current, webView), false);
    }
}
