using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Plan B1: SetUserIdentifier / GetUserIdentifier / ClearUserIdentifier, Email as an obsolete alias.</summary>
public class UserIdentifierTests
{
    [Fact]
    public void SetForwardsTheIdentifierToNativeAndGetReadsItBack()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.SetUserIdentifier("user-1");
            Assert.Equal("user-1", fake.UserIdentifier);
            Assert.Equal("user-1", Bugsee.GetUserIdentifier());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NullAndEmptyClearTheIdentifier(string? clear)
    {
        var fake = new FakeData { UserIdentifier = "old" };
        using (P3Runtime.With(fake))
        {
            Bugsee.SetUserIdentifier(clear);
            Assert.Null(fake.UserIdentifier);
            Assert.Null(Bugsee.GetUserIdentifier());
        }
    }

    [Fact]
    public void ANativeEmptyStringReadsAsNull()
    {
        var fake = new FakeData { UserIdentifier = "" };
        using (P3Runtime.With(fake))
        {
            Assert.Null(Bugsee.GetUserIdentifier());
        }
    }

    [Fact]
    public void ClearForwardsToNative()
    {
        var fake = new FakeData { UserIdentifier = "u" };
        using (P3Runtime.With(fake))
        {
            Bugsee.ClearUserIdentifier();
            Assert.Null(fake.UserIdentifier);
            Assert.Contains("ClearUserIdentifier", fake.Calls);
        }
    }

    [Fact]
    public void ALoneSurrogateIsReplacedBeforeItCrossesToNative()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.SetUserIdentifier("a\uD800b");
            Assert.Equal("a�b", fake.UserIdentifier);
        }
    }

    [Fact]
    public void EmailIsAnObsoleteAliasOfTheUserIdentifier()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
#pragma warning disable CS0618
            Bugsee.Email = "me@example.test";
            Assert.Equal("me@example.test", fake.UserIdentifier);
            Assert.Equal("me@example.test", Bugsee.Email);
            Assert.Equal("me@example.test", Bugsee.GetInstance().Email);
            Bugsee.GetInstance().Email = null;
#pragma warning restore CS0618
            Assert.Null(fake.UserIdentifier);
        }
    }

    [Fact]
    public void TheInstanceFormForwardsToTheSameState()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            var instance = Bugsee.GetInstance();
            instance.SetUserIdentifier("via-instance");
            Assert.Equal("via-instance", Bugsee.GetUserIdentifier());
            Assert.Equal("via-instance", instance.GetUserIdentifier());
            instance.ClearUserIdentifier();
            Assert.Null(Bugsee.GetUserIdentifier());
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData { Throws = true };
        using (P3Runtime.With(fake))
        {
            Bugsee.SetUserIdentifier("x");
            Assert.Null(Bugsee.GetUserIdentifier());
            Bugsee.ClearUserIdentifier();
        }
        Assert.Equal(3, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
        Assert.Contains(log.Messages, m => m.Contains("SetUserIdentifier"));
    }

    [Fact]
    public void WithoutANativeSdkTheIdentifierIsKeptInMemory()
    {
        using (P3Runtime.With(platform: null))
        {
            Assert.Null(Bugsee.GetUserIdentifier());
            Bugsee.SetUserIdentifier("neutral");
            Assert.Equal("neutral", Bugsee.GetUserIdentifier());
            Bugsee.SetUserIdentifier("");
            Assert.Null(Bugsee.GetUserIdentifier());
            Bugsee.SetUserIdentifier("again");
            Bugsee.ClearUserIdentifier();
            Assert.Null(Bugsee.GetUserIdentifier());
        }
    }
}
