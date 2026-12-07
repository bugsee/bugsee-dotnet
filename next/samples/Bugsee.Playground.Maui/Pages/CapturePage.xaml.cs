using System.Diagnostics;
using System.Net.Http;
using Bugsee.Playground.Core;
using BugseePlayground.Ui;
using BugseePlugin;
using BugseePlugin.Extensions.Logging;
using Microsoft.Extensions.Logging;

namespace BugseePlayground;

// The app namespace is not under "Bugsee", but Bugsee.Playground.Core puts a namespace named Bugsee in scope, which hides the BugseePlugin.Bugsee class.
// This alias, placed INSIDE the namespace, wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>Logging and network capture. The logic that can be tested without a device is in Bugsee.Playground.Core (DemoApi, NetworkScenarios, PlaygroundFilters, LogBurst).</summary>
public partial class CapturePage : ContentPage
{
    private static readonly string[] HandlerStyles = { "Bugsee.GetHttpMessageHandler(inner)", "new BugseeHttpMessageHandler(inner)" };
    private static readonly LogLevel[] MinLevels = { LogLevel.Trace, LogLevel.Information, LogLevel.Error };

    private readonly DemoApi _api = DemoApi.Shared;
    private readonly Picker _handler = new() { Title = "Handler", ItemsSource = HandlerStyles, SelectedIndex = 0 };
    private readonly Picker _minLevel = new() { Title = "MinLevel", ItemsSource = MinLevels.Select(l => l.ToString()).ToArray(), SelectedIndex = 0 };
    private ILoggerFactory? _loggerFactory;

    public CapturePage()
    {
        InitializeComponent();
        BuildLogging();
        BuildConsoleAndTrace();
        BuildILogger();
        BuildNativeAndBurst();
        BuildLogFilters();
        BuildDemo();
        BuildScenarios();
        BuildNetworkFilters();
        BuildSockets();
    }

    private ActionButton Button(ActionDescriptor d) => new(d, Result.Log);

    private void BuildLogging()
    {
        LogSection.Add(Button(CaptureActions.LogWrite).Does(() =>
        {
            Bugsee.Log("pg-log-error", BugseeLogLevel.Error);
            Bugsee.Log("pg-log-warning", BugseeLogLevel.Warning);
            Bugsee.Log("pg-log-info", BugseeLogLevel.Info);
            Bugsee.Log("pg-log-debug", BugseeLogLevel.Debug);
            Bugsee.Log("pg-log-verbose", BugseeLogLevel.Verbose);
        }));
        LogSection.Add(Button(CaptureActions.LogAddEntry).Returns(() => Bugsee.AddLogEntry("Pg", "tagged", BugseeLogLevel.Warning)));
#pragma warning disable CS0618 // obsolete on purpose: the Playground covers every public API
        LogSection.Add(Button(CaptureActions.KeyboardShow).Does(() => Bugsee.SetKeyboardVisibility(true)));
        LogSection.Add(Button(CaptureActions.KeyboardHide).Does(() => Bugsee.SetKeyboardVisibility(false)));
#pragma warning restore CS0618
    }

    private void BuildConsoleAndTrace()
    {
        ConsoleSection.Add(Button(CaptureActions.ConsoleOn).Does(() => Bugsee.CaptureConsole(true)));
        ConsoleSection.Add(Button(CaptureActions.ConsoleOff).Does(() => Bugsee.CaptureConsole(false)));
        ConsoleSection.Add(Button(CaptureActions.ConsoleWriteLine).Does(() => Console.WriteLine("pg-console")));
        ConsoleSection.Add(Button(CaptureActions.ConsoleWriteError).Does(() => Console.Error.WriteLine("pg-console-error")));
        ConsoleSection.Add(Button(CaptureActions.TraceInstall).Does(() => Bugsee.InstallTraceListener()));
        ConsoleSection.Add(Button(CaptureActions.TraceUninstall).Does(() => Bugsee.UninstallTraceListener()));
        ConsoleSection.Add(Button(CaptureActions.TraceWrite).Does(() => Trace.WriteLine("pg-trace")));
    }

    private void BuildILogger()
    {
        ILoggerSection.Add(_minLevel);
        ILoggerSection.Add(Button(CaptureActions.ILogger).Does(() =>
        {
            var logger = CreateLogger();
            logger.LogTrace("pg-ilogger trace");
            logger.LogDebug("pg-ilogger debug");
            logger.LogInformation("pg-ilogger information");
            logger.LogWarning("pg-ilogger warning");
            logger.LogError("pg-ilogger error");
            Result.Log.Add("MinLevel=" + MinLevels[Math.Max(0, _minLevel.SelectedIndex)] + "; lines below it are not forwarded");
        }));
        ILoggerSection.Add(Button(CaptureActions.ILoggerException).Does(() =>
            CreateLogger().LogError(new InvalidOperationException("pg-boom"), "pg-ilogger-ex")));
    }

