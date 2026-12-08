using Foundation;

namespace BugseePlayground;

public static partial class CaptureNative
{
    public static partial string WriteLogLine(string message)
    {
        NSLog(message);
        return "NSLog(\"" + message + "\")";
    }

    public static partial Task<string> GetAsync(string url)
    {
        var done = new TaskCompletionSource<string>();
        var task = NSUrlSession.SharedSession.CreateDataTask(new NSUrl(url), (data, response, error) =>
        {
            done.TrySetResult(error != null ? "NSURLSession error: " + error.LocalizedDescription : "NSURLSession " + ((NSHttpUrlResponse)response!).StatusCode);
        });
        task.Resume();
        return done.Task;
    }

    // NSLog is variadic; only the format argument is passed (the message has no % in it), which is safe on arm64.
    [System.Runtime.InteropServices.DllImport("/System/Library/Frameworks/Foundation.framework/Foundation", EntryPoint = "NSLog")]
    private static extern void NSLogNative(IntPtr format);

    private static void NSLog(string message)
    {
        using var format = new NSString(message.Replace("%", "%%"));
        NSLogNative(format.Handle);
    }
}
