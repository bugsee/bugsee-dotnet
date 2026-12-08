using System;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>Design rule 3: a public member never throws into app code, and says why only in terms that carry no value.</summary>
public class GuardTests
{
    private static InvalidOperationException Boom() => new("SECRET-VALUE-123 from native");

    [Fact]
    public void RunReturnsTheBodyResult()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.Equal(7, Guard.Run(() => 7, -1));
        Assert.Empty(log.Messages);
    }

    [Fact]
    public void RunReturnsTheFallbackWhenTheBodyThrows()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.Equal(-1, Guard.Run<int>(() => throw Boom(), -1));
    }

    [Fact]
    public void RunWarnsWithMemberAndExceptionClassButNeverTheMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        Guard.Run<int>(() => throw Boom(), -1, "SetThing");
        var line = Assert.Single(log.Messages);
        Assert.Contains("SetThing", line);
        Assert.Contains("System.InvalidOperationException", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void VoidRunSwallowsAndWarns()
    {
        using var log = FacadeDiagnostics.Capture();
        Guard.Run(() => throw Boom(), "DoThing");
        Assert.Single(log.Messages);
    }

    [Fact]
    public void ACrashingSinkNeverEscapes()
    {
        using var log = FacadeDiagnostics.Capture(throwOnWrite: true);
        Assert.Equal(-1, Guard.Run<int>(() => throw Boom(), -1));
        Guard.Run(() => throw Boom());
    }

    [Fact]
    public void InvalidArgumentReturnsFalseAndNamesTheParameterNotAValue()
    {
        using var log = FacadeDiagnostics.Capture();
        var result = Guard.InvalidArgument("appToken", "Launch");
        Assert.False(result);
        var line = Assert.Single(log.Messages);
        Assert.Contains("Launch", line);
        Assert.Contains("appToken", line);
    }

    [Fact]
    public void CallbackThatThrowsFailsClosedAndSaysSo()
    {
        using var log = FacadeDiagnostics.Capture();
        var kept = Guard.Callback<bool>(() => throw Boom(), failClosed: false, "SetLogFilter");
        Assert.False(kept);
        var line = Assert.Single(log.Messages);
        Assert.Contains("SetLogFilter", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void CallbackResultPassesThrough()
    {
        Assert.True(Guard.Callback(() => true, false));
    }

    [Fact]
    public async Task RunAsyncReturnsTheResult()
    {
        Assert.Equal(5, await Guard.RunAsync(() => Task.FromResult(5), -1));
    }

    [Fact]
    public async Task RunAsyncTurnsASynchronousThrowIntoTheFallback()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.Equal(-1, await Guard.RunAsync<int>(() => throw Boom(), -1, "LaunchAsync"));
        Assert.Single(log.Messages);
    }

    [Fact]
    public async Task RunAsyncTurnsAFaultedTaskIntoTheFallback()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.Equal(-1, await Guard.RunAsync<int>(() => Task.FromException<int>(Boom()), -1, "LaunchAsync"));
        var line = Assert.Single(log.Messages);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public async Task RunAsyncTurnsACanceledTaskIntoTheFallback()
    {
        using var cts = new System.Threading.CancellationTokenSource();
        cts.Cancel();
        Assert.Equal(-1, await Guard.RunAsync<int>(() => Task.FromCanceled<int>(cts.Token), -1));
    }

    [Fact]
    public async Task RunAsyncTurnsANullTaskIntoTheFallback()
    {
        Assert.Equal(-1, await Guard.RunAsync<int>(() => null!, -1));
    }

    [Fact]
    public async Task NonGenericRunAsyncNeverFaults()
    {
        await Guard.RunAsync(() => Task.FromException(Boom()));
        await Guard.RunAsync(() => throw Boom());
        await Guard.RunAsync(() => null!);
    }
}