    private ILogger CreateLogger()
    {
        _loggerFactory?.Dispose();
        var level = MinLevels[Math.Max(0, _minLevel.SelectedIndex)];
        _loggerFactory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddBugsee(o =>
        {
            o.MinLevel = level;
            o.UseCategoryAsTag = true;
            o.ExceptionFormatter = ex => ex.GetType().Name + ": " + ex.Message;
        }));
        return _loggerFactory.CreateLogger("Pg.Playground");
    }

    private void BuildNativeAndBurst()
    {
        NativeSection.Add(Button(CaptureActions.NativeLog).Returns(() => CaptureNative.WriteLogLine("pg-native")));
        NativeSection.Add(Button(CaptureActions.Burst).Returns(() =>
        {
            var n = 0;
            foreach (var line in LogBurst.Lines())
            {
                Bugsee.Log(line);
                n++;
            }
            return n + " lines logged";
        }));
    }

    private void BuildLogFilters()
    {
        LogFilterSection.Add(Button(CaptureActions.SecretLine).Does(() =>
        {
            Bugsee.Log("pg-card SECRET 4111", BugseeLogLevel.Warning);
            Bugsee.Log("pg-verbose", BugseeLogLevel.Verbose);
        }));
        LogFilterSection.Add(Button(CaptureActions.LogFilterSet).Does(() => Bugsee.SetLogFilter(PlaygroundFilters.RedactSecret)));
        LogFilterSection.Add(Button(CaptureActions.LogFilterDrop).Does(() => Bugsee.SetLogFilter(PlaygroundFilters.DropVerbose)));
        LogFilterSection.Add(Button(CaptureActions.LogFilterAsync).Does(() =>
            Bugsee.SetLogFilter((e, done) => done(e.Level == BugseeLogLevel.Verbose ? null : e))));
        LogFilterSection.Add(Button(CaptureActions.LogFilterClear).Does(() => Bugsee.ClearLogFilter()));
    }

    private void BuildDemo()
    {
        var toggle = new ToggleRow { Text = "Use the public echo (httpbin.org)", Detail = "Off: bundled offline mock (default). On: real requests to a neutral public host.", IsToggled = _api.Mode == DemoApiMode.Online };
        toggle.Toggled += (_, _) => _api.Mode = toggle.IsToggled ? DemoApiMode.Online : DemoApiMode.Offline;
        DemoSection.Add(toggle);
        DemoSection.Add(_handler);
    }

    private HttpClient NewClient(TimeSpan? timeout = null)
    {
        var inner = _api.CreateInnerHandler();
        HttpMessageHandler handler = _handler.SelectedIndex == 1 ? new BugseeHttpMessageHandler(inner) : Bugsee.GetHttpMessageHandler(inner);
        var http = new HttpClient(handler);
        if (timeout is { } t)
        {
            http.Timeout = t;
        }
        return http;
    }

    private void BuildScenarios()
    {
        ScenarioSection.Add(Button(CaptureActions.HttpHandler).ReturnsAsync(async () =>
        {
            using var http = new HttpClient(Bugsee.GetHttpMessageHandler(_api.CreateInnerHandler()));
            using var r = await http.GetAsync(_api.Url("/get"));
            return (int)r.StatusCode;
        }));
        ScenarioSection.Add(Button(CaptureActions.ExplicitHandler).ReturnsAsync(async () =>
        {
            using var http = new HttpClient(new BugseeHttpMessageHandler(_api.CreateInnerHandler()));
            using var r = await http.GetAsync(_api.Url("/get"));
            return (int)r.StatusCode;
        }));
        foreach (var scenario in NetworkScenarios.All)
        {
            ScenarioSection.Add(Button(scenario.Descriptor).ReturnsAsync(() => SendAsync(scenario)));
        }
        ScenarioSection.Add(Button(CaptureActions.TraceNetwork).ReturnsAsync(async () =>
        {
            var results = new List<string>();
            foreach (var scenario in NetworkScenarios.All)
            {
                results.Add(scenario.Descriptor.Id.Split('.')[^1] + "=" + await TrySendAsync(scenario));
            }
            return string.Join(", ", results);
        }));
    }

    private async Task<string> SendAsync(NetworkScenario scenario)
    {
        using var http = NewClient(scenario.Timeout);
        using var request = scenario.Build(_api);
        using var response = await http.SendAsync(request);
        var bytes = (await response.Content.ReadAsByteArrayAsync()).Length;
        return $"{(int)response.StatusCode} {response.ReasonPhrase} ({bytes} bytes)";
    }

    private async Task<string> TrySendAsync(NetworkScenario scenario)
    {
        try
        {
            return (await SendAsync(scenario)).Split(' ')[0];
        }
        catch (Exception ex)
        {
            return ex.GetType().Name;
        }
    }

    private void BuildNetworkFilters()
    {
        NetFilterSection.Add(Button(CaptureActions.NetFilterSet).Does(() => Bugsee.SetNetworkEventFilter(PlaygroundFilters.RedactAuthorization)));
        NetFilterSection.Add(Button(CaptureActions.NetFilterDrop).Does(() => Bugsee.SetNetworkEventFilter(PlaygroundFilters.DropSecretUrl)));
        NetFilterSection.Add(Button(CaptureActions.NetFilterAsync).Does(() => Bugsee.SetNetworkEventFilter((e, done) => done(e))));
        NetFilterSection.Add(Button(CaptureActions.NetFilterClear).Does(() => Bugsee.ClearNetworkEventFilter()));
        NetFilterSection.Add(Button(CaptureActions.AddEvent).Returns(() => Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("pg-1")
        {
            Url = "https://pg.example/x",
            Method = "GET",
            BugseeNetworkEventType = BugseeNetworkEventType.Complete,
            ResponseCode = 200,
        })));
    }

    private void BuildSockets()
    {
        SocketSection.Add(Button(CaptureActions.WebSocket).ReturnsAsync(async () =>
        {
            using var server = LoopbackWebSocketEchoServer.Start();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await WebSocketEcho.RoundTripAsync(server.Url, "pg-ws", cts.Token);
        }));
        SocketSection.Add(Button(CaptureActions.NativeRequest).ReturnsAsync(() => CaptureNative.GetAsync(_api.Url("/get").ToString())));
    }
}
