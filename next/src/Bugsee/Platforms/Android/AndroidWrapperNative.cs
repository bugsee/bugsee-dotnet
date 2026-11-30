using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using Com.Bugsee.Dotnet.Wrapper;

namespace BugseePlugin.Platforms.Droid;

/// <summary>
/// THIN: <c>DotNetWrapper</c> (the Java adapter registered natively) behind <see cref="IAndroidWrapperNative"/>. The channel is
/// read from the native static on every call so a superseded channel is never kept (5.1). The one public-API read is
/// <c>Bugsee.getStatus</c>, used only to seed the status.
/// </summary>
internal sealed class AndroidWrapperNative : IAndroidWrapperNative
{
    // Java keeps a reference to the delegate's peer; this keeps the managed object itself from being collected.
    private static AndroidWrapperDelegate? s_delegate;

    public string? WrapperTypeString => DotNetWrapper.WrapperTypeString;

    public IAndroidChannelNative? GetChannel()
    {
        var channel = DotNetWrapper.Channel;
        return channel == null ? null : new AndroidChannelNative(channel);
    }

    public void SetDelegate(IAndroidWrapperEvents? events)
    {
        var instance = DotNetWrapper.Instance ?? throw new InvalidOperationException("The Bugsee wrapper is not registered.");
        var next = events == null ? null : new AndroidWrapperDelegate(events);
        instance.SetDelegate(next);
        s_delegate = next;
    }

    public void RefineIdentity(string version, string build, IReadOnlyDictionary<string, string> context)
    {
        var instance = DotNetWrapper.Instance ?? throw new InvalidOperationException("The Bugsee wrapper is not registered.");
        var map = new Dictionary<object, object>();
        foreach (var pair in context) map[pair.Key] = pair.Value;
        instance.RefineIdentity(version, build, map);
    }

    public void PublishSecureRectangles(int display, int[]? buffer)
    {
        var instance = DotNetWrapper.Instance ?? throw new InvalidOperationException("The Bugsee wrapper is not registered.");
        instance.PublishSecureRectangles(display, buffer);
    }

    // The startup hold is ON in the bindings manifest, so this is the real call the Android lifecycle seam (Facade/Lifecycle/AndroidLifecycleNative.cs) makes through AndroidPlatformHost.ReleaseStartupHold (ProviderTests and HoldPairingTests need both halves).
    // The facade releases the hold on every launch path; see Internal/Facade/Lifecycle/LifecycleController.cs.
    public void NotifyWrapperReady() => DotNetWrapper.NotifyWrapperReady();

    public string? GetStatusName() => Com.Bugsee.Library.Bugsee.Status.Name();
}
