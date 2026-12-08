using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Channel;

public class LogSubmitterTests
{
    private sealed class Rig
    {
        public readonly ManualTime Time = new();
        public readonly ChannelHolder Holder;
        public readonly FakeChannel Channel;
        public readonly LogSubmitter Submitter;
        public readonly List<FilterOutcome> Outcomes = new();

        public Rig(ChannelCapabilities caps = ChannelCapabilities.Modern, bool launched = true, ChannelPlatformFacts? platform = null)
        {
            Holder = new ChannelHolder(scheduler: new InlineScheduler());
            Channel = new FakeChannel(platform, caps);
            Holder.OnChannelAvailable(Channel);
            if (launched) Holder.SetStatus(SdkStatus.Launched);
            Submitter = new LogSubmitter(Holder, new FilterPipeline<LogEvent>(Time, Outcomes.Add), Time);
        }
    }

    [Fact]
    public void AcceptedSourcesAreExactlyTheFive()
    {
        Assert.Equal(
            new[] { LogSource.Custom, LogSource.StdErr, LogSource.StdOut, LogSource.Unknown, LogSource.WebView }.OrderBy(x => x),
            LogSubmitter.AcceptedSources.OrderBy(x => x));
        Assert.Equal(5, Enum.GetValues(typeof(LogSource)).Length); // no source can exist that is not accepted
    }

    [Fact]
    public void MissingSourceBecomesCustomNotUnknown()
    {
        var r = new Rig();
        r.Submitter.Log("t", "m", LogLevel.Info, null);
        Assert.Equal(LogSource.Custom, r.Channel.Logs5.Single().Source);
    }

    [Fact]
    public void AnUndefinedSourceValueBecomesCustom()
    {
        var r = new Rig();
        r.Submitter.Log("t", "m", LogLevel.Info, (LogSource)98);
        Assert.Equal(LogSource.Custom, r.Channel.Logs5.Single().Source);
    }

    [Theory]
    [InlineData("WebView")]
    [InlineData("StdOut")]
    [InlineData("StdErr")]
    [InlineData("Unknown")]
    [InlineData("Custom")]
    public void AnAcceptedSourceIsKept(string sName)
    {
        var s = System.Enum.Parse<LogSource>(sName);
        var r = new Rig();
        r.Submitter.Log(null, "m", null, s);
        Assert.Equal(s, r.Channel.Logs5.Single().Source);
    }

    [Fact]
    public void StampsWithTheSdkClockWhenProduced()
    {
        var r = new Rig();
        r.Channel.Clock = () => 123456;
        r.Submitter.Log(null, "m", null, null);
        Assert.Equal(123456, r.Channel.Logs5.Single().TimestampMillis);
    }

    [Fact]
    public void TheStampIsTakenBeforeTheFilterNotWhenItAnswers()
    {
        var r = new Rig();
        var clock = 1000L;
        r.Channel.Clock = () => clock;
        Action<LogEvent?>? later = null;
        LogEvent? seen = null;
        r.Submitter.SetFilter((e, decide) => { seen = e; later = decide; });
        r.Submitter.Log(null, "slow", null, null);
        clock = 9000;
        Assert.Empty(r.Channel.Calls);
        later!(seen);
        Assert.Equal(1000, r.Channel.Logs5.Single().TimestampMillis);
    }

