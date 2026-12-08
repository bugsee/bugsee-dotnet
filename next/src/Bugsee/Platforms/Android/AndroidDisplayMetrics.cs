using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.Hardware.Display;
using Android.Util;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Platforms.Droid;

/// <summary>
/// THIN: per-display geometry in PHYSICAL PIXELS plus the display ids (workbook 6.3). Read on every call, never cached
/// (a rotation or a window change moves it). Any failure throws and the registry then serves the fail-closed rectangle.
/// </summary>
internal sealed class AndroidDisplayMetrics : IAndroidDisplayMetrics
{
    private static DisplayManager Manager
        => Application.Context.GetSystemService(Context.DisplayService) as DisplayManager
           ?? throw new InvalidOperationException("No display service.");

    public IReadOnlyList<int> DisplayIds
    {
        get
        {
            var displays = Manager.GetDisplays() ?? Array.Empty<global::Android.Views.Display>();
            var ids = new List<int>(displays.Length);
            foreach (var display in displays) ids.Add(display.DisplayId);
            return ids;
        }
    }

    public DisplayGeometry GetGeometry(int displayId)
    {
        var display = Manager.GetDisplay(displayId) ?? throw new InvalidOperationException("Unknown display.");
        var metrics = new DisplayMetrics();
#pragma warning disable CA1422 // Display.GetRealMetrics is obsolete from API 31 but is the only full-display size on 21..29 and still correct after
        display.GetRealMetrics(metrics);
#pragma warning restore CA1422
        return new DisplayGeometry(metrics.WidthPixels, metrics.HeightPixels, metrics.Density);
    }
}
