using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace BugseePlugin.Tests.Crash;

/// <summary>
/// Runs the C harness (real signals in forked child processes, fake runtime and fake SDK) on this host. Needs a C compiler:
/// that is a hard requirement of the dev and CI hosts, so a missing one fails the test instead of hiding the native logic.
/// Host only: nothing here says anything about Mono, ART, debuggerd or a device.
/// </summary>
public class CrashGateNativeHarnessTests
{
    private static string Script => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.Android.Bindings", "crashgate", "scripts", "test-crashgate-host.sh");

    [Fact]
    public async Task TheHostHarnessPassesWithRealSignals()
    {
        Assert.True(File.Exists(Script), "scripts/test-crashgate-host.sh is missing");
        var psi = new ProcessStartInfo("bash", "\"" + Script + "\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        await process.WaitForExitAsync(cts.Token);
        var output = await stdout + await stderr;
        Assert.True(process.ExitCode == 0, output);
        Assert.Contains("ALL PASSED", output);
    }
}