    [Fact]
    public void LinesProducedBeforeAnyChannelAreStampedAtProductionAndConvertedWhenSent()
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new LogSubmitter(holder, new FilterPipeline<LogEvent>(time), time);
        s.Log(null, "early1", null, null);            // t = 0
        time.Advance(TimeSpan.FromMilliseconds(100));
        s.Log(null, "early2", null, null);            // t = 100
        time.Advance(TimeSpan.FromMilliseconds(400));
        var ch = new FakeChannel { Clock = () => 10_000 };  // SDK clock when the backlog is sent; managed now = 500
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launching);
        // not one instant: the spread between the lines is preserved
        Assert.Equal(new long[] { 9_500, 9_600 }, ch.Logs5.Select(l => l.TimestampMillis));
    }

    [Fact]
    public void NoChannelAndNoSdkClockAtSendStillMeansTimestampNow()
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new LogSubmitter(holder, new FilterPipeline<LogEvent>(time), time);
        s.Log(null, "early", null, null);
        var ch = new FakeChannel(capabilities: ChannelCapabilities.TimestampedLog); // an SDK with no currentTimeMillis
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launching);
        Assert.Equal(-1, ch.Logs5.Single().TimestampMillis);
    }

    [Fact]
    public void ProductionReadingSurvivesAManagedFilterThatBuildsANewLine()
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new LogSubmitter(holder, new FilterPipeline<LogEvent>(time), time);
        s.SetFilter(ManagedFilters.FromSync<LogEvent>(e => new LogEvent(e.Tag, "redacted", e.Level, e.Source, e.TimestampMillis)));
        s.Log(null, "early", null, null);
        time.Advance(TimeSpan.FromMilliseconds(50));
        var ch = new FakeChannel { Clock = () => 1_000 };
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        Assert.Equal(950, ch.Logs5.Single().TimestampMillis);
        Assert.Equal("redacted", ch.Logs5.Single().Text);
    }

    [Fact]
    public void ALineWithAReadableClockAtProductionIsNotConverted()
    {
        var r = new Rig();
        r.Channel.Clock = () => 777;
        r.Submitter.Log(null, "a", null, null);
        r.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(777, r.Channel.Logs5.Single().TimestampMillis);
    }

    [Fact]
    public void PreLaunchLinesKeepTheirProductionStamp()
    {
        var r = new Rig(launched: false);
        r.Channel.Clock = () => 500;
        r.Submitter.Log(null, "a", null, null);
        r.Channel.Clock = () => 900;
        r.Submitter.Log(null, "b", null, null);
        r.Holder.SetStatus(SdkStatus.Launching);
        Assert.Equal(new long[] { 500, 900 }, r.Channel.Logs5.Select(l => l.TimestampMillis));
    }

    [Fact]
    public void UnreadableClockMeansTimestampNowNeverAMadeUpTime()
    {
        var r = new Rig();
        r.Channel.Clock = () => throw new InvalidOperationException();
        r.Submitter.Log(null, "m", null, null);
        Assert.Equal(-1, r.Channel.Logs5.Single().TimestampMillis);
        r.Channel.Clock = () => -5;
        r.Submitter.Log(null, "m2", null, null);
        Assert.Equal(-1, r.Channel.Logs5.Last().TimestampMillis);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1.0)]
    [InlineData(-0.5)]
    [InlineData(1e30)]
    public void UnusableSuppliedTimeBecomesMinusOne(double supplied)
    {
        Assert.Equal(-1, SdkClock.NormalizeSupplied(supplied));
        var r = new Rig();
        r.Submitter.Log(null, "m", null, null, supplied);
        Assert.Equal(-1, r.Channel.Logs5.Single().TimestampMillis);
    }

    [Fact]
    public void AMissingSuppliedTimeIsNotZero()
    {
        Assert.Equal(-1, SdkClock.NormalizeSupplied(null));
        Assert.Equal(0, SdkClock.NormalizeSupplied(0)); // an explicit zero is a real (old) time and is the caller's choice
        Assert.Equal(42, SdkClock.NormalizeSupplied(42.9));
    }

    [Fact]
    public void OldSdkWithoutTimestampedLogUsesTheFourArgumentForm()
    {
        var r = new Rig(ChannelCapabilities.None);
        r.Submitter.Log("t", "m", LogLevel.Warning, null);
        Assert.Empty(r.Channel.Logs5);
        var l = Assert.Single(r.Channel.Logs4);
        Assert.Equal("m", l.Text);
        Assert.Equal(LogSource.Custom, l.Source);
    }

    [Fact]
    public void AsOldSdkNeverGetsItsClockRead()
    {
        var r = new Rig(ChannelCapabilities.None);
        var reads = 0;
        r.Channel.Clock = () => { reads++; return 1; };
        r.Submitter.Log(null, "m", null, null);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void ManagedFilterRunsBeforeSubmitAndItsEditIsWhatCrosses()
    {
        var r = new Rig();
        r.Submitter.SetFilter(ManagedFilters.FromSync<LogEvent>(e => e.With("redacted", e.TimestampMillis)));
        r.Submitter.Log(null, "secret", null, null);
        Assert.Equal("redacted", r.Channel.Logs5.Single().Text);
    }

    [Fact]
    public void FilterThatThrowsDropsTheLineNeverThePlainOriginal()
    {
        var r = new Rig();
        r.Submitter.SetFilter((e, d) => throw new InvalidOperationException("secret detail"));
        r.Submitter.Log(null, "secret", null, null);
        Assert.Empty(r.Channel.Calls);
        Assert.Equal(new[] { FilterOutcome.DroppedFilterThrew }, r.Outcomes);
    }

    [Fact]
    public void NeverAnsweringFilterDropsAtTheDeadlineAndALateAnswerWritesNothing()
    {
        var r = new Rig();
        Action<LogEvent?>? decide = null;
        LogEvent? item = null;
        r.Submitter.SetFilter((e, d) => { item = e; decide = d; });
        r.Submitter.Log(null, "secret", null, null);
        r.Time.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(new[] { FilterOutcome.DroppedDeadline }, r.Outcomes);
        decide!(item);
        Assert.Empty(r.Channel.Calls);
        Assert.Equal(FilterOutcome.LateReplyIgnored, r.Outcomes.Last());
    }

    [Fact]
    public void SourceScanNoWallClockInTheStampingCode()
    {
        // Workbook 5.2.5: never a Date-now style clock. Scans this task's sources.
        foreach (var dir in new[] { "Channel", "Identity", "Lifecycle" })
        {
            var path = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", dir);
            foreach (var f in Directory.GetFiles(path, "*.cs"))
            {
                var text = File.ReadAllText(f);
                Assert.DoesNotContain("DateTime", text);
                Assert.DoesNotContain("Environment.TickCount", text);
                Assert.DoesNotContain("TimeProvider", text);
            }
        }
    }
}

