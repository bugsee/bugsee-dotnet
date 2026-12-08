using System;
using BugseePlugin.Internal.Channel;
using Xunit;

namespace BugseePlugin.Tests.Channel;

public class ConsoleEchoTableTests
{
    private static (ConsoleEchoTable T, ManualTime Time) Make(EchoCaps? caps = null)
    {
        var time = new ManualTime();
        return (new ConsoleEchoTable(time, caps), time);
    }

    [Fact]
    public void ForwardedLineIsDroppedOnceAsItsEcho()
    {
        var (t, _) = Make();
        t.NoteForwarded("hello");
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("hello", false));
    }

    [Fact]
    public void ALaterLineWithTheSameTextIsADifferentLine()
    {
        var (t, _) = Make();
        t.NoteForwarded("hello");
        t.Classify("hello", false);
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("hello", false));
    }

    [Fact]
    public void TwoForwardsEarnTwoCredits()
    {
        var (t, _) = Make();
        t.NoteForwarded("x"); t.NoteForwarded("x");
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("x", false));
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("x", false));
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("x", false));
    }

    [Fact]
    public void ALineNeverForwardedIsNeverDropped()
    {
        var (t, _) = Make();
        t.NoteForwarded("other");
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("hello", false));
        Assert.Equal(1, t.CreditsFor("other"));
    }

    [Fact]
    public void ProtectedLineIsKeptEvenWhenTheTextMatches()
    {
        var (t, _) = Make();
        t.NoteForwarded("secret");
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("secret", isProtected: true));
    }

    [Fact]
    public void ProtectedLineConsumesTheCreditSoAGenuineLaterLineIsNeverLost()
    {
        var (t, _) = Make();
        t.NoteForwarded("secret");
        t.Classify("secret", isProtected: true);
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("secret", isProtected: false));
    }

    [Fact]
    public void TrailingNewlineFromStdoutStillMatches()
    {
        var (t, _) = Make();
        t.NoteForwarded("line");
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("line\n", false));
        t.NoteForwarded("line2\r\n");
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("line2", false));
        Assert.Equal("a\n", ConsoleEchoTable.Normalize("a\n\n"));
    }

    [Fact]
    public void CreditsExpireTowardASecondFilterCall()
    {
        var (t, time) = Make(new EchoCaps { CreditLifetime = TimeSpan.FromSeconds(5) });
        t.NoteForwarded("old");
        time.Advance(TimeSpan.FromSeconds(6));
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("old", false));
        Assert.Equal(0, t.DistinctTextCount);
    }

    [Fact]
    public void TooLongTextEarnsNoCredit()
    {
        var (t, _) = Make(new EchoCaps { MaxTextLength = 10 });
        t.NoteForwarded(new string('a', 11));
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify(new string('a', 11), false));
        t.NoteForwarded(new string('b', 10));
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify(new string('b', 10), false));
    }

    [Fact]
    public void PerTextCreditCapLeavesTheExtraEchoToTheFilter()
    {
        var (t, _) = Make(new EchoCaps { MaxCreditsPerText = 2 });
        for (var i = 0; i < 5; i++) t.NoteForwarded("x");
        Assert.Equal(2, t.CreditsFor("x"));
    }

    [Fact]
    public void DistinctTextCapEvictsTheOldestAndNeverDropsMoreThanForwarded()
    {
        var (t, time) = Make(new EchoCaps { MaxDistinctTexts = 2 });
        t.NoteForwarded("a"); time.Advance(TimeSpan.FromMilliseconds(1));
        t.NoteForwarded("b"); time.Advance(TimeSpan.FromMilliseconds(1));
        t.NoteForwarded("c");
        Assert.Equal(2, t.DistinctTextCount);
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify("a", false)); // evicted: filter runs twice, line kept
        Assert.Equal(EchoVerdict.DropAsEcho, t.Classify("c", false));
    }

    [Fact]
    public void NeverMoreDropsThanForwardsUnderAnyInterleaving()
    {
        var rnd = new Random(12345);
        for (var round = 0; round < 50; round++)
        {
            var (t, time) = Make(new EchoCaps { MaxDistinctTexts = 3, MaxCreditsPerText = 2, CreditLifetime = TimeSpan.FromMilliseconds(20) });
            var forwards = 0; var drops = 0;
            for (var i = 0; i < 300; i++)
            {
                var text = "t" + rnd.Next(5);
                switch (rnd.Next(3))
                {
                    case 0: t.NoteForwarded(text); forwards++; break;
                    case 1: if (t.Classify(text, rnd.Next(4) == 0) == EchoVerdict.DropAsEcho) drops++; break;
                    default: time.Advance(TimeSpan.FromMilliseconds(rnd.Next(10))); break;
                }
                Assert.True(drops <= forwards);
            }
        }
    }

    [Fact]
    public void NullTextIsHarmless()
    {
        var (t, _) = Make();
        t.NoteForwarded(null);
        Assert.Equal(EchoVerdict.NotAnEcho, t.Classify(null, false));
    }
}
