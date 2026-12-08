using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BugseePlugin;

namespace SampleApp;

/// <summary>The scenarios the device smoke tests drive. Every step posts evidence to the mock ingest.</summary>
public static class Scenarios
{
    public static readonly string[] Names = { "smoke", "crash-managed-null", "crash-native", "secure", "vh", "idle", "facade", "crash-hook-default", "crash-hook-optout" };

    private static BugseeLaunchOptions Options(LaunchConfig cfg, bool crashScenario)
    {
#if ANDROID
        BugseeLaunchOptions o = new AndroidLaunchOptions();
#else
        BugseeLaunchOptions o = new IOSLaunchOptions();
#endif
        o.Endpoint = cfg.Endpoint;
        o.ShakeToReport = false;
        o.CaptureBreadcrumbs = true;
        o.CaptureLogs = true;
        o.ViewHierarchyEnabled = true;
        if (crashScenario && string.Equals(cfg.CrashSignals, "all", StringComparison.OrdinalIgnoreCase))
        {
            o.CrashSignals = BugseeCrashSignals.All;
        }
        return o;
    }

    private static async Task<bool> Launch(LaunchConfig cfg, bool crashScenario)
    {
        // The app's own evidence posts to the harness endpoint are not what is under test: keep them out of every report (V finding, harness self-leak).
        Bugsee.SetNetworkEventFilter(e => cfg.IsHarnessUrl(e.Url) ? null : e);
        if (cfg.Scenario == "facade")
        {
            await Evidence.Post(cfg, "status-before", Bugsee.Status.ToString()).ConfigureAwait(false);
            Bugsee.StatusChanged += (_, e) => _ = Evidence.Post(cfg, "status-changed", e.PreviousStatus + ">" + e.Status);
            Bugsee.LifecycleEvent += (_, e) => _ = Evidence.Post(cfg, "lifecycle", e.Type.ToString());
        }
        var result = await Bugsee.LaunchAsync(LaunchConfig.PlaceholderToken, Options(cfg, crashScenario)).ConfigureAwait(false);
        await Evidence.Post(cfg, "launch-result", result.ToString()).ConfigureAwait(false);
        var launched = await Bugsee.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        await Evidence.Post(cfg, "launched", launched).ConfigureAwait(false);
        var v = Bugsee.Version;
        await Evidence.Post(cfg, "version", new { wrapper = v.WrapperVersion, native = v.NativeSdkVersion, build = v.NativeSdkBuild, supported = Bugsee.IsSupported, status = Bugsee.Status.ToString() }).ConfigureAwait(false);
        return launched;
    }

    public static async Task Run(LaunchConfig cfg)
    {
        await Evidence.Post(cfg, "start").ConfigureAwait(false);
        try
        {
            switch (cfg.Scenario)
            {
                case "smoke": await Smoke(cfg).ConfigureAwait(false); break;
                case "crash-managed-null": await CrashManagedNull(cfg).ConfigureAwait(false); break;
                case "crash-native": await CrashNative(cfg).ConfigureAwait(false); break;
                case "secure": await Secure(cfg).ConfigureAwait(false); break;
                case "facade": await Facade(cfg).ConfigureAwait(false); break;
                case "crash-hook-default": await CrashHook(cfg, optOut: false).ConfigureAwait(false); break;
                case "crash-hook-optout": await CrashHook(cfg, optOut: true).ConfigureAwait(false); break;
                case "vh": await ViewHierarchy(cfg).ConfigureAwait(false); break;
                case "idle": await Launch(cfg, true).ConfigureAwait(false); await Task.Delay(TimeSpan.FromSeconds(25)).ConfigureAwait(false); break;
                default: await Evidence.Post(cfg, "unknown-scenario", cfg.Scenario).ConfigureAwait(false); break;
            }
        }
        catch (Exception ex)
        {
            await Evidence.Post(cfg, "scenario-exception", ex.GetType().Name).ConfigureAwait(false);
        }
        await Evidence.Post(cfg, "done").ConfigureAwait(false);
    }

