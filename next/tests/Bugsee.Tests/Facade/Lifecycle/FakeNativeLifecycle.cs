using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

internal enum LaunchMode
{
    /// <summary>The native callback reports "accepted" inline.</summary>
    Accept,
    /// <summary>The native callback reports "refused" inline.</summary>
    Refuse,
    /// <summary>The callback is kept in <see cref="FakeNativeLifecycle.PendingStarted"/> and the test completes it.</summary>
    Pending,
    /// <summary>The native call throws a message that carries a secret.</summary>
    Throw,
}

/// <summary>The recording fake of the lifecycle seam: what the facade asked, in order, and what it may be told.</summary>
internal sealed class FakeNativeLifecycle : INativeLifecycle
{
    public const string Secret = "SECRET-VALUE-123";

    public List<string> Calls { get; } = new();

    public bool IsAvailable { get; set; } = true;
    public bool AndroidNdkPresent { get; set; } = true;
    public string? NativeSdkVersion { get; set; } = "7.6.1";
    public string? NativeSdkBuild { get; set; } = "760100";

    // Start and events
    public Action<LifecycleEvent>? Sink { get; private set; }
    public int StartCount { get; private set; }
    public bool ThrowOnStart { get; set; }
    public SdkStatus? SeedStatus { get; set; }

    // Launch
    public LaunchMode Launch { get; set; } = LaunchMode.Accept;
    public string[] EventsOnLaunch { get; set; } = { LifecycleEventNames.Launching };
    public NativeLaunchRequest? LastLaunch { get; private set; }
    public int LaunchCount { get; private set; }
    public Action? OnLaunchCalled { get; set; }
    public Action<bool>? PendingStarted { get; private set; }
    public int LaunchThreadId { get; private set; }

    // Stop
    public bool StopCompletes { get; set; } = true;
    public bool ThrowOnStop { get; set; }
    public int StopCount { get; private set; }
    public Action? PendingStopped { get; private set; }

    // Startup hold
    public int ReleaseCount { get; private set; }
    public bool ReleaseResult { get; set; } = true;
    public bool ThrowOnRelease { get; set; }

    // Identity
    public int RefineCount { get; private set; }
    public string? RefinedVersion { get; private set; }
    public string? RefinedBuild { get; private set; }
    public IReadOnlyDictionary<string, string>? RefinedContext { get; private set; }
    public bool ThrowOnRefine { get; set; }

    // Delete
    public bool DeleteCompletes { get; set; } = true;
    public bool DeleteResult { get; set; } = true;
    public bool ThrowOnDelete { get; set; }
    public (bool Intermediate, bool Bundles)? LastDelete { get; private set; }
    public int DeleteCount { get; private set; }
    public Action<bool>? PendingDeleted { get; private set; }

    // Options
    public IReadOnlyDictionary<string, object?>? LaunchOptions { get; set; }
    public IReadOnlyDictionary<string, object?>? HostOptions { get; set; }
    public bool ThrowOnReadOptions { get; set; }
    public List<bool> ReadOptionHostFlags { get; } = new();

    void INativeLifecycle.Start(Action<LifecycleEvent> events)
    {
        Calls.Add("Start");
        StartCount++;
        if (ThrowOnStart)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        Sink = events;
    }

    SdkStatus? INativeLifecycle.ReadStatus()
    {
        Calls.Add("ReadStatus");
        return SeedStatus;
    }

    void INativeLifecycle.Launch(NativeLaunchRequest request, Action<bool> started)
    {
        Calls.Add("Launch");
        LaunchCount++;
        LastLaunch = request;
        LaunchThreadId = Environment.CurrentManagedThreadId;
        if (Launch == LaunchMode.Throw)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        OnLaunchCalled?.Invoke();
        foreach (var name in EventsOnLaunch)
        {
            Emit(name);
        }
        switch (Launch)
        {
            case LaunchMode.Accept: started(true); break;
            case LaunchMode.Refuse: started(false); break;
            default: PendingStarted = started; break;
        }
    }

    void INativeLifecycle.Stop(Action stopped)
    {
        Calls.Add("Stop");
        StopCount++;
        if (ThrowOnStop)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        if (StopCompletes) stopped(); else PendingStopped = stopped;
    }

    bool INativeLifecycle.ReleaseStartupHold()
    {
        Calls.Add("Release");
        ReleaseCount++;
        if (ThrowOnRelease)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        return ReleaseResult;
    }

    void INativeLifecycle.RefineIdentity(string version, string? build, IReadOnlyDictionary<string, string> context)
    {
        Calls.Add("Refine");
        RefineCount++;
        RefinedVersion = version;
        RefinedBuild = build;
        RefinedContext = context;
        if (ThrowOnRefine)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
    }

    void INativeLifecycle.DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool> completed)
    {
        Calls.Add("Delete");
        DeleteCount++;
        LastDelete = (includingIntermediate, includingBundles);
        if (ThrowOnDelete)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        if (DeleteCompletes) completed(DeleteResult); else PendingDeleted = completed;
    }

    IReadOnlyDictionary<string, object?>? INativeLifecycle.ReadLaunchOptions(bool host)
    {
        Calls.Add("ReadOptions");
        ReadOptionHostFlags.Add(host);
        if (ThrowOnReadOptions)
        {
            throw new InvalidOperationException("native says " + Secret);
        }
        return host ? HostOptions : LaunchOptions;
    }

    /// <summary>The SDK sends a lifecycle event (native name WITHOUT the prefix unless <paramref name="withPrefix"/>).</summary>
    public void Emit(string name, object? data = null, bool withPrefix = true)
    {
        var sink = Sink ?? throw new InvalidOperationException("the facade never started the seam");
        sink(LifecycleDispatcher.Classify(withPrefix ? LifecycleEventNames.Prefix + name : name, data));
    }

    public void CompleteLaunch(bool accepted)
    {
        var cb = PendingStarted ?? throw new InvalidOperationException("no pending launch");
        cb(accepted);
    }
}

internal sealed class FakeProbe : IRuntimeProbe
{
    public string? DotNetDescription { get; set; } = ".NET 8.0.11";
    public string? MauiVersion { get; set; }
    public bool? IsAot { get; set; } = false;
    public bool? IsDebug { get; set; } = true;
}

/// <summary>A controller over the fake with a manual clock, as every lifecycle test builds it.</summary>
internal sealed class Rig
{
    public Rig(NativePlatform? platform, Architecture architecture = Architecture.Arm64, string wrapperVersion = "1.2.3")
    {
        Platform = platform;
        Native = new FakeNativeLifecycle();
        Time = new ManualTime();
        Probe = new FakeProbe();
        Controller = new LifecycleController(Native, platform, Time, Probe, wrapperVersion, architecture);
    }

    public static Rig Android() => new Rig(NativePlatform.Android);

    public static Rig Ios() => new Rig(NativePlatform.Ios);

    public NativePlatform? Platform { get; }
    public FakeNativeLifecycle Native { get; }
    public ManualTime Time { get; }
    public FakeProbe Probe { get; }
    public LifecycleController Controller { get; }

    /// <summary>Launches successfully and settles on Launched.</summary>
    public async System.Threading.Tasks.Task<LaunchResult> LaunchOkAsync(string token = "TOKEN", BugseeLaunchOptions? options = null)
    {
        Native.EventsOnLaunch = new[] { LifecycleEventNames.Launching, LifecycleEventNames.Launched };
        return await Controller.LaunchAsync(token, options);
    }
}
