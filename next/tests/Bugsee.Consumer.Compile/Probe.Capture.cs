#nullable enable
// Old-style customer call sites of the capture area (module P4). The customer's own namespace and one "using BugseePlugin;".
using System;
using System.Net.Http;
using BugseePlugin;

namespace MyApp
{
    internal static class CaptureProbe
    {
        internal static void Run()
        {
            // The previous SDK's delegate shapes: handler plus decision callback.
            Bugsee.SetLogFilter((logEvent, decision) =>
            {
                logEvent.Text = "[redacted]";
                logEvent.Level = BugseeLogLevel.Info;
                decision(logEvent);
            });
            Bugsee.SetNetworkEventFilter((networkEvent, decision) =>
            {
                networkEvent.Url = "https://example.invalid/";
                networkEvent.Headers?.Remove("Authorization");
                decision(networkEvent);
            });

            // The synchronous forms and the ways to clear.
            Bugsee.SetLogFilter(e => e.Text.Contains("secret") ? null : e);
            Bugsee.SetNetworkEventFilter(e => e.Method == "GET" ? e : null);
            Bugsee.SetLogFilter((Action<IBugseeLogEvent, Action<IBugseeLogEvent?>>?)null);
            Bugsee.ClearLogFilter();
            Bugsee.ClearNetworkEventFilter();

            // HttpClient capture, both factory forms.
            using var client = new HttpClient(Bugsee.GetHttpMessageHandler());
            using var wrapped = new HttpClient(Bugsee.GetHttpMessageHandler(new HttpClientHandler()));
            using var direct = new HttpClient(new BugseeHttpMessageHandler());

            // Capture helpers.
            bool logged = Bugsee.AddLogEntry("tag", "text", BugseeLogLevel.Warning);
            bool added = Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("id") { Url = "https://example.invalid/", BugseeNetworkEventType = BugseeNetworkEventType.Complete });
            Bugsee.InstallTraceListener();
            Bugsee.UninstallTraceListener();
            Bugsee.CaptureConsole(true);
            Bugsee.CaptureConsole(false);
            System.Diagnostics.Trace.Listeners.Add(new BugseeTraceListener());

            IBugsee instance = Bugsee.GetInstance();
            instance.SetLogFilter((e, d) => d(e));
            _ = logged;
            _ = added;
        }
    }
}
