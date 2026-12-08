using System;
using Xunit;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>Skipped unless BUGSEE_DEVICE_SMOKE=1 (a real run directory is needed).</summary>
public sealed class DeviceFactAttribute : FactAttribute
{
    public DeviceFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BUGSEE_DEVICE_SMOKE") != "1")
        {
            Skip = "device smoke: set BUGSEE_DEVICE_SMOKE=1 and BUGSEE_DEVICE_RUNS=<dir with one run directory per scenario>";
        }
    }
}
