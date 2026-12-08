using System;
using System.Diagnostics;
using System.IO;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>Runs the glue on the Mac against a STUB of the SDK (glue-host-tests/). It executes the glue's own logic:
/// call-once guards, lifecycle prefix, launch options, the main-thread hop that never blocks. It says nothing about the
/// real SDK or a device.</summary>
public class GlueHostTests
{
    private sealed class MacFactAttribute : FactAttribute
    {
        public MacFactAttribute()
        {
            if (!OperatingSystem.IsMacOS() || !File.Exists("/usr/bin/xcrun"))
            {
                Skip = "needs macOS with the Xcode command line tools";
            }
        }
    }

    [MacFact]
    public void GlueLogicBehavesOnTheHostAgainstAStubSdk()
    {
        var psi = new ProcessStartInfo("/bin/bash") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add(Paths.BindingFile("scripts/test-glue-host.sh"));
        using var p = Process.Start(psi)!;
        // Both pipes drained concurrently so a burst on either cannot fill it and stall the child.
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            p.Kill(entireProcessTree: true);
            p.WaitForExit();
            Assert.Fail("glue host run timed out and was killed");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();
        Assert.True(p.ExitCode == 0, stdout + stderr);
        Assert.Contains("glue host tests: all passed", stdout);
    }
}
