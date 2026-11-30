using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>The Android seam logic over a recording subclass (the real platform class only overrides the Do* primitives).</summary>
internal sealed class RecordingAndroidSeam : AndroidLifecycleSeam
{
    public List<string> Calls { get; } = new();
    public bool Available { get; set; } = true;
    public int Released;
    public Action<LifecycleEvent>? Sink;
    public string? StatusName;
    public bool Ndk;
    public string? Version = "7.6.1", Build = "760100";
    public IReadOnlyList<AndroidNativeOption>? LastOptions;
    public string? LastToken;
    public Action<bool>? Started;
    public Action? Stopped;
    public Exception? ThrowOnLaunch, ThrowOnStart, ThrowOnSubscribe;
    public (string Version, string? Build, List<KeyValuePair<string, object?>> Context)? Refined;
    public (bool I, bool B)? Deleted;
    public Action<bool>? DeleteDone;
    public bool? OptionsHost;
    public IReadOnlyDictionary<string, object?>? Options;

    public override bool IsAvailable => Available;
    public override bool ReleaseStartupHold() { Released++; return true; }
    protected override void DoEnsureStarted() { Calls.Add("ensure"); if (ThrowOnStart != null) throw ThrowOnStart; }
    protected override void DoSubscribe(Action<LifecycleEvent> events) { if (ThrowOnSubscribe != null) throw ThrowOnSubscribe; Calls.Add("subscribe"); Sink = events; }
    protected override string? DoReadStatusName() => StatusName;
    protected override bool DoProbeNdk() => Ndk;
    protected override string? DoReadSdkVersion() => Version;
    protected override string? DoReadSdkBuild() => Build;
    protected override void DoLaunch(string token, IReadOnlyList<AndroidNativeOption> options, Action<bool> started)
    {
        if (ThrowOnLaunch != null) throw ThrowOnLaunch;
        Calls.Add("launch");
        LastToken = token; LastOptions = options; Started = started;
    }
    protected override void DoStop(Action stopped) { Calls.Add("stop"); Stopped = stopped; }
    protected override void DoRefineIdentity(string version, string? build, IEnumerable<KeyValuePair<string, object?>> context)
        => Refined = (version, build, context.ToList());
    protected override void DoDelete(bool i, bool b, Action<bool> completed) { Deleted = (i, b); DeleteDone = completed; }
    protected override IReadOnlyDictionary<string, object?>? DoReadOptions(bool host) { OptionsHost = host; return Options; }
}

