using BugseePlugin;

namespace BugseePlayground.Privacy;

/// <summary>Native helpers for the Privacy tab: a view's rectangle in screen units (dp on Android, points on iOS) and the platform view behind a MAUI element.</summary>
internal static class ScreenRects
{
    /// <summary>The element's rectangle in the units <see cref="BugseeSecureRect"/> uses, or null before it is rendered.</summary>
    public static BugseeSecureRect? Of(VisualElement element)
    {
#if ANDROID
        if (element.Handler?.PlatformView is Android.Views.View view && view.Width > 0)
        {
            var loc = new int[2];
            view.GetLocationOnScreen(loc);
            var d = view.Context!.Resources!.DisplayMetrics!.Density;
            return new BugseeSecureRect(loc[0] / d, loc[1] / d, view.Width / d, view.Height / d);
        }
#elif IOS
        if (element.Handler?.PlatformView is UIKit.UIView view && view.Window != null)
        {
            var r = view.ConvertRectToView(view.Bounds, null);
            return new BugseeSecureRect((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);
        }
#endif
        return null;
    }
}
