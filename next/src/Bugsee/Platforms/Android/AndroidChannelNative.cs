using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Safety;
using Com.Bugsee.Library.Contracts.Exchange;
using Com.Bugsee.Library.Contracts.Internal;
using ManagedLogLevel = BugseePlugin.Internal.Channel.LogLevel;
using ManagedLogSource = BugseePlugin.Internal.Channel.LogSource;
using NativeLogLevel = Com.Bugsee.Library.Contracts.Options.LogLevel;
using NativeLogSource = Com.Bugsee.Library.Contracts.Internal.LogSource;

namespace BugseePlugin.Platforms.Droid;

/// <summary>
/// THIN: the binding's channel behind <see cref="IAndroidChannelNative"/>. Every decision (which call, which name, which
/// stage) was made by the neutral adapter; this only builds Java values and calls. A new instance wraps the channel that
/// was current when <see cref="AndroidWrapperNative.GetChannel"/> ran. Nothing is caught: the holder drops the one item.
/// </summary>
internal sealed class AndroidChannelNative : IAndroidChannelNative
{
    private static IReadOnlyCollection<AndroidMethodSignature>? s_declared;

    private readonly IBugseeWrapperChannel _channel;

    public AndroidChannelNative(IBugseeWrapperChannel channel)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
    }

    /// <summary>The interface as the RUNTIME SDK defines it (not as the binding was compiled against).</summary>
    public IReadOnlyCollection<AndroidMethodSignature> DeclaredMethods
    {
        get
        {
            var cached = s_declared;
            if (cached != null) return cached;
            var list = new List<AndroidMethodSignature>();
            var methods = Java.Lang.Class.FromType(typeof(IBugseeWrapperChannel)).GetMethods();
            if (methods != null)
            {
                foreach (var method in methods)
                {
                    var parameters = method.GetParameterTypes();
                    list.Add(new AndroidMethodSignature(method.Name ?? string.Empty, parameters?.Length ?? 0));
                }
            }
            s_declared = list;
            return list;
        }
    }

    public void Log(string? tag, string? message, ManagedLogLevel? level, ManagedLogSource source)
        => _channel.Log(tag, message, ToNative(level), ToNative(source));

    public void Log(string? tag, string? message, ManagedLogLevel? level, ManagedLogSource source, long timestampMillis)
        => _channel.Log(tag, message, ToNative(level), ToNative(source), timestampMillis);

    public long CurrentTimeMillis() => _channel.CurrentTimeMillis();

    public long FactoryTimestampMillis() => Com.Bugsee.Library.Bugsee.ExchangeFactory.CurrentTimestamp();

    public void AddNetworkEvent(AndroidNetworkEventSpec spec, bool requiresFiltering)
    {
        var factory = Com.Bugsee.Library.Bugsee.ExchangeFactory;
        var stage = INetworkEvent.NetworkEventStage.FromString(spec.StageWire, null);
        if (stage == null) throw new InvalidOperationException(SafeError.Describe("Android network stage"));
        // The event has no production time (the record carries none): it is stamped with the SDK clock when it is sent.
        var native = factory.CreateNetworkEvent(
            factory.CurrentTimestamp(), stage, spec.Id, spec.Mechanism, spec.Method, spec.Url, ToDictionary(spec.Headers),
            spec.Body, spec.Size, spec.BodyByteSize, null, spec.ResponseCode, spec.StatusText, null, null, null);
        if (native == null) throw new InvalidOperationException(SafeError.Describe("Android network event factory"));
        _channel.AddNetworkEvent(native, requiresFiltering);
    }

    public void AddBreadcrumb(AndroidBreadcrumbSpec spec, bool requiresFiltering)
        => _channel.AddBreadcrumb(Build(spec), requiresFiltering);

    public void AddBreadcrumb(AndroidBreadcrumbSpec spec)
        => _channel.AddBreadcrumb(Build(spec));

    public void OnWrapperReady() => _channel.OnWrapperReady();

    // ---------------------------------------------------------------- Java value building

    private static IBreadcrumb Build(AndroidBreadcrumbSpec spec)
    {
        var factory = Com.Bugsee.Library.Bugsee.ExchangeFactory;
        IBreadcrumb.Level? level = null;
        if (spec.LevelName != null)
        {
            level = IBreadcrumb.Level.ValueOf(spec.LevelName);
        }
        // 0 means "let the SDK stamp it": the exchange factory's clock IS the SDK's stamp.
        var timestamp = spec.TimestampMillis > 0 ? spec.TimestampMillis : factory.CurrentTimestamp();
        var native = factory.CreateBreadcrumb(timestamp, spec.Category, spec.Text, level, spec.Type, ToJavaData(spec.Data));
        return native ?? throw new InvalidOperationException(SafeError.Describe("Android breadcrumb factory"));
    }

    private static IDictionary<string, Java.Lang.Object>? ToJavaData(IReadOnlyDictionary<string, object>? data)
    {
        if (data == null) return null;
        var result = new Dictionary<string, Java.Lang.Object>(StringComparer.Ordinal);
        foreach (var pair in data)
        {
            Java.Lang.Object? value = pair.Value switch
            {
                string s => new Java.Lang.String(s),
                bool b => Java.Lang.Boolean.ValueOf(b),
                long l => Java.Lang.Long.ValueOf(l),
                double d => Java.Lang.Double.ValueOf(d),
                _ => null,
            };
            if (value != null) result[pair.Key] = value;
        }
        return result;
    }

    private static IDictionary<string, string>? ToDictionary(IReadOnlyDictionary<string, string>? headers)
    {
        if (headers == null) return null;
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in headers) copy[pair.Key] = pair.Value;
        return copy;
    }

    private static NativeLogLevel? ToNative(ManagedLogLevel? level)
        => level.HasValue ? NativeLogLevel.ValueOf(AndroidNativeNames.LogLevel(level.Value)) : null;

    private static NativeLogSource ToNative(ManagedLogSource source)
        => NativeLogSource.ValueOf(AndroidNativeNames.LogSource(source))
           ?? throw new InvalidOperationException(SafeError.Describe("Android log source"));
}