public class NetworkSubmitterTests
{
    [Fact]
    public void AlwaysSubmitsWithRequiresFilteringTrue()
    {
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var ch = new FakeChannel();
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        var s = new NetworkSubmitter(holder, new FilterPipeline<NetworkEventRecord>(new ManualTime()));
        s.Add(T.Net("1"));
        s.SetFilter(ManagedFilters.FromSync<NetworkEventRecord>(e => e));
        s.Add(T.Net("2"));
        Assert.Equal(2, ch.Network.Count);
        Assert.All(ch.Network, n => Assert.True(n.RequiresFiltering));
    }

    [Fact]
    public void ManagedFilterDropFailsClosed()
    {
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var ch = new FakeChannel();
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        var s = new NetworkSubmitter(holder, new FilterPipeline<NetworkEventRecord>(new ManualTime()));
        s.SetFilter((e, d) => throw new InvalidOperationException());
        s.Add(T.Net("1"));
        Assert.Empty(ch.Network);
    }

    [Fact]
    public void IosHoldQueueReleasesAtLaunched()
    {
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var ch = new FakeChannel(ChannelPlatformFacts.Ios);
        holder.OnChannelAvailable(ch);
        var s = new NetworkSubmitter(holder, new FilterPipeline<NetworkEventRecord>(new ManualTime()));
        holder.SetStatus(SdkStatus.Launching);
        s.Add(T.Net("early"));
        Assert.Empty(ch.Network);
        holder.SetStatus(SdkStatus.Launched);
        Assert.Equal("early", ch.Network.Single().Event.Id);
    }
}

