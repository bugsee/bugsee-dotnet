namespace BugseePlayground;

public static partial class CaptureNative
{
    public static partial string WriteLogLine(string message)
    {
        Android.Util.Log.Info("Pg", message);
        return "Android.Util.Log.Info(\"Pg\", \"" + message + "\")";
    }

    public static partial Task<string> GetAsync(string url) => Task.Run(() =>
    {
        var connection = (Java.Net.HttpURLConnection?)new Java.Net.URL(url).OpenConnection()
            ?? throw new InvalidOperationException("OpenConnection returned null.");
        try
        {
            connection.ConnectTimeout = 5000;
            connection.ReadTimeout = 5000;
            return "HttpURLConnection " + (int)connection.ResponseCode;
        }
        finally
        {
            connection.Disconnect();
        }
    });
}
