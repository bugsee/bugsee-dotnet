using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Tests.Channel;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// Phase (b): how the native adapter learns that a log line is one the wrapper itself is submitting (the SDK may run its
/// filter synchronously on the submitting thread). Host-testable; the adapter only reads <see cref="SubmitScope.IsActive"/>.
/// </summary>
public class SubmitScopeTests
{
    private static (CaptureEngine Engine, FakeNativeCapture Native) Make()
    {
        var native = new FakeNativeCapture();
        var time = new ManualTime();
        return (new CaptureEngine(native, time, time), native);
    }

    [Fact]
    public void IsNotActiveOutsideASubmit()
    {
        Assert.False(SubmitScope.IsActive);
    }

    [Fact]
    public void IsActiveWhileTheEngineSubmitsALineAndNotAfter()
    {
        var (engine, native) = Make();
        var seen = new System.Collections.Generic.List<bool>();
        native.Channel_.OnCall = _ => seen.Add(SubmitScope.IsActive);
        Assert.True(engine.AddLog("t", "line", LogLevel.Info, LogSource.StdOut));
        Assert.Equal(new[] { true }, seen);
        Assert.False(SubmitScope.IsActive);
    }

    [Fact]
    public void IsClearedWhenTheSubmitThrows()
    {
        var (engine, native) = Make();
        native.Channel_.ThrowOnLog = true;
        try { engine.AddLog("t", "line", LogLevel.Info, LogSource.StdOut); } catch (Exception) { }
        Assert.False(SubmitScope.IsActive);
    }

    [Fact]
    public void NestedScopesUnwindOneByOne()
    {
        using (SubmitScope.Enter())
        {
            using (SubmitScope.Enter())
            {
                Assert.True(SubmitScope.IsActive);
            }
            Assert.True(SubmitScope.IsActive);
        }
        Assert.False(SubmitScope.IsActive);
    }

    [Fact]
    public void IsPerThread()
    {
        using (SubmitScope.Enter())
        {
            var other = true;
            var t = new System.Threading.Thread(() => other = SubmitScope.IsActive);
            t.Start();
            t.Join();
            Assert.False(other);
        }
    }
}
