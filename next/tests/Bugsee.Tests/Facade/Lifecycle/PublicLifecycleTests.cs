#pragma warning disable CS0618 // the obsolete overloads are part of what is tested
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>
/// The public lifecycle members of <see cref="Bugsee"/> and <see cref="IBugsee"/>, over the seam fake (design rules 3 and 9).
/// Each member only forwards: these tests prove it forwards to the CURRENT runtime and never throws.
/// </summary>
public class PublicLifecycleTests
{
    private sealed class Setup : IDisposable
    {
        private readonly IDisposable _scope;

        public Setup(NativePlatform? platform = NativePlatform.Android, FakeNativeLifecycle? native = null)
        {
            Native = native ?? new FakeNativeLifecycle();
            Time = new ManualTime();
            _scope = FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(platform)).UseLifecycle(Native, Time));
        }

        public FakeNativeLifecycle Native { get; }
        public ManualTime Time { get; }

        public void Dispose() => _scope.Dispose();
    }

    public static TheoryData<bool> BothForms() => new() { false, true };

    private static IBugsee Instance => Bugsee.GetInstance();

    [Theory]
    [MemberData(nameof(BothForms))]
    public async Task LaunchAsyncForwardsTheTokenAndOptionsAndReturnsTheNativeOutcome(bool instance)
    {
        using var s = new Setup();
        var options = new AndroidLaunchOptions { MaxRecordingTime = 12 };
        var result = instance ? await Instance.LaunchAsync("TOKEN", options) : await Bugsee.LaunchAsync("TOKEN", options);
        Assert.Equal(LaunchResult.Launched, result);
        Assert.Equal("TOKEN", s.Native.LastLaunch!.Token);
        Assert.Equal(12, s.Native.LastLaunch.Plan.Options[OptionKeys.Duration.Key]);
    }

    [Fact]
    public async Task LaunchAsyncNeverThrowsForNullArguments()
    {
        using var s = new Setup();
        Assert.Equal(LaunchResult.InvalidToken, await Bugsee.LaunchAsync(null!, null));
        Assert.Equal(0, s.Native.LaunchCount);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public void LaunchWithoutWaitingCallsTheNativeLaunchInlineBeforeItReturns(bool instance)
    {
        using var s = new Setup();
        if (instance) Instance.Launch("TOKEN", new IOSLaunchOptions()); else Bugsee.Launch("TOKEN");
        Assert.Equal(1, s.Native.LaunchCount);
        Assert.Equal(Environment.CurrentManagedThreadId, s.Native.LaunchThreadId);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public void TheObsoleteContextProviderLaunchUsesTheOptionsAndNeverCallsTheProvider(bool instance)
    {
        using var s = new Setup();
        var providerCalled = false;
        BugseeLaunchContextProviderHandler provider = () => { providerCalled = true; return new object(); };
        var options = new AndroidLaunchOptions { MaxRecordingTime = 9 };
        if (instance) Instance.Launch(provider, "TOKEN", options); else Bugsee.Launch(provider, "TOKEN", options);
        Assert.False(providerCalled);
        Assert.Equal(9, s.Native.LastLaunch!.Plan.Options[OptionKeys.Duration.Key]);
    }

    [Fact]
    public void AForeignOptionsImplementationIsIgnoredWithAWarningThatNamesTheParameter()
    {
        using var log = FacadeDiagnostics.Capture();
        using var s = new Setup();
        Bugsee.Launch(() => new object(), "TOKEN", new ForeignOptions());
        Assert.Equal(1, s.Native.LaunchCount);
        Assert.Contains(log.Messages, m => m.Contains("options"));
    }

    private sealed class ForeignOptions : IBugseeLaunchOptions
    {
        public IDictionary<string, object> SerializeOptions() => new Dictionary<string, object>();
        public void SetCustomOption(string optionKey, object optionValue) { }
        public BugseeFrameRate FrameRate { get; set; }
        public int MaxRecordingTime { get; set; }
        public bool ShakeToReport { get; set; }
        public bool CrashReport { get; set; }
        public bool VideoEnabled { get; set; }
        public bool CaptureLogs { get; set; }
        public bool MonitorNetwork { get; set; }
        public bool ReportPrioritySelector { get; set; }
        public BugseeSeverityLevel DefaultCrashPriority { get; set; }
        public BugseeSeverityLevel DefaultBugPriority { get; set; }
        public bool ScreenshotEnabled { get; set; }
        public bool ViewHierarchyEnabled { get; set; }
        public bool WifiOnlyUpload { get; set; }
        public int MaxDataSize { get; set; }
        public int MaxNetworkBodySize { get; set; }
        public bool CaptureDeviceAndNetworkNames { get; set; }
        public bool ReportSummaryRequired { get; set; }
        public bool ReportDescriptionRequired { get; set; }
        public bool ReportEmailRequired { get; set; }
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public async Task StopRelaunchAndRelaunchAsyncForwardAndKeepTheLastToken(bool instance)
    {
        using var s = new Setup();
        s.Native.EventsOnLaunch = new[] { LifecycleEventNames.Launching, LifecycleEventNames.Launched };
        await (instance ? Instance.LaunchAsync("TOKEN") : Bugsee.LaunchAsync("TOKEN"));
        Assert.Equal(LaunchResult.Launched, await (instance ? Instance.RelaunchAsync() : Bugsee.RelaunchAsync()));
        Assert.Equal(1, s.Native.StopCount);
        Assert.Equal(2, s.Native.LaunchCount);
        if (instance) Instance.Relaunch(null); else Bugsee.Relaunch(null);
        Assert.Equal(2, s.Native.StopCount);
        Assert.Equal(3, s.Native.LaunchCount);
        await (instance ? Instance.Stop() : Bugsee.Stop());
        Assert.Equal(3, s.Native.StopCount);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public void StatusAndIsLaunchedFollowTheEventsAndStatusChangedIsRaised(bool instance)
    {
        using var s = new Setup();
        var seen = new List<BugseeStatus>();
        EventHandler<BugseeStatusChangedEventArgs> handler = (_, e) => seen.Add(e.Status);
        if (instance) Instance.StatusChanged += handler; else Bugsee.StatusChanged += handler;
        Assert.Equal(BugseeStatus.NotLaunched, instance ? Instance.Status : Bugsee.Status);
        s.Native.Emit("Launching");
        s.Native.Emit("Launched");
        Assert.True(instance ? Instance.IsLaunched : Bugsee.IsLaunched);
        if (instance) Instance.StatusChanged -= handler; else Bugsee.StatusChanged -= handler;
        s.Native.Emit("Stopped");
        Assert.Equal(new[] { BugseeStatus.Launching, BugseeStatus.Launched }, seen);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public void LifecycleEventAndTheOldHandlerAreRaised(bool instance)
    {
        using var s = new Setup();
        var names = new List<string>();
        var types = new List<BugseeLifecycleEventType>();
        EventHandler<BugseeLifecycleEventArgs> handler = (_, e) => names.Add(e.Name);
        if (instance)
        {
            Instance.LifecycleEvent += handler;
            Instance.SetLifecycleEventHandler(types.Add);
        }
        else
        {
            Bugsee.LifecycleEvent += handler;
            Bugsee.SetLifecycleEventHandler(types.Add);
        }
        s.Native.Emit("BlackoutStarted");
        s.Native.Emit("Surprise");
        Assert.Equal(new[] { "BlackoutStarted", "Surprise" }, names);
        Assert.Equal(new[] { BugseeLifecycleEventType.BlackoutStarted }, types);
        if (instance) Instance.LifecycleEvent -= handler; else Bugsee.LifecycleEvent -= handler;
        s.Native.Emit("Launched");
        Assert.Equal(2, names.Count);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public async Task WaitUntilLaunchedAsyncForwardsTimeoutAndToken(bool instance)
    {
        using var s = new Setup();
        using var cts = new CancellationTokenSource();
        var timedOut = instance ? Instance.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(5)) : Bugsee.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(5));
        s.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.False(await timedOut);
        var cancelled = instance ? Instance.WaitUntilLaunchedAsync(null, cts.Token) : Bugsee.WaitUntilLaunchedAsync(null, cts.Token);
        cts.Cancel();
        Assert.False(await cancelled);
        var ok = instance ? Instance.WaitUntilLaunchedAsync() : Bugsee.WaitUntilLaunchedAsync();
        s.Native.Emit("Launched");
        Assert.True(await ok);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public async Task DeleteCollectedDataHasTheDocumentedDefaults(bool instance)
    {
        using var s = new Setup();
        Assert.True(await (instance ? Instance.DeleteCollectedDataOnDevice() : Bugsee.DeleteCollectedDataOnDevice()));
        Assert.Equal((true, false), s.Native.LastDelete);
        await (instance ? Instance.DeleteCollectedDataOnDevice(false) : Bugsee.DeleteCollectedDataOnDevice(false));
        Assert.Equal((false, false), s.Native.LastDelete);
        await (instance ? Instance.DeleteCollectedDataOnDevice(true, true) : Bugsee.DeleteCollectedDataOnDevice(true, true));
        Assert.Equal((true, true), s.Native.LastDelete);
    }

    [Theory]
    [MemberData(nameof(BothForms))]
    public void OptionReadsAndVersionComeFromTheRuntime(bool instance)
    {
        using var s = new Setup();
        s.Native.LaunchOptions = new Dictionary<string, object?> { ["a"] = 1 };
        s.Native.HostOptions = new Dictionary<string, object?> { ["b"] = 2 };
        Assert.Equal(1, (instance ? Instance.GetLaunchOptions() : Bugsee.GetLaunchOptions())["a"]);
        Assert.Equal(2, (instance ? Instance.GetHostLaunchOptions() : Bugsee.GetHostLaunchOptions())["b"]);
        var version = instance ? Instance.Version : Bugsee.Version;
        Assert.Equal("7.6.1", version.NativeSdkVersion);
        Assert.False(string.IsNullOrWhiteSpace(version.WrapperVersion));
    }

    // ---- design rule 9: plain net8.0 ----

    [Fact]
    public async Task OnPlainNet8EveryMemberHasItsDocumentedNeutralResultAndOneWarningPerProcessScope()
    {
        using var log = FacadeDiagnostics.Capture();
        Assert.Equal(LaunchResult.Unsupported, await Bugsee.LaunchAsync("TOKEN"));
        Assert.Equal(LaunchResult.Unsupported, await Bugsee.RelaunchAsync());
        Assert.False(await Bugsee.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(30)));
        Assert.False(await Bugsee.DeleteCollectedDataOnDevice());
        await Bugsee.Stop();
        Bugsee.Launch("TOKEN");
        Bugsee.Relaunch(null);
        Assert.Equal(BugseeStatus.NotLaunched, Bugsee.Status);
        Assert.False(Bugsee.IsLaunched);
        Assert.Empty(Bugsee.GetLaunchOptions());
        Assert.Empty(Bugsee.GetHostLaunchOptions());
        Assert.Equal("unknown", Bugsee.Version.NativeSdkVersion);
        Assert.Null(Bugsee.Version.NativeSdkBuild);
        Assert.Single(log.Messages, m => m.Contains("no native Bugsee SDK"));
    }

    [Fact]
    public void OnPlainNet8HandlersAreStoredAndNeverCalled()
    {
        var called = 0;
        EventHandler<BugseeStatusChangedEventArgs> status = (_, _) => called++;
        EventHandler<BugseeLifecycleEventArgs> events = (_, _) => called++;
        Bugsee.StatusChanged += status;
        Bugsee.LifecycleEvent += events;
        Bugsee.SetLifecycleEventHandler(_ => called++);
        Bugsee.StatusChanged -= status;
        Bugsee.LifecycleEvent -= events;
        Bugsee.SetLifecycleEventHandler(null);
        Assert.Equal(0, called);
    }

    // ---- design rule 3: never throw ----

    private sealed class ThrowingLifecycle : INativeLifecycle
    {
        private readonly bool _availabilityThrows;

        public ThrowingLifecycle(bool availabilityThrows) => _availabilityThrows = availabilityThrows;

        private static T Boom<T>() => throw new InvalidOperationException("native says " + FakeNativeLifecycle.Secret);

        public bool IsAvailable => _availabilityThrows ? Boom<bool>() : true;
        public bool AndroidNdkPresent => Boom<bool>();
        public string? NativeSdkVersion => Boom<string?>();
        public string? NativeSdkBuild => Boom<string?>();
        public void Start(Action<LifecycleEvent> events) => Boom<int>();
        public SdkStatus? ReadStatus() => Boom<SdkStatus?>();
        public void Launch(NativeLaunchRequest request, Action<bool> started) => Boom<int>();
        public void Stop(Action stopped) => Boom<int>();
        public bool ReleaseStartupHold() => Boom<bool>();
        public void RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context) => Boom<int>();
        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed) => Boom<int>();
        public IReadOnlyDictionary<string, object?>? ReadLaunchOptions(bool host) => Boom<IReadOnlyDictionary<string, object?>?>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASeamThatThrowsOnEveryCallNeverReachesTheAppOnAnyPublicMember(bool availabilityThrows)
    {
        using var log = FacadeDiagnostics.Capture();
        using var scope = FacadeRuntime.Override(
            new FacadeRuntime(new FakeNativeCore(NativePlatform.Android)).UseLifecycle(new ThrowingLifecycle(availabilityThrows), new ManualTime()));
        var s = FacadeSweep.Run(typeof(Bugsee), null);
        var i = FacadeSweep.Run(typeof(IBugsee), Bugsee.GetInstance());
        Assert.Empty(s.Failures);
        Assert.Empty(i.Failures);
        Assert.True(s.Invoked >= 17 && i.Invoked >= 16, $"{s.Invoked}/{i.Invoked}");
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public async Task AThrowingSeamMakesLaunchRefusedAndTheRestFallBack()
    {
        using var log = FacadeDiagnostics.Capture();
        using var scope = FacadeRuntime.Override(
            new FacadeRuntime(new FakeNativeCore(NativePlatform.Android)).UseLifecycle(new ThrowingLifecycle(false), new ManualTime()));
        Assert.Equal(LaunchResult.Refused, await Bugsee.LaunchAsync("TOKEN"));
        Assert.Equal(BugseeStatus.NotLaunched, Bugsee.Status);
        Assert.False(await Bugsee.WaitUntilLaunchedAsync());
        Assert.False(await Bugsee.DeleteCollectedDataOnDevice());
        Assert.Empty(Bugsee.GetLaunchOptions());
        Assert.Equal("unknown", Bugsee.Version.NativeSdkVersion);
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public void AHandlerThatThrowsOnAnSdkThreadNeverEscapesTheSeamCallback()
    {
        using var s = new Setup();
        Bugsee.StatusChanged += (_, _) => throw new InvalidOperationException(FakeNativeLifecycle.Secret);
        Bugsee.LifecycleEvent += (_, _) => throw new InvalidOperationException(FakeNativeLifecycle.Secret);
        Bugsee.SetLifecycleEventHandler(_ => throw new InvalidOperationException(FakeNativeLifecycle.Secret));
        var ex = Record.Exception(() => s.Native.Emit("Launched"));
        Assert.Null(ex);
    }
}