    private static async Task Smoke(LaunchConfig cfg)
    {
        if (!await Launch(cfg, false).ConfigureAwait(false)) { return; }
        await Evidence.Post(cfg, "event", Bugsee.Event("smoke-event", new Dictionary<string, object> { ["nonce"] = cfg.Nonce, ["n"] = 1 })).ConfigureAwait(false);
        Bugsee.Trace("smoke-trace", 42);
        await Evidence.Post(cfg, "trace", true).ConfigureAwait(false);
        Bugsee.Log("smoke-log " + cfg.Nonce, BugseeLogLevel.Info);
        await Evidence.Post(cfg, "log", true).ConfigureAwait(false);
        await Evidence.Post(cfg, "breadcrumb", Bugsee.AddBreadcrumb(new BugseeBreadcrumb("smoke-breadcrumb " + cfg.Nonce, "smoke"))).ConfigureAwait(false);
        await Evidence.Post(cfg, "attribute", Bugsee.SetAttribute("smoke-attr", cfg.Nonce)).ConfigureAwait(false);
        Bugsee.SetUserIdentifier("smoke-user-" + cfg.Nonce);
        try
        {
            throw new InvalidOperationException("smoke handled exception " + cfg.Nonce);
        }
        catch (InvalidOperationException ex)
        {
            await Evidence.Post(cfg, "handled-exception", await Bugsee.LogException(ex).ConfigureAwait(false)).ConfigureAwait(false);
        }
        var report = await Bugsee.CreateReportAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        await Evidence.Post(cfg, "report-created", report != null).ConfigureAwait(false);
        if (report != null)
        {
            report.Summary = "smoke-" + cfg.Nonce;
            report.Description = "smoke report";
            report.Labels = new List<string> { "smoke", "dotnet-sample" };
            report.Severity = BugseeSeverityLevel.High;
            Bugsee.Upload(report);
            await Evidence.Post(cfg, "report-uploaded", true).ConfigureAwait(false);
        }
        await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
    }

    // The abort-hook scenario (PR #10 P2): after launch, a SECOND AppDomain.UnhandledException subscriber and (Android) a Java default uncaught handler
    // marker are registered, then an unhandled managed exception is thrown on a background thread. Each marker posts evidence synchronously (the process is dying).
    // The Java marker wraps the previous default handler and posts "java-before-previous" / "java-after-previous": "after" is what the abort would cut off.
    private static async Task CrashHook(LaunchConfig cfg, bool optOut)
    {
        if (!await Launch(cfg, true).ConfigureAwait(false)) { return; }
        // LaunchAsync does not install the hooks in this branch (docs/facade/p5-requests.md, "To P2"), so the scenario installs them itself, BEFORE its own later subscriber.
        Bugsee.InstallExceptionHandlers(optOut ? BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort : BugseeExceptionHandlers.Default);
        await Evidence.Post(cfg, "abort-mode", optOut ? "optout" : "default").ConfigureAwait(false);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Evidence.Post(cfg, "later-subscriber-ran", new { terminating = e.IsTerminating }).GetAwaiter().GetResult();
#if ANDROID
        var previous = Java.Lang.Thread.DefaultUncaughtExceptionHandler;
        Java.Lang.Thread.DefaultUncaughtExceptionHandler = new JavaChainMarker(cfg, previous);
        await Evidence.Post(cfg, "java-marker-installed", previous != null).ConfigureAwait(false);
#endif
        await Evidence.Post(cfg, "throwing", true).ConfigureAwait(false);
        var worker = new System.Threading.Thread(() => throw new InvalidOperationException("abort-hook-verify")) { IsBackground = true };
        worker.Start();
        await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        await Evidence.Post(cfg, "process-survived", true).ConfigureAwait(false);
    }

#if ANDROID
    private sealed class JavaChainMarker : Java.Lang.Object, Java.Lang.Thread.IUncaughtExceptionHandler
    {
        private readonly LaunchConfig _cfg;
        private readonly Java.Lang.Thread.IUncaughtExceptionHandler? _previous;

        public JavaChainMarker(LaunchConfig cfg, Java.Lang.Thread.IUncaughtExceptionHandler? previous)
        {
            _cfg = cfg;
            _previous = previous;
        }

        public void UncaughtException(Java.Lang.Thread? t, Java.Lang.Throwable? e)
        {
            Evidence.Post(_cfg, "java-before-previous", true).GetAwaiter().GetResult();
            _previous?.UncaughtException(t!, e!);
            Evidence.Post(_cfg, "java-after-previous", true).GetAwaiter().GetResult();
        }
    }
#endif

    private static async Task CrashManagedNull(LaunchConfig cfg)
    {
        if (!await Launch(cfg, true).ConfigureAwait(false)) { return; }
        Bugsee.Event("before-null");
        string? s = null;
        try
        {
            _ = s!.Length;
        }
        catch (NullReferenceException)
        {
            await Evidence.Post(cfg, "caught-nre", true).ConfigureAwait(false);
        }
        var zero = int.Parse("0");
        try
        {
            _ = 1 / zero;
        }
        catch (DivideByZeroException)
        {
            await Evidence.Post(cfg, "caught-div0", true).ConfigureAwait(false);
        }
        Bugsee.Event("after-null");
        await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        await Evidence.Post(cfg, "survived", true).ConfigureAwait(false);
    }

