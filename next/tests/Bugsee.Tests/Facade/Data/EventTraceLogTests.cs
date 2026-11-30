using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Plan C1-C3: Event, Trace, Log.</summary>
public class EventTraceLogTests
{
    [Fact]
    public void EventForwardsANameAndACopyOfTheParametersAndReturnsNativesAnswer()
    {
        var fake = new FakeData();
        var parameters = new Dictionary<string, object?> { ["plan"] = "pro", ["n"] = 2 };
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.Event("purchase", parameters));
            var (name, sent) = fake.LastEvent!.Value;
            Assert.Equal("purchase", name);
            Assert.NotSame(parameters, sent);
            Assert.Equal("pro", sent!["plan"]);
            parameters["plan"] = "changed";
            Assert.Equal("pro", sent["plan"]);

            fake.Answer = false;
            Assert.False(Bugsee.Event("purchase"));
        }
    }

    [Fact]
    public void EventWithoutParametersSendsNull()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.Event("tap"));
            Assert.Null(fake.LastEvent!.Value.Parameters);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EventWithoutANameIsRejectedWithoutReachingNative(string? name)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Event(name!));
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'name'", Assert.Single(log.Messages));
    }

    [Fact]
    public void EventWithAnInvalidPayloadIsDroppedAsAWholeAndWarnsWithTheParameterNameOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Event("e", new Dictionary<string, object?> { ["ok"] = 1, ["USER-KEY-9"] = double.NaN }));
        }
        Assert.Empty(fake.Calls);
        var line = Assert.Single(log.Messages);
        Assert.Contains("'parameters'", line);
        Assert.DoesNotContain("USER-KEY-9", line);
    }

    [Fact]
    public void EventSanitisesALoneSurrogateInTheName()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Event("a\uD800");
            Assert.Equal("a�", fake.LastEvent!.Value.Name);
        }
    }

    [Fact]
    public void TraceForwardsAValidValue()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Trace("latency", 12.5);
            Assert.Equal(("latency", (object)12.5), fake.LastTrace!.Value);
            Bugsee.Trace("state", "ready");
            Assert.Equal(("state", (object)"ready"), fake.LastTrace!.Value);
            Bugsee.Trace("flag", true);
            Assert.Equal(("flag", (object)true), fake.LastTrace!.Value);
        }
    }

    [Fact]
    public void TraceRejectsABadNameOrValueWithoutReachingNative()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Trace(null!, 1);
            Bugsee.Trace("", 1);
            Bugsee.Trace("t", null!);
            Bugsee.Trace("t", double.NaN);
            Bugsee.Trace("t", new object());
            Bugsee.Trace("t", new string('x', 1025));
        }
        Assert.Empty(fake.Calls);
        Assert.Equal(6, log.Messages.Count);
        Assert.Contains("'name'", log.Messages[0]);
        Assert.Contains("'value'", log.Messages[2]);
    }

    [Theory]
    [InlineData(BugseeLogLevel.Error)]
    [InlineData(BugseeLogLevel.Warning)]
    [InlineData(BugseeLogLevel.Info)]
    [InlineData(BugseeLogLevel.Debug)]
    [InlineData(BugseeLogLevel.Verbose)]
    public void LogForwardsEachKnownLevelUnchanged(BugseeLogLevel level)
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Log("line", level);
            Assert.Equal(("line", level), fake.LastLog!.Value);
        }
    }

    [Fact]
    public void LogDefaultsToDebug()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Log("line");
            Assert.Equal(BugseeLogLevel.Debug, fake.LastLog!.Value.Level);
        }
    }

    [Theory]
    [InlineData(BugseeLogLevel.Invalid)]
    [InlineData((BugseeLogLevel)99)]
    [InlineData((BugseeLogLevel)(-4))]
    public void LogRecordsAnUnknownLevelAsInfo(BugseeLogLevel level)
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Log("line", level);
            Assert.Equal(BugseeLogLevel.Info, fake.LastLog!.Value.Level);
        }
    }

    [Fact]
    public void LogRejectsANullMessageAndSanitisesALoneSurrogate()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Log(null!);
            Assert.Empty(fake.Calls);
            Bugsee.Log("a\uD800b");
            Assert.Equal("a�b", fake.LastLog!.Value.Message);
        }
        Assert.Contains("'message'", Assert.Single(log.Messages));
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData { Throws = true };
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Event("e"));
            Bugsee.Trace("t", 1);
            Bugsee.Log("l");
        }
        Assert.Equal(3, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void TheInstanceFormForwards()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            var instance = Bugsee.GetInstance();
            Assert.True(instance.Event("e"));
            instance.Trace("t", 1);
            instance.Log("l", BugseeLogLevel.Error);
            Assert.NotNull(fake.LastEvent);
            Assert.NotNull(fake.LastTrace);
            Assert.Equal(BugseeLogLevel.Error, fake.LastLog!.Value.Level);
        }
    }

    [Theory]
    [InlineData("Event")]
    [InlineData("Trace")]
    [InlineData("Log")]
    public void WithoutANativeSdkEachIsDroppedWithTheNeutralPlatformWarning(string member)
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(platform: null))
        {
            switch (member)
            {
                case "Event":
                    Assert.False(Bugsee.Event("e"));
                    break;
                case "Trace":
                    Bugsee.Trace("t", 1);
                    break;
                default:
                    Bugsee.Log("l");
                    break;
            }
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("no native Bugsee SDK", line);
        Assert.Contains(member, line);
    }
}
