namespace BugseePlayground;

/// <summary>Calls that go through the platform's own stack, not .NET: a native log line and a native HTTP request. Implemented in Platforms/Android and Platforms/iOS.</summary>
public static partial class CaptureNative
{
    /// <summary>Writes a line with Android.Util.Log.Info (Android) or NSLog (iOS).</summary>
    public static partial string WriteLogLine(string message);

    /// <summary>A GET through HttpURLConnection (Android) or NSURLSession (iOS); returns the status or the error.</summary>
    public static partial Task<string> GetAsync(string url);
}
