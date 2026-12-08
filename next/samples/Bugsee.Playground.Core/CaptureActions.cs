namespace Bugsee.Playground.Core;

/// <summary>The non-scenario actions of the Capture tab (Logging, Network); the HttpClient scenarios are in <see cref="NetworkScenarios"/>.</summary>
public static class CaptureActions
{
    // Logging
    public static readonly ActionDescriptor LogWrite = new("capture.log.write", "Log at each level",
        "Bugsee.Log(\"pg-log-info\", BugseeLogLevel.Info)  // x5: Error, Warning, Info, Debug, Verbose",
        "Five lines in the report Logs with matching levels (Verbose only when the launch LogLevel allows it).");
    public static readonly ActionDescriptor LogAddEntry = new("capture.log.add-entry", "Log with a tag",
        "Bugsee.AddLogEntry(\"Pg\", \"tagged\", BugseeLogLevel.Warning)",
        "A line tagged Pg at level Warning; the call returns True.");
    public static readonly ActionDescriptor ConsoleOn = new("capture.console.toggle", "Console capture on",
        "Bugsee.CaptureConsole(true)",
        "Console.WriteLine and Console.Error lines now appear in the report Logs.");
    public static readonly ActionDescriptor ConsoleOff = new("capture.console.off", "Console capture off",
        "Bugsee.CaptureConsole(false)",
        "Console lines written from now on are absent from the report Logs.");
    public static readonly ActionDescriptor ConsoleWriteLine = new("capture.console.write-line", "Console.WriteLine",
        "Console.WriteLine(\"pg-console\")",
        "pg-console in Logs while console capture is on; absent while it is off.");
    public static readonly ActionDescriptor ConsoleWriteError = new("capture.console.write-error", "Console.Error.WriteLine",
        "Console.Error.WriteLine(\"pg-console-error\")",
        "pg-console-error in Logs while console capture is on (an error-level line); absent while it is off.");
    public static readonly ActionDescriptor TraceInstall = new("capture.trace-listener.install", "Trace listener on",
        "Bugsee.InstallTraceListener()",
        "System.Diagnostics.Trace output now reaches the report Logs.");
    public static readonly ActionDescriptor TraceUninstall = new("capture.trace-listener.uninstall", "Trace listener off",
        "Bugsee.UninstallTraceListener()",
        "Trace output written from now on is absent from the report Logs.");
    public static readonly ActionDescriptor TraceWrite = new("capture.trace-listener.write", "Trace.WriteLine",
        "System.Diagnostics.Trace.WriteLine(\"pg-trace\")",
        "pg-trace in Logs, one copy, while the listener is installed.");
    public static readonly ActionDescriptor ILogger = new("capture.log.ilogger", "ILogger lines",
        "logger.LogTrace/LogDebug/LogInformation/LogWarning/LogError(\"pg-ilogger\")  // provider: builder.Logging.AddBugsee(o => o.MinLevel = ...)",
        "Lines at or above the chosen MinLevel appear in Logs tagged with the logger category; lower ones are absent.");
    public static readonly ActionDescriptor ILoggerException = new("capture.log.ilogger-exception", "ILogger with exception",
        "logger.LogError(new InvalidOperationException(\"pg-boom\"), \"pg-ilogger-ex\")",
        "An error line in Logs with the message and the exception text.");
    public static readonly ActionDescriptor NativeLog = new("capture.log.native", "Native log line",
        "Android.Util.Log.Info(\"Pg\", \"pg-native\")  /  Foundation.NSLog(\"pg-native\")",
        "Android: pg-native in Logs. iOS: only when IOSLaunchOptions.CaptureOSLogs is on.");
    public static readonly ActionDescriptor Burst = new("capture.log.burst", "Burst of 500 lines",
        "for (var i = 0; i < 500; i++) Bugsee.Log($\"pg-burst-{i}\")",
        "500 ordered lines pg-burst-0 .. pg-burst-499 in Logs with no gaps.");
    public static readonly ActionDescriptor SecretLine = new("capture.log.secret-line", "Log a SECRET line",
        "Bugsee.Log(\"pg-card SECRET 4111\", BugseeLogLevel.Warning); Bugsee.Log(\"pg-verbose\", BugseeLogLevel.Verbose)",
        "With the filters off both lines appear as written; with a filter on, the SECRET line is rewritten or the Verbose line dropped.");
    public static readonly ActionDescriptor LogFilterSet = new("capture.log.filter-set", "Log filter: redact SECRET",
        "Bugsee.SetLogFilter(PlaygroundFilters.RedactSecret)  // SECRET lines become \"[redacted]\"",
        "Lines containing SECRET show [redacted] at the same level; other lines are unchanged.");
    public static readonly ActionDescriptor LogFilterDrop = new("capture.log.filter-drop-verbose", "Log filter: drop Verbose",
        "Bugsee.SetLogFilter(PlaygroundFilters.DropVerbose)  // returns null for Verbose",
        "Verbose lines are absent from Logs; other levels appear.");
    public static readonly ActionDescriptor LogFilterAsync = new("capture.log.filter-async", "Log filter: async handler",
        "Bugsee.SetLogFilter((e, done) => done(e.Level == BugseeLogLevel.Verbose ? null : e))",
        "Verbose lines dropped. The handler has about 9 s to answer, then the line is dropped (fail closed).");
    public static readonly ActionDescriptor LogFilterClear = new("capture.log.filter-clear", "Clear log filter",
        "Bugsee.ClearLogFilter()",
        "Lines logged from now on appear unredacted and Verbose lines are kept.");
    public static readonly ActionDescriptor KeyboardShow = new("capture.keyboard.visibility", "Keyboard visibility: shown",
        "Bugsee.SetKeyboardVisibility(true)",
        "Nothing changes: the call is obsolete and has no effect in Bugsee 7 (the SDK tracks the keyboard itself). It must not throw.");
    public static readonly ActionDescriptor KeyboardHide = new("capture.keyboard.hide", "Keyboard visibility: hidden",
        "Bugsee.SetKeyboardVisibility(false)",
        "Nothing changes: obsolete, no effect, no exception.");

