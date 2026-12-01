using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BugseePlugin;

namespace SampleApp;

/// <summary>The scenarios the device smoke tests drive. Every step posts evidence to the mock ingest.</summary>
public static class Scenarios
{
    public static readonly string[] Names = { "smoke", "crash-managed-null", "crash-native", "secure", "vh", "idle" };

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
}
