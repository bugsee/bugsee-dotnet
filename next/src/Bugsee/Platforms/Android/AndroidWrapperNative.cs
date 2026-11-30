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

    // Deliberately no native call yet: the startup hold is OFF in the bindings manifest, and the manifest meta-data and a
    // managed caller of notifyWrapperReady must be added in the same change (the facade phase; ProviderTests enforces it).
    public void NotifyWrapperReady() =>
        throw new NotSupportedException("notifyWrapperReady is wired in the facade phase together with the startup-hold manifest entry.");

    public string? GetStatusName() => Com.Bugsee.Library.Bugsee.Status.Name();
}
