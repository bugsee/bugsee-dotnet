using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Platforms.Droid;

/// <summary>
/// THIN entry point of the Android adapter: builds the neutral <see cref="AndroidAdapterCore"/> over the binding and
/// exposes the shared pieces the facade composes with (channel holder, lifecycle, secure-rectangle registry, identity).
/// It owns no logic. <see cref="ReleaseStartupHold"/> is the contract and the facade calls it after launch (through the
/// phase (b) <c>CreateLifecycleNative</c> seam, which does not exist yet: today nothing in src/ calls it, which is why the
/// bindings manifest keeps the startup hold OFF). The wrapper itself was registered natively by the provider; this attaches to it.
/// </summary>
internal sealed class AndroidPlatformHost
{
    private static readonly Lazy<AndroidPlatformHost> s_instance = new Lazy<AndroidPlatformHost>(() => new AndroidPlatformHost());

    private readonly object _gate = new object();
    private IManagedReportHandler? _reportHandler;
    private IViewHierarchySource? _viewHierarchy;

    private AndroidPlatformHost()
    {
        var native = new AndroidWrapperNative();
        var displays = new AndroidDisplayMetrics();
        ChannelHolder = new ChannelHolder();
        Lifecycle = new LifecycleDispatcher();
        IdentityHolder = new IdentityHolder(WrapperIdentity.Bootstrap(null));
        SecureRegions = new SecureRegionRegistry(NativeUnit.PhysicalPixels, displays);
        Core = new AndroidAdapterCore(
            native,
            displays,
            ChannelHolder,
            Lifecycle,
            IdentityHolder,
            SecureRegions,
            new AndroidDataRequestRouter(() => Volatile(ref _viewHierarchy)),
            new AndroidReportHandlerGlue(() => Volatile(ref _reportHandler)));
    }

    public static AndroidPlatformHost Instance => s_instance.Value;

    public AndroidAdapterCore Core { get; }
    public ChannelHolder ChannelHolder { get; }
    public LifecycleDispatcher Lifecycle { get; }
    public IdentityHolder IdentityHolder { get; }
    public SecureRegionRegistry SecureRegions { get; }

    /// <summary>Attach the delegate, take the channel and seed the status. Idempotent.</summary>
    public void EnsureStarted() => Core.EnsureStarted();

    /// <summary>
    /// Publish the secure rectangles, then <c>DotNetWrapper.notifyWrapperReady()</c>. Never automatic. False when it could not
    /// be done (the hold stays, call again).
    /// </summary>
    public bool ReleaseStartupHold() => Core.ReleaseStartupHold();

    public WrapperIdentity RefineIdentity(string? version, string? build, IEnumerable<KeyValuePair<string, object?>>? context)
        => Core.Identity.Refine(version, build, context);

    /// <summary>Publish secure rectangles for every display whose set changed (call after a rectangle or display change).</summary>
    public int PublishSecureRectangles() => Core.SecureRectangles.PublishAll();

    public void SetReportHandler(IManagedReportHandler? handler)
    {
        lock (_gate) { _reportHandler = handler; }
    }

    public void SetViewHierarchySource(IViewHierarchySource? source)
    {
        lock (_gate) { _viewHierarchy = source; }
    }

    private T? Volatile<T>(ref T? field) where T : class
    {
        lock (_gate) { return field; }
    }
}