public class BreadcrumbSubmitterTests
{
    private static (BreadcrumbSubmitter S, FakeChannel Ch, ChannelHolder H) Make(
        ChannelPlatformFacts platform, ChannelCapabilities caps = ChannelCapabilities.Modern, BreadcrumbSdkFiltering mode = BreadcrumbSdkFiltering.Run)
    {
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var ch = new FakeChannel(platform, caps);
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        return (new BreadcrumbSubmitter(holder, new FilterPipeline<BreadcrumbRecord>(new ManualTime()), mode), ch, holder);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BreadcrumbsProducedBeforeAnyChannelAreConvertedAtSend(bool ios)
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new BreadcrumbSubmitter(holder, new FilterPipeline<BreadcrumbRecord>(time), BreadcrumbSdkFiltering.Run, time);
        s.Add(T.Crumb("e1"));
        time.Advance(TimeSpan.FromMilliseconds(30));
        s.Add(T.Crumb("e2"));
        time.Advance(TimeSpan.FromMilliseconds(70));
        var ch = new FakeChannel(ios ? ChannelPlatformFacts.Ios : ChannelPlatformFacts.Android) { Clock = () => 5_000 };
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        Assert.Equal(new long[] { 4_900, 4_930 }, ch.Crumbs.Select(c => c.Crumb.TimestampMillis));
    }

