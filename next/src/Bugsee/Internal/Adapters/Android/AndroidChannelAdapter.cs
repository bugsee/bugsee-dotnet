using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Reads which channel methods the SDK present at RUNTIME declares (5.2.8). The interface's <c>default</c> bodies do not
/// help a caller on an older SDK: the call itself fails with a missing method, so this is probed once, never assumed.
/// Method names are the Java names of <c>BugseeWrapperChannel</c>, pinned by <c>AndroidChannelProbeTests</c>.
/// </summary>
internal static class AndroidChannelCapabilityProbe
{
    public const string LogMethod = "log";
    public const string CurrentTimeMillisMethod = "currentTimeMillis";
    public const string AddBreadcrumbMethod = "addBreadcrumb";
    public const string OnWrapperReadyMethod = "onWrapperReady";

    /// <summary>Parameter counts of the 7.5.0 additions: five-argument log, two-argument addBreadcrumb.</summary>
    public const int TimestampedLogParameterCount = 5;
    public const int BreadcrumbFlagParameterCount = 2;

    public static ChannelCapabilities Probe(IEnumerable<AndroidMethodSignature>? declared)
    {
        var result = ChannelCapabilities.None;
        if (declared == null) return result;
        foreach (var method in declared)
        {
            if (method.Name == LogMethod && method.ParameterCount == TimestampedLogParameterCount)
                result |= ChannelCapabilities.TimestampedLog;
            else if (method.Name == CurrentTimeMillisMethod && method.ParameterCount == 0)
                result |= ChannelCapabilities.CurrentTimeMillis;
            else if (method.Name == AddBreadcrumbMethod && method.ParameterCount == BreadcrumbFlagParameterCount)
                result |= ChannelCapabilities.BreadcrumbRequiresFilteringFlag;
            else if (method.Name == OnWrapperReadyMethod && method.ParameterCount == 0)
                result |= ChannelCapabilities.WrapperReady;
        }
        return result;
    }
}

/// <summary>
/// <see cref="IWrapperChannel"/> over the binding's channel. It resolves the native channel on EVERY call, so a channel
/// the SDK superseded (a re-registration retires the old one, 5.1) is never used. It never hops threads and never
/// catches: a native failure propagates to <see cref="ChannelHolder"/>, which drops that one item and keeps no message.
/// </summary>
internal sealed class AndroidChannelAdapter : IWrapperChannel
{
    private readonly Func<IAndroidChannelNative?> _resolve;

    public AndroidChannelAdapter(Func<IAndroidChannelNative?> resolve, ChannelCapabilities capabilities)
    {
        _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
        Capabilities = capabilities;
    }

    public ChannelPlatformFacts Platform => ChannelPlatformFacts.Android;

    public ChannelCapabilities Capabilities { get; }

    private IAndroidChannelNative Native
        => _resolve() ?? throw new InvalidOperationException(SafeError.Describe("Android channel lookup"));

    public void Log(string? tag, string? message, LogLevel? level, LogSource source)
        => Native.Log(tag, message, level, source);

    public void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis)
    {
        var native = Native;
        if ((Capabilities & ChannelCapabilities.TimestampedLog) != 0)
        {
            native.Log(tag, message, level, source, timestampMillis);
        }
        else
        {
            native.Log(tag, message, level, source);
        }
    }

    /// <summary>The native <c>addNetworkEvent</c> takes the flag on every SDK that has it; the caller passes true (5.3.2).</summary>
    public void AddNetworkEvent(NetworkEventRecord networkEvent, bool requiresFiltering)
    {
        if (networkEvent == null) throw new ArgumentNullException(nameof(networkEvent));
        if (!AndroidSpecs.TryToSpec(networkEvent, out var spec))
        {
            throw new ArgumentException(SafeError.Describe("Android network event (unknown stage)"), nameof(networkEvent));
        }
        Native.AddNetworkEvent(spec, requiresFiltering);
    }

    public void AddBreadcrumb(BreadcrumbRecord breadcrumb, bool requiresFiltering)
    {
        if (breadcrumb == null) throw new ArgumentNullException(nameof(breadcrumb));
        var spec = AndroidSpecs.ToSpec(breadcrumb);
        var native = Native;
        if ((Capabilities & ChannelCapabilities.BreadcrumbRequiresFilteringFlag) != 0)
        {
            native.AddBreadcrumb(spec, requiresFiltering);
        }
        else
        {
            // Older SDK: the one-argument form runs the SDK-side filter, which is what true means; false degrades to it.
            native.AddBreadcrumb(spec);
        }
    }

    public long CurrentTimeMillis() => Native.CurrentTimeMillis();

    public void OnWrapperReady()
    {
        // Gated by the capability probe: a call on a pre-7.5.0 SDK would fail with a missing method.
        if ((Capabilities & ChannelCapabilities.WrapperReady) == 0) return;
        Native.OnWrapperReady();
    }
}
