using System;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>
    /// The managed core of the privacy area (blackout, manual secure rectangles, native secure views). Public members wrap
    /// these in <see cref="Guard"/>. The native-view calls only check that the argument is not null; the type of the view
    /// is the platform's and is enforced by the compiler on the platform-only public overloads.
    /// </summary>
    internal static class PrivacyOperations
    {
        public static void StartBlackout(FacadeRuntime rt) => rt.Privacy.StartBlackout();

        public static void EndBlackout(FacadeRuntime rt) => rt.Privacy.EndBlackout();

        public static bool IsBlackout(FacadeRuntime rt) => rt.Privacy.IsBlackout;

        public static void AddSecureRect(FacadeRuntime rt, IBugseeSecureRect? rect) => rt.ManualRegions.Add(rect);

        public static void RemoveSecureRect(FacadeRuntime rt, IBugseeSecureRect? rect) => rt.ManualRegions.Remove(rect);

        public static IBugseeSecureRect[] GetAllSecureRects(FacadeRuntime rt) => rt.ManualRegions.GetAll();

        public static void RemoveAllSecureRects(FacadeRuntime rt) => rt.ManualRegions.RemoveAll();

        public static bool AddSecureView(FacadeRuntime rt, object? view) =>
            view == null ? Guard.InvalidArgument("view") : Dropped(rt, "AddSecureView", rt.Privacy.AddSecureView(view));

        public static bool RemoveSecureView(FacadeRuntime rt, object? view) =>
            view == null ? Guard.InvalidArgument("view") : Dropped(rt, "RemoveSecureView", rt.Privacy.RemoveSecureView(view));

        public static bool AddSecureWebView(FacadeRuntime rt, object? webView) =>
            webView == null ? Guard.InvalidArgument("webView") : Dropped(rt, "AddSecureWebView", rt.Privacy.AddSecureWebView(webView));

        public static bool AddSecureActivity(FacadeRuntime rt, Type? activityType) =>
            activityType == null ? Guard.InvalidArgument("activityType") : Dropped(rt, "AddSecureActivity", rt.Privacy.AddSecureActivity(activityType));

        private static bool Dropped(FacadeRuntime rt, string member, bool accepted)
        {
            rt.NoteDropped(member);
            return accepted;
        }
    }
}