    // Network
    public static readonly ActionDescriptor HttpHandler = new("capture.network.http-handler", "HttpClient via GetHttpMessageHandler",
        "new HttpClient(Bugsee.GetHttpMessageHandler(inner)).GetAsync(api.Url(\"/get\"))",
        "One GET row in Network with headers and body; one id per exchange (no Android echo duplicate).");
    public static readonly ActionDescriptor ExplicitHandler = new("capture.network.explicit-handler", "HttpClient via BugseeHttpMessageHandler",
        "new HttpClient(new BugseeHttpMessageHandler(inner)).GetAsync(api.Url(\"/get\"))",
        "The same row as the previous action.");
    public static readonly ActionDescriptor NetFilterSet = new("capture.network.filter-set", "Network filter: redact Authorization",
        "Bugsee.SetNetworkEventFilter(PlaygroundFilters.RedactAuthorization)  // e.Headers[\"Authorization\"] = \"***\"",
        "Rows sent with an Authorization header show it as *** (the built-in redaction still runs first).");
    public static readonly ActionDescriptor NetFilterDrop = new("capture.network.filter-drop-url", "Network filter: drop URLs containing \"secret\"",
        "Bugsee.SetNetworkEventFilter(PlaygroundFilters.DropSecretUrl)  // returns null",
        "The GET to /get?secret=1 is absent from Network; other rows appear.");
    public static readonly ActionDescriptor NetFilterAsync = new("capture.network.filter-async", "Network filter: async pass-through",
        "Bugsee.SetNetworkEventFilter((e, done) => done(e))",
        "Every row passes unchanged. The handler has about 9 s to answer.");
    public static readonly ActionDescriptor NetFilterClear = new("capture.network.filter-clear", "Clear network filter",
        "Bugsee.ClearNetworkEventFilter()",
        "Previously dropped URLs appear again and headers are no longer redacted by the filter.");
    public static readonly ActionDescriptor AddEvent = new("capture.network.add-event", "Add a synthetic network event",
        "Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo(\"pg-1\") { Url = \"https://pg.example/x\", Method = \"GET\", BugseeNetworkEventType = Complete, ResponseCode = 200 })",
        "A GET row for https://pg.example/x with code 200 in Network; the call returns True.");
    public static readonly ActionDescriptor WebSocket = new("capture.network.websocket", "WebSocket echo (loopback)",
        "await new ClientWebSocket().ConnectAsync(echo.Url, ct)  // send \"pg-ws\", receive it back",
        "The log shows the echoed text. WebSocket frames are not HTTP: expect no Network row (a documented gap).");
    public static readonly ActionDescriptor NativeRequest = new("capture.network.native-request", "Native-stack request",
        "Android: new Java.Net.URL(url).OpenConnection() (HttpURLConnection)  /  iOS: NSUrlSession.SharedSession.CreateDataTask(url)",
        "A row captured by the native SDK (the demo URL fails offline on a device without the mock: the row ends as Error).");
    public static readonly ActionDescriptor TraceNetwork = new("capture.network.trace", "Network scenario burst (every scenario)",
        "foreach (var s in NetworkScenarios.All) await http.SendAsync(s.Build(api))",
        "One Network row per scenario: 200s, 404, 500, a timeout (Cancel) and a DNS error.");

    public static IReadOnlyList<ActionDescriptor> All { get; } = new[]
    {
        LogWrite, LogAddEntry, ConsoleOn, ConsoleOff, ConsoleWriteLine, ConsoleWriteError, TraceInstall, TraceUninstall, TraceWrite, ILogger, ILoggerException,
        NativeLog, Burst, SecretLine, LogFilterSet, LogFilterDrop, LogFilterAsync, LogFilterClear, KeyboardShow, KeyboardHide,
        HttpHandler, ExplicitHandler, NetFilterSet, NetFilterDrop, NetFilterAsync, NetFilterClear, AddEvent, WebSocket, NativeRequest, TraceNetwork,
    };
}