public class AndroidLifecycleSeamTests
{
    private static NativeLaunchRequest Request(params (string Key, object? Value)[] options) =>
        new("tok", new LaunchPlan(LaunchPlanFailure.None, options.ToDictionary(p => p.Key, p => p.Value), null,
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), BugseeStartupHoldRelease.AfterFirstPublish));

    [Fact]
    public void StartSubscribesBeforeEnsureStartedSoNoEventIsMissedAndSubscribesOnce()
    {
        var seam = new RecordingAndroidSeam();
        var received = new List<string>();
        seam.Start(e => received.Add(e.Name));
        seam.Start(e => received.Add(e.Name));
        Assert.Equal(new[] { "subscribe", "ensure", "ensure" }, seam.Calls);
        seam.Sink!(new LifecycleEvent("Launched", true, SdkStatus.Launched, null, null));
        Assert.Equal(new[] { "Launched" }, received);
    }

    [Fact]
    public void AFailedEnsureStartedIsRetriedByTheNextStart()
    {
        var seam = new RecordingAndroidSeam { ThrowOnStart = new InvalidOperationException("x") };
        Assert.Throws<InvalidOperationException>(() => seam.Start(_ => { }));
        seam.ThrowOnStart = null;
        seam.Start(_ => { });
        Assert.Equal(new[] { "subscribe", "ensure", "ensure" }, seam.Calls);
    }

    [Fact]
    public void AFailedSubscribeIsRetriedByTheNextStart()
    {
        var seam = new RecordingAndroidSeam { ThrowOnSubscribe = new InvalidOperationException("x") };
        Assert.Throws<InvalidOperationException>(() => seam.Start(_ => { }));
        seam.ThrowOnSubscribe = null;
        seam.Start(_ => { });
        Assert.Equal(new[] { "subscribe", "ensure" }, seam.Calls);
    }

    [Theory]
    [InlineData("Launching", "Launching")]
    [InlineData("Launched", "Launched")]
    [InlineData("Stopping", "Stopping")]
    [InlineData("Stopped", "Stopped")]
    public void TheNativeStatusNameIsMapped(string name, string expected)
    {
        Assert.Equal(System.Enum.Parse<SdkStatus>(expected), new RecordingAndroidSeam { StatusName = name }.ReadStatus());
    }

    [Fact]
    public void AnUnknownOrMissingStatusIsNull()
    {
        Assert.Null(new RecordingAndroidSeam { StatusName = "Weird" }.ReadStatus());
        Assert.Null(new RecordingAndroidSeam { StatusName = null }.ReadStatus());
    }

    [Fact]
    public void LaunchConvertsThePlanOptionsAndPassesTheToken()
    {
        var seam = new RecordingAndroidSeam();
        seam.Launch(Request((OptionKeys.CaptureVideo.Key, true), (OptionKeys.CaptureVideoFrameRate.Key, 2)), _ => { });
        Assert.Equal("tok", seam.LastToken);
        Assert.Equal(2, seam.LastOptions!.Count);
        Assert.Contains(seam.LastOptions, o => o.Kind == AndroidOptionValueKind.Enum && o.EnumKind == NativeEnumKind.FrameRate && (int)o.Value == 2);
    }

    [Fact]
    public void ARejectedOptionIsLeftOutAndTheLaunchStillGoes()
    {
        var seam = new RecordingAndroidSeam();
        seam.Launch(Request((OptionKeys.CaptureVideo.Key, "bad"), (OptionKeys.CaptureLogs.Key, true)), _ => { });
        Assert.Equal(OptionKeys.CaptureLogs.Key, Assert.Single(seam.LastOptions!).Key);
    }

    [Fact]
    public void TheStartedCallbackRunsAtMostOnce()
    {
        var seam = new RecordingAndroidSeam();
        var results = new List<bool>();
        seam.Launch(Request(), results.Add);
        seam.Started!(true);
        seam.Started!(false);
        Assert.Equal(new[] { true }, results);
    }

    [Fact]
    public void AThrowingStartedCallbackNeverReachesTheNativeThread()
    {
        var seam = new RecordingAndroidSeam();
        seam.Launch(Request(), _ => throw new InvalidOperationException("boom"));
        seam.Started!(true);
    }

    [Fact]
    public void ANativeThrowOnLaunchIsReportedAsNotStartedExactlyOnceWithoutThrowing()
    {
        var seam = new RecordingAndroidSeam { ThrowOnLaunch = new InvalidOperationException(FakeNativeLifecycle.Secret) };
        var results = new List<bool>();
        seam.Launch(Request(), results.Add);
        Assert.Equal(new[] { false }, results);
    }

    [Fact]
    public void AThrowingStopCompletionNeverReachesTheNativeThread()
    {
        var seam = new RecordingAndroidSeam();
        seam.Stop(() => throw new InvalidOperationException("boom"));
        var ex = Record.Exception(() => seam.Stopped!());
        Assert.Null(ex);
    }

    [Fact]
    public void StopForwardsAndTheCompletionRunsAtMostOnce()
    {
        var seam = new RecordingAndroidSeam();
        var n = 0;
        seam.Stop(() => n++);
        seam.Stopped!();
        seam.Stopped!();
        Assert.Equal(1, n);
    }

    [Fact]
    public void ReleaseGoesToThePlatformPrimitive()
    {
        var seam = new RecordingAndroidSeam();
        Assert.True(seam.ReleaseStartupHold());
        Assert.Equal(1, seam.Released);
    }

    [Fact]
    public void IdentityContextIsPassedAsPairs()
    {
        var seam = new RecordingAndroidSeam();
        seam.RefineIdentity("1.2.3", "b9", new Dictionary<string, string> { ["net"] = "8.0" });
        Assert.Equal("1.2.3", seam.Refined!.Value.Version);
        Assert.Equal("b9", seam.Refined.Value.Build);
        Assert.Equal(new KeyValuePair<string, object?>("net", "8.0"), Assert.Single(seam.Refined.Value.Context));
    }

    [Fact]
    public void DeleteForwardsTheFlagsAndCompletesOnce()
    {
        var seam = new RecordingAndroidSeam();
        var results = new List<bool>();
        seam.DeleteCollectedData(true, false, results.Add);
        Assert.Equal((true, false), seam.Deleted);
        seam.DeleteDone!(true);
        seam.DeleteDone!(false);
        Assert.Equal(new[] { true }, results);
    }

    [Fact]
    public void ReadOptionsPassesTheHostFlag()
    {
        var seam = new RecordingAndroidSeam { Options = new Dictionary<string, object?> { ["a"] = 1 } };
        Assert.Equal(1, seam.ReadLaunchOptions(true)!["a"]);
        Assert.True(seam.OptionsHost);
        seam.ReadLaunchOptions(false);
        Assert.False(seam.OptionsHost);
    }

    [Fact]
    public void FactsComeFromThePrimitives()
    {
        var seam = new RecordingAndroidSeam { Ndk = true };
        Assert.True(seam.AndroidNdkPresent);
        Assert.Equal("7.6.1", seam.NativeSdkVersion);
        Assert.Equal("760100", seam.NativeSdkBuild);
    }

    [Fact]
    public void BlankVersionsAreNull()
    {
        var seam = new RecordingAndroidSeam { Version = " ", Build = "" };
        Assert.Null(seam.NativeSdkVersion);
        Assert.Null(seam.NativeSdkBuild);
    }
}
