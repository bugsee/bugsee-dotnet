using System.Globalization;
using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>Turns the saved config into the facade's launch options for one platform.</summary>
public static class LaunchConfigBuilder
{
    /// <summary>Builds the options. Throws <see cref="ArgumentException"/> for an invalid endpoint: the launch must not quietly fall back to the cloud.</summary>
    public static BugseeLaunchOptions Build(SavedConfig config, PlaygroundPlatform platform)
    {
        var endpoint = EndpointValidator.Validate(config.Endpoint);
        if (!endpoint.Ok)
        {
            throw new ArgumentException(endpoint.Message, nameof(config));
        }

        BugseeLaunchOptions o = platform == PlaygroundPlatform.Android ? new AndroidLaunchOptions() : new IOSLaunchOptions();
        var c = config.Common;
        o.VideoEnabled = c.Video;
        o.MonitorNetwork = c.Network;
        o.CaptureLogs = c.Logs;
        o.CaptureBreadcrumbs = c.Breadcrumbs;
        o.CrashReport = c.Crash;
        o.DetectHang = c.Hang;
        o.WifiOnlyUpload = c.WifiOnly;
        if (c.DurationSeconds is { } duration)
        {
            o.MaxRecordingTime = duration;
        }
        if (c.MaxDataSizeMb is { } maxData)
        {
            o.MaxDataSize = maxData;
        }
        if (o is AndroidLaunchOptions android)
        {
            android.LogLevel = c.LogLevel;
        }
        if (endpoint.Endpoint != null)
        {
            o.Endpoint = endpoint.Endpoint;
        }
        foreach (var kv in config.Advanced)
        {
            if (!string.IsNullOrEmpty(kv.Key) && ParseOptionValue(kv.Value) is { } value)
            {
                o.SetCustomOption(kv.Key, value);
            }
        }
        return o;
    }

    /// <summary>Types an advanced option's text: bool, int, long, double, else the trimmed string; blank gives null.</summary>
    public static object? ParseOptionValue(string text)
    {
        var t = (text ?? string.Empty).Trim();
        if (t.Length == 0)
        {
            return null;
        }
        if (bool.TryParse(t, out var b))
        {
            return b;
        }
        if (int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i))
        {
            return i;
        }
        if (long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l))
        {
            return l;
        }
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d))
        {
            return d;
        }
        return t;
    }
}
