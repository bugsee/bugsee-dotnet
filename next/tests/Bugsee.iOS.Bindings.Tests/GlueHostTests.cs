using System;
using System.Diagnostics;
using System.IO;
using Xunit;

namespace Bugsee.iOS.Bindings.Tests;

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
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, stdout + stderr);
        Assert.Contains("glue host tests: all passed", stdout);
    }
}
