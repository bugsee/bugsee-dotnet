using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using BugseePlugin.Tests.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// V finding logs.filter-redacts-api: on Android the SDK does not run its log filter on a line written with Bugsee.Log, so the
/// wrapper runs the app's SetLogFilter filter itself (fail closed) when the seam says the native side does not.
/// </summary>
public class ExplicitLogFilterTests
{
    private sealed class Scope : IDisposable
    {
        private readonly IDisposable _override;

        public Scope(bool nativeFilters)
        {
            Native = new FakeNativeCapture { NativeFiltersExplicitLog = nativeFilters };
            Data = new FakeData();
            var rt = new FacadeRuntime(new FakeNativeCore(NativePlatform.Android));
            rt.UseData(Data);
            var time = new ManualTime();
            rt.UseCapture(Native, time, time);
            _override = FacadeRuntime.Override(rt);
        }

        public FakeNativeCapture Native { get; }
        public FakeData Data { get; }
        public void Dispose() => _override.Dispose();
    }

    [Fact]
    public void TheFilterRedactsALineWrittenWithBugseeLog()
    {
        using var s = new Scope(nativeFilters: false);
        Bugsee.SetLogFilter(e => e.Text.Contains("SECRET") ? new BugseeLogEvent("[redacted]", e.Level) : e);
        Bugsee.Log("SECRET-LOG-api-1", BugseeLogLevel.Info);
        Assert.Equal(("[redacted]", BugseeLogLevel.Info), s.Data.LastLog!.Value);
    }

    [Fact]
    public void TheFilterCanDropALineWrittenWithBugseeLog()
    {
        using var s = new Scope(nativeFilters: false);
        Bugsee.SetLogFilter(e => null);
        Bugsee.Log("anything");
        Assert.Null(s.Data.LastLog);
    }

    [Fact]
    public void AFilterThatThrowsDropsTheLine()
    {
        using var s = new Scope(nativeFilters: false);
        Bugsee.SetLogFilter((Func<BugseeLogEvent, BugseeLogEvent?>)(e => throw new InvalidOperationException("SECRET-LOG-api-2")));
        Bugsee.Log("SECRET-LOG-api-2");
        Assert.Null(s.Data.LastLog);
    }

    [Fact]
    public void AKeptLineIsRecordedOnceAndTheFilterSeesItOnce()
    {
        using var s = new Scope(nativeFilters: false);
        var seen = new List<string>();
        Bugsee.SetLogFilter(e => { seen.Add(e.Text); return e; });
        Bugsee.Log("keep me");
        Assert.Equal(new[] { "keep me" }, seen);
        Assert.Equal("keep me", s.Data.LastLog!.Value.Message);
    }

    [Fact]
    public void WhenTheNativeSdkFiltersExplicitLogsTheWrapperDoesNotRunTheFilterAgain()
    {
        using var s = new Scope(nativeFilters: true);
        var seen = new List<string>();
        Bugsee.SetLogFilter(e => { seen.Add(e.Text); return e; });
        Bugsee.Log("keep me");
        Assert.Empty(seen);
        Assert.Equal("keep me", s.Data.LastLog!.Value.Message);
    }

    [Fact]
    public void WithoutAFilterTheLineGoesStraightThrough()
    {
        using var s = new Scope(nativeFilters: false);
        Bugsee.Log("plain");
        Assert.Equal("plain", s.Data.LastLog!.Value.Message);
    }
}