    [Fact]
    public void BreadcrumbProductionReadingSurvivesAManagedFilterThatBuildsANewRecord()
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new BreadcrumbSubmitter(holder, new FilterPipeline<BreadcrumbRecord>(time), BreadcrumbSdkFiltering.Run, time);
        s.SetFilter(ManagedFilters.FromSync<BreadcrumbRecord>(c => new BreadcrumbRecord(c.Category, c.Type, "redacted", c.Level, c.Data, c.TimestampMillis)));
        s.Add(T.Crumb("early"));
        time.Advance(TimeSpan.FromMilliseconds(50));
        var ch = new FakeChannel { Clock = () => 1_000 };
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        Assert.Equal(950, ch.Crumbs.Single().Crumb.TimestampMillis);
        Assert.Equal("redacted", ch.Crumbs.Single().Crumb.Message);
    }

    [Fact]
    public void BreadcrumbWithoutAnySdkClockAtSendIsZeroSoTheSdkStamps()
    {
        var time = new ManualTime();
        var holder = new ChannelHolder(scheduler: new InlineScheduler());
        var s = new BreadcrumbSubmitter(holder, new FilterPipeline<BreadcrumbRecord>(time), BreadcrumbSdkFiltering.Run, time);
        s.Add(T.Crumb("e"));
        var ch = new FakeChannel(capabilities: ChannelCapabilities.TimestampedLog);
        holder.OnChannelAvailable(ch);
        holder.SetStatus(SdkStatus.Launched);
        Assert.Equal(0, ch.Crumbs.Single().Crumb.TimestampMillis);
    }

    [Theory]
    [InlineData("verbose")]
    [InlineData("trace")]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("warn")]
    public void UnknownLevelNamesAreRejectedBeforeAnythingCrosses(string level)
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android);
        Assert.Equal(BreadcrumbSubmitter.BreadcrumbResult.RejectedLevel, s.Add(T.Crumb("m", level)));
        Assert.Empty(ch.Calls);
    }

    [Theory]
    [InlineData("debug")]
    [InlineData("INFO")]
    [InlineData("warning")]
    [InlineData("error")]
    [InlineData("fatal")]
    [InlineData(null)]
    public void KnownLevelNamesAndNullAreAccepted(string? level)
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Ios);
        Assert.Equal(BreadcrumbSubmitter.BreadcrumbResult.Accepted, s.Add(T.Crumb("m", level)));
        Assert.Single(ch.Crumbs);
    }

    [Fact]
    public void FilterRewritingTheLevelToAnUnknownNameIsDroppedAndCounted()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android);
        s.SetFilter(ManagedFilters.FromSync<BreadcrumbRecord>(c => new BreadcrumbRecord(c.Category, c.Type, c.Message, "bogus", c.Data, c.TimestampMillis)));
        s.Add(T.Crumb("m"));
        Assert.Empty(ch.Crumbs);
        Assert.Equal(1, s.RejectedAfterFilterCount);
    }

    [Fact]
    public void DefaultKeepsTheSdkFilterRunning()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android);
        s.Add(T.Crumb("m"));
        Assert.True(ch.Crumbs.Single().RequiresFiltering);
    }

    [Fact]
    public void SkipModeSendsFalseOnlyWhereTheSdkCanHonourIt()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android, mode: BreadcrumbSdkFiltering.Skip);
        s.Add(T.Crumb("m"));
        Assert.False(ch.Crumbs.Single().RequiresFiltering);

        var (s2, ch2, _) = Make(ChannelPlatformFacts.Android, ChannelCapabilities.None, BreadcrumbSdkFiltering.Skip);
        s2.Add(T.Crumb("m"));
        Assert.True(ch2.Crumbs.Single().RequiresFiltering); // old SDK: degrade to the filtering form, never skip
    }

    [Fact]
    public void ManagedFilterRunsFirstAndFailsClosed()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android);
        s.SetFilter((c, d) => throw new InvalidOperationException());
        s.Add(T.Crumb("m"));
        Assert.Empty(ch.Calls);
    }

    [Theory]
    // platform, supplied, now, expected
    [InlineData("Ios", 500L, 1000L, 500L)]      // valid in range: as is
    [InlineData("Ios", 0L, 1000L, 1000L)]       // zero: channel clock
    [InlineData("Ios", -7L, 1000L, 1000L)]      // negative: channel clock
    [InlineData("Ios", 1001L, 1000L, 1000L)]    // later than now: channel clock
    [InlineData("Ios", 1000L, 1000L, 1000L)]
    [InlineData("Android", 500L, 1000L, 500L)]  // valid in range: as is
    [InlineData("Android", 0L, 1000L, 0L)]      // zero: 0, SDK stamps
    [InlineData("Android", -7L, 1000L, 0L)]
    [InlineData("Android", 1001L, 1000L, 0L)]   // future: 0, never Date-now
    public void TimestampRulesPerPlatform(string platformName, long supplied, long now, long expected)
    {
        var platform = System.Enum.Parse<ChannelPlatform>(platformName);
        var ch = new FakeChannel(platform == ChannelPlatform.Ios ? ChannelPlatformFacts.Ios : ChannelPlatformFacts.Android) { Clock = () => now };
        Assert.Equal(expected, BreadcrumbSubmitter.ResolveTimestamp(platform, supplied, ch));
    }

    [Theory]
    [InlineData("Ios")]
    [InlineData("Android")]
    public void WithoutAReadableClockTheTimestampIsZero(string platformName)
    {
        var platform = System.Enum.Parse<ChannelPlatform>(platformName);
        Assert.Equal(0, BreadcrumbSubmitter.ResolveTimestamp(platform, 500, null));
        var ch = new FakeChannel(ChannelPlatformFacts.Android, ChannelCapabilities.None);
        Assert.Equal(0, BreadcrumbSubmitter.ResolveTimestamp(platform, 500, ch));
    }

    [Fact]
    public void ACrumbWithoutATimeIsStampedFromTheChannelClockWhenProduced()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Android);
        ch.Clock = () => 777;
        s.Add(T.Crumb("m"));
        Assert.Equal(777, ch.Crumbs.Single().Crumb.TimestampMillis);
    }

    [Fact]
    public void AFutureSuppliedTimeOnIosIsReplacedByTheSdkClockAtSend()
    {
        var (s, ch, _) = Make(ChannelPlatformFacts.Ios);
        ch.Clock = () => 1000;
        s.Add(T.Crumb("m", ts: 999999));
        Assert.Equal(1000, ch.Crumbs.Single().Crumb.TimestampMillis);
    }
}
