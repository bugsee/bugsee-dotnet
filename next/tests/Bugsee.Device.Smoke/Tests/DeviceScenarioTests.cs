using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Assertions;
using BugseePlugin.Device.Smoke.Evidence;
using Xunit;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>
/// Assertions over REAL run directories left by scripts/device/run_android.py. BUGSEE_DEVICE_RUNS holds one directory per scenario:
/// smoke, vh, secure, null, null-relaunch, segv, segv-relaunch, abrt, abrt-relaunch. Platform: BUGSEE_DEVICE_PLATFORM=android (default) or ios.
/// </summary>
public class DeviceScenarioTests
{
    private static RunEvidence Load(string name)
    {
        var root = Environment.GetEnvironmentVariable("BUGSEE_DEVICE_RUNS") ?? throw new InvalidOperationException("BUGSEE_DEVICE_RUNS is not set");
        var dir = Path.Combine(root, name);
        Assert.True(Directory.Exists(dir), "missing run directory " + dir);
        return RunEvidence.Load(dir);
    }

    private static string NativeVersion()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "versions.json"))) { dir = dir.Parent; }
        var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir!.FullName, "versions.json"))).RootElement;
        var platform = Environment.GetEnvironmentVariable("BUGSEE_DEVICE_PLATFORM") ?? "android";
        return json.GetProperty(platform).GetProperty("sdk").GetString()!;
    }

    private static DevicePlatform Platform() => (Environment.GetEnvironmentVariable("BUGSEE_DEVICE_PLATFORM") ?? "android") == "ios" ? DevicePlatform.Ios : DevicePlatform.Android;

    private static void AllPass(System.Collections.Generic.IReadOnlyList<Check> checks) => Assert.True(checks.Failed().Count == 0, "\n" + checks.Describe());

    [DeviceFact] public void Smoke() => AllPass(SmokeAssertions.Run(Load("smoke"), NativeVersion(), Platform()));

    [DeviceFact] public void Facade() => AllPass(FacadeAssertions.Run(Load("facade")));

    [DeviceFact] public void Secure_view() => AllPass(UiAssertions.SecureView(Load("secure"), new[] { "SECRET-TEXT-123" }, "secure-entry", Platform()));

    [DeviceFact] public void Secure_pixels() => AllPass(UiAssertions.SecurePixelsHidden(Load("secure")));

    [DeviceFact] public void Secure_video() => AllPass(UiAssertions.SecureVideoHidden(Load("secure")));

    [DeviceFact] public void View_hierarchy() => AllPass(UiAssertions.ViewHierarchy(Load("vh"), new[] { "SECRET-TEXT-123" }));

    [DeviceFact] public void Managed_null_is_not_a_crash() => AllPass(CrashAssertions.ManagedNullIsNotACrash(Load("null"), Load("null-relaunch")));

    [DeviceFact] public void Native_segv_is_reported() => AllPass(CrashAssertions.NativeCrashIsReported(Load("segv"), Load("segv-relaunch"), "SIGSEGV"));

    [DeviceFact] public void Native_abort_is_reported() => AllPass(CrashAssertions.NativeCrashIsReported(Load("abrt"), Load("abrt-relaunch"), "SIGABRT"));
}
