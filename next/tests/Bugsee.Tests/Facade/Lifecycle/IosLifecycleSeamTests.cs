using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

internal sealed class RecordingIosSeam : IosLifecycleSeam
{
    public List<string> Calls { get; } = new();
    public Action<LifecycleEvent>? Sink;
    public IosFrameworkInfo Info = new("com.bugsee.Bugsee.ios", "7.1.0");
    public IosLaunchRequest? Request;
    public Action<bool>? Started;
    public Action? Stopped;
    public Exception? ThrowOnLaunch, ThrowOnSubscribe;
    public (string? Build, List<KeyValuePair<string, object?>> Context)? Refined;
    public (bool I, bool B)? Deleted;
    public Action<bool>? DeleteDone;
    public bool? OptionsHost;

    public override bool IsAvailable => true;
    protected override void DoEnsureStarted() => Calls.Add("ensure");
    protected override void DoSubscribe(Action<LifecycleEvent> events) { if (ThrowOnSubscribe != null) throw ThrowOnSubscribe; Calls.Add("subscribe"); Sink = events; }
    protected override IosFrameworkInfo DoReadFrameworkInfo() => Info;
    protected override void DoLaunch(IosLaunchRequest request, Action<bool> started)
    {
        if (ThrowOnLaunch != null) throw ThrowOnLaunch;
        Request = request; Started = started;
    }
    protected override void DoStop(Action stopped) { Stopped = stopped; }
    protected override void DoRefineIdentity(string? build, IEnumerable<KeyValuePair<string, object?>> context) => Refined = (build, context.ToList());
    protected override void DoDelete(bool i, bool b, Action<bool> completed) { Deleted = (i, b); DeleteDone = completed; }
    protected override IReadOnlyDictionary<string, object?>? DoReadOptions(bool host) { OptionsHost = host; return new Dictionary<string, object?>(); }
}

public class IosLifecycleSeamTests
{
    private static NativeLaunchRequest Request(CrashSignals? crash, params (string Key, object? Value)[] options) =>
        new("tok", new LaunchPlan(LaunchPlanFailure.None, options.ToDictionary(p => p.Key, p => p.Value), crash,
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), BugseeStartupHoldRelease.AfterFirstPublish));

    [Fact]
    public void IosHasNoStatusNdkBuildOrHold()
    {
        var seam = new RecordingIosSeam();
        Assert.Null(seam.ReadStatus());
        Assert.False(seam.AndroidNdkPresent);
        Assert.Null(seam.NativeSdkBuild);
        Assert.True(seam.ReleaseStartupHold());
    }

    [Fact]
    public void StartSubscribesOnceAndEnsuresEveryTime()
    {
        var seam = new RecordingIosSeam();
        seam.Start(_ => { });
        seam.Start(_ => { });
        Assert.Equal(new[] { "subscribe", "ensure", "ensure" }, seam.Calls);
    }

    [Fact]
    public void AFailedSubscribeIsRetriedByTheNextStart()
    {
        var seam = new RecordingIosSeam { ThrowOnSubscribe = new InvalidOperationException("x") };
        Assert.Throws<InvalidOperationException>(() => seam.Start(_ => { }));
        seam.ThrowOnSubscribe = null;
        seam.Start(_ => { });
        Assert.Equal(new[] { "subscribe", "ensure" }, seam.Calls);
    }

    [Fact]
    public void LaunchPassesTokenOptionsAndTheCrashMaskUnconverted()
    {
        var seam = new RecordingIosSeam();
        seam.Launch(Request(CrashSignals.Abrt, (OptionKeys.CaptureVideoFrameRate.Key, 2)), _ => { });
        Assert.Equal("tok", seam.Request!.Token);
        Assert.Equal(CrashSignals.Abrt, seam.Request.CrashSignals);
        Assert.Equal(2, seam.Request.Options![OptionKeys.CaptureVideoFrameRate.Key]);
    }

    [Fact]
    public void StartedRunsAtMostOnceAndAThrowIsNotStarted()
    {
        var seam = new RecordingIosSeam();
        var results = new List<bool>();
        seam.Launch(Request(null), results.Add);
        seam.Started!(true);
        seam.Started!(false);
        Assert.Equal(new[] { true }, results);

        var bad = new RecordingIosSeam { ThrowOnLaunch = new InvalidOperationException("x") };
        var r2 = new List<bool>();
        bad.Launch(Request(null), r2.Add);
        Assert.Equal(new[] { false }, r2);
    }

    [Fact]
    public void AThrowingStopCompletionNeverReachesTheNativeThread()
    {
        var seam = new RecordingIosSeam();
        seam.Stop(() => throw new InvalidOperationException("boom"));
        var ex = Record.Exception(() => seam.Stopped!());
        Assert.Null(ex);
    }

    [Fact]
    public void StopRunsItsCompletionOnce()
    {
        var seam = new RecordingIosSeam();
        var n = 0;
        seam.Stop(() => n++);
        seam.Stopped!();
        seam.Stopped!();
        Assert.Equal(1, n);
    }

    [Fact]
    public void RefineIdentityDropsTheVersionAndKeepsBuildAndContext()
    {
        var seam = new RecordingIosSeam();
        seam.RefineIdentity("9.9.9", "b1", new Dictionary<string, string> { ["k"] = "v" });
        Assert.Equal("b1", seam.Refined!.Value.Build);
        Assert.Equal(new KeyValuePair<string, object?>("k", "v"), Assert.Single(seam.Refined.Value.Context));
    }

    [Fact]
    public void DeleteForwardsAndCompletesOnce()
    {
        var seam = new RecordingIosSeam();
        var results = new List<bool>();
        seam.DeleteCollectedData(false, true, results.Add);
        Assert.Equal((false, true), seam.Deleted);
        seam.DeleteDone!(true);
        seam.DeleteDone!(true);
        Assert.Single(results);
    }

    [Fact]
    public void ReadOptionsPassesTheHostFlag()
    {
        var seam = new RecordingIosSeam();
        Assert.NotNull(seam.ReadLaunchOptions(true));
        Assert.True(seam.OptionsHost);
    }

    [Fact]
    public void TheNativeVersionIsTheBugseeFrameworksOwn()
    {
        Assert.Equal("7.1.0", new RecordingIosSeam().NativeSdkVersion);
    }

    [Theory]
    [InlineData("com.example.app", "1.0")]
    [InlineData(null, "1.0")]
    [InlineData("com.bugsee.Bugsee.ios", " ")]
    [InlineData("com.bugsee.Bugsee.ios", null)]
    public void AVersionThatIsNotTheFrameworksIsNull(string? bundleId, string? version)
    {
        Assert.Null(IosNativeValues.AcceptFrameworkVersion(new IosFrameworkInfo(bundleId, version)));
        Assert.Null(new RecordingIosSeam { Info = new IosFrameworkInfo(bundleId, version) }.NativeSdkVersion);
    }

    [Theory]
    [InlineData("B", "Bool")]
    [InlineData("c", "Bool")]
    [InlineData("i", "Integer")]
    [InlineData("q", "Integer")]
    [InlineData("Q", "Integer")]
    [InlineData("d", "Floating")]
    [InlineData("f", "Floating")]
    [InlineData("", "Unknown")]
    [InlineData(null, "Unknown")]
    [InlineData("@", "Unknown")]
    public void ObjCNumberTypesAreClassified(string? type, string expected)
    {
        Assert.Equal(System.Enum.Parse<NativeNumberKind>(expected), IosNativeValues.ClassifyObjCType(type));
    }
}
