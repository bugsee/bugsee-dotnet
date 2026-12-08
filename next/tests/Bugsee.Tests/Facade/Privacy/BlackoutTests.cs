using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Tests.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Privacy;

/// <summary>Plan K1: blackout.</summary>
public class BlackoutTests
{
    [Fact]
    public void StartEndAndIsBlackoutForwardToNative()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Assert.False(Bugsee.IsBlackout);
            Bugsee.StartBlackout();
            Assert.True(fake.Blackout);
            Assert.True(Bugsee.IsBlackout);
            Bugsee.EndBlackout();
            Assert.False(fake.Blackout);
            Assert.False(Bugsee.IsBlackout);
        }
    }

    [Fact]
    public void PauseAndResumeAreObsoleteAliasesOfBlackout()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
#pragma warning disable CS0618
            Bugsee.Pause();
            Assert.True(fake.Blackout);
            Bugsee.Resume();
            Assert.False(fake.Blackout);
            Bugsee.GetInstance().Pause();
            Assert.True(fake.Blackout);
            Bugsee.GetInstance().Resume();
#pragma warning restore CS0618
            Assert.False(fake.Blackout);
        }
    }

    [Fact]
    public void TheInstanceFormSharesTheState()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            var instance = Bugsee.GetInstance();
            instance.StartBlackout();
            Assert.True(instance.IsBlackout);
            Assert.True(Bugsee.IsBlackout);
            instance.EndBlackout();
            Assert.False(Bugsee.IsBlackout);
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(privacy: new FakePrivacy { Throws = true }))
        {
            Bugsee.StartBlackout();
            Bugsee.EndBlackout();
            Assert.False(Bugsee.IsBlackout);
        }
        Assert.Equal(3, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void WithoutANativeSdkTheFlagIsKeptInMemory()
    {
        using (P3Runtime.With(platform: null))
        {
            Assert.False(Bugsee.IsBlackout);
            Bugsee.StartBlackout();
            Assert.True(Bugsee.IsBlackout);
            Bugsee.EndBlackout();
            Assert.False(Bugsee.IsBlackout);
        }
    }
}
