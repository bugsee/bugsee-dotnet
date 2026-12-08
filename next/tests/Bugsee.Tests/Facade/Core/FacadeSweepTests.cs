using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

public static class SweepFixtureThrows
{
    public static bool Boom() => throw new InvalidOperationException("x");

    public static Task<bool> BoomAsync() => Task.FromException<bool>(new InvalidOperationException("x"));

    public static int Prop => throw new InvalidOperationException("x");

    public static string Echo(string text) => text.Trim();
}

public static class SweepFixtureClean
{
    public static bool Fine(string? text) => text == null;

    public static Task<int> FineAsync(System.Threading.CancellationToken token) => Task.FromResult(1);

    public static int Count => 3;
}

/// <summary>
/// Design rules 3 and 9, facade plan 5.1. Every public member is invoked by reflection with nulls and defaults, on the
/// neutral platform and over a native seam that throws on every read; no exception may escape and no task may fault.
/// The fixtures prove the sweep itself can fail.
/// </summary>
public class FacadeSweepTests
{
    [Fact]
    public void TheSweepSeesASynchronousThrow()
    {
        var r = FacadeSweep.Run(typeof(SweepFixtureThrows), null);
        Assert.Contains(r.Failures, f => f.Contains("Boom") && !f.Contains("BoomAsync"));
    }

    [Fact]
    public void TheSweepSeesAFaultedTask()
    {
        Assert.Contains(FacadeSweep.Run(typeof(SweepFixtureThrows), null).Failures, f => f.Contains("BoomAsync"));
    }

    [Fact]
    public void TheSweepSeesAThrowingPropertyGetter()
    {
        Assert.Contains(FacadeSweep.Run(typeof(SweepFixtureThrows), null).Failures, f => f.Contains("Prop"));
    }

    [Fact]
    public void TheSweepPassesNullsSoANullArgumentThrowIsSeen()
    {
        Assert.Contains(FacadeSweep.Run(typeof(SweepFixtureThrows), null).Failures, f => f.Contains("Echo"));
    }

    [Fact]
    public void ACleanTypeHasNoFailuresAndEveryMemberWasInvoked()
    {
        var r = FacadeSweep.Run(typeof(SweepFixtureClean), null);
        Assert.Empty(r.Failures);
        Assert.Equal(3, r.Invoked);
    }

    private static int PublicApiCount(Type t) =>
        t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Count(m => !m.IsSpecialName || m.Name.StartsWith("get_", StringComparison.Ordinal));

    [Fact]
    public void NeutralPlatformStaticSweepHasNoFailuresAndCoversEveryMember()
    {
        var r = FacadeSweep.Run(typeof(Bugsee), null);
        Assert.Empty(r.Failures);
        Assert.Equal(PublicApiCount(typeof(Bugsee)), r.Invoked);
        Assert.True(r.Invoked >= 2);
    }

    [Fact]
    public void NeutralPlatformInstanceSweepHasNoFailuresAndCoversEveryMember()
    {
        var r = FacadeSweep.Run(typeof(IBugsee), Bugsee.GetInstance());
        Assert.Empty(r.Failures);
        Assert.Equal(PublicApiCount(typeof(IBugsee)), r.Invoked);
        Assert.True(r.Invoked >= 1);
    }

    [Fact]
    public void ThrowingNativeSweepOverTheStaticAndTheInstanceForm()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeCore(NativePlatform.Android) { ThrowOnRead = true };
        using (FacadeRuntime.Override(new FacadeRuntime(fake)))
        {
            var s = FacadeSweep.Run(typeof(Bugsee), null);
            var i = FacadeSweep.Run(typeof(IBugsee), Bugsee.GetInstance());
            Assert.Empty(s.Failures);
            Assert.Empty(i.Failures);
            Assert.True(s.Invoked >= 2 && i.Invoked >= 1);
        }
        Assert.True(fake.Reads > 0, "the sweep never reached the throwing seam");
        Assert.DoesNotContain(log.Messages, m => m.Contains("SECRET"));
    }
}
