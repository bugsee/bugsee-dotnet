using System;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>The managed core of the privacy area. STUB (red commit).</summary>
    internal static class PrivacyOperations
    {
        public static void StartBlackout(FacadeRuntime rt) { }

        public static void EndBlackout(FacadeRuntime rt) { }

        public static bool IsBlackout(FacadeRuntime rt) => false;

        public static void AddSecureRect(FacadeRuntime rt, IBugseeSecureRect? rect) { }

        public static void RemoveSecureRect(FacadeRuntime rt, IBugseeSecureRect? rect) { }

        public static IBugseeSecureRect[] GetAllSecureRects(FacadeRuntime rt) => new IBugseeSecureRect[0];

        public static void RemoveAllSecureRects(FacadeRuntime rt) { }

        public static bool AddSecureView(FacadeRuntime rt, object? view) => false;

        public static bool RemoveSecureView(FacadeRuntime rt, object? view) => false;

        public static bool AddSecureWebView(FacadeRuntime rt, object? webView) => false;

        public static bool AddSecureActivity(FacadeRuntime rt, Type? activityType) => false;
    }
}