    private static async Task CrashNative(LaunchConfig cfg)
    {
        if (!await Launch(cfg, true).ConfigureAwait(false)) { return; }
        Bugsee.Event("before-native-crash");
        await Task.Delay(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        await Evidence.Post(cfg, "raising", cfg.Signal).ConfigureAwait(false);
        NativeCrash.Raise(cfg.Signal);
        await Evidence.Post(cfg, "returned-from-native-crash", true).ConfigureAwait(false);
    }

    private static async Task Secure(LaunchConfig cfg)
    {
        if (!await Launch(cfg, false).ConfigureAwait(false)) { return; }
        await Task.Delay(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        await UploadReport(cfg, "secure-").ConfigureAwait(false);
    }

    private static async Task ViewHierarchy(LaunchConfig cfg)
    {
        if (!await Launch(cfg, false).ConfigureAwait(false)) { return; }
        await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        Bugsee.CaptureViewHierarchy();
        await Evidence.Post(cfg, "vh-requested", true).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        await UploadReport(cfg, "vh-").ConfigureAwait(false);
    }

    private static async Task UploadReport(LaunchConfig cfg, string prefix)
    {
        var report = await Bugsee.CreateReportAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        await Evidence.Post(cfg, "report-created", report != null).ConfigureAwait(false);
        if (report == null) { return; }
        report.Summary = prefix + cfg.Nonce;
        Bugsee.Upload(report);
        await Evidence.Post(cfg, "report-uploaded", true).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
    }

    private sealed class LimitsHandler : IBugseeReportHandler
    {
        private readonly LaunchConfig _cfg;
        public LimitsHandler(LaunchConfig cfg) { _cfg = cfg; }

        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => default;

        public async ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            // 3 MiB (accepted), 3 MiB + 1 (refused), four small (accepted: five in all), one more (refused)
            var sizes = new[] { 3 * 1024 * 1024, 3 * 1024 * 1024 + 1, 10, 11, 12, 13, 14 };
            var results = new List<bool>();
            for (var i = 0; i < sizes.Length; i++)
            {
                results.Add(report.AddAttachment(new byte[sizes[i]], "att-" + i + ".bin"));
            }
            await Evidence.Post(_cfg, "attach-results", results).ConfigureAwait(false);
        }
    }

    private static async Task Facade(LaunchConfig cfg)
    {
        if (!await Launch(cfg, false).ConfigureAwait(false)) { return; }
        var seen = new System.Collections.Concurrent.ConcurrentQueue<string>();
        Bugsee.SetLogFilter(e => { if (e.Text.Contains(cfg.Nonce)) { seen.Enqueue(e.Text); } return e.Text.Contains("SECRET-LOG") ? new BugseeLogEvent("[redacted]", e.Level) : e; });
        Bugsee.InstallTraceListener();
        Bugsee.CaptureConsole(true);
        Bugsee.Log("facade-keep " + cfg.Nonce, BugseeLogLevel.Info);
        Bugsee.Log("SECRET-LOG-api-" + cfg.Nonce, BugseeLogLevel.Info);
        Console.WriteLine("SECRET-LOG-console-" + cfg.Nonce);
        System.Diagnostics.Trace.WriteLine("facade-trace " + cfg.Nonce);
        Console.WriteLine("facade-console " + cfg.Nonce);
        await Task.Delay(1000).ConfigureAwait(false);

        Bugsee.StartBlackout();
        var during = Bugsee.IsBlackout;
        Bugsee.AddSecureRect(new BugseeSecureRect(10, 400, 300, 100));
        Bugsee.EndBlackout();
        await Evidence.Post(cfg, "blackout", new { during, after = Bugsee.IsBlackout }).ConfigureAwait(false);

        try
        {
            using var http = new System.Net.Http.HttpClient(new BugseeHttpMessageHandler()) { Timeout = TimeSpan.FromSeconds(5) };
            http.DefaultRequestHeaders.Add("Authorization", "Bearer facade-secret-" + cfg.Nonce);
            await http.GetAsync("http://127.0.0.1:9/facade-dead-port").ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await Evidence.Post(cfg, "http-dead-port", ex.GetType().Name).ConfigureAwait(false);
        }

        await Evidence.Post(cfg, "filter-seen", seen.ToArray()).ConfigureAwait(false);
        Bugsee.SetReportHandler(new LimitsHandler(cfg));
        Bugsee.Upload("facade-" + cfg.Nonce, "facade report", BugseeSeverityLevel.Medium, new List<string> { "facade" });
        await Evidence.Post(cfg, "report-uploaded", true).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
    }
}
