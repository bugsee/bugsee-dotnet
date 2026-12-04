using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Options;

internal enum LaunchPlanFailure
{
    None = 0,
    InvalidEndpoint,
    InvalidCrashSignals,
}

/// <summary>The launch options in the shape the seam takes: native keys, already gated for the platform.</summary>
internal sealed class LaunchPlan
{
    public LaunchPlan(
        LaunchPlanFailure failure,
        IReadOnlyDictionary<string, object?> options,
        CrashSignals? crashSignals,
        IReadOnlyList<string> droppedForPlatform,
        IReadOnlyList<string> unknown,
        IReadOnlyList<string> storedOnly,
        BugseeStartupHoldRelease holdRelease,
        CrashGateController? crashGate = null)
    {
        Failure = failure;
        Options = options;
        CrashSignals = crashSignals;
        DroppedForPlatform = droppedForPlatform;
        Unknown = unknown;
        StoredOnly = storedOnly;
        HoldRelease = holdRelease;
        CrashGate = crashGate;
    }

    public LaunchPlanFailure Failure { get; }
    public bool Ok => Failure == LaunchPlanFailure.None;
    public IReadOnlyDictionary<string, object?> Options { get; }
    public CrashSignals? CrashSignals { get; }
    public IReadOnlyList<string> DroppedForPlatform { get; }
    public IReadOnlyList<string> Unknown { get; }
    public IReadOnlyList<string> StoredOnly { get; }
    public BugseeStartupHoldRelease HoldRelease { get; }

    /// <summary>The crash gate resolved for this launch (Android only); the launch calls <c>AfterLaunch</c> on it right after the native launch. Null when there is none.</summary>
    public CrashGateController? CrashGate { get; }
}

/// <summary>
/// Public launch options to native option keys (facade plan A7): the property table, the per-platform gate, the endpoint
/// rules and the crash mask. Only what the embedder set is sent (the SDK keeps its own defaults, which differ per
/// platform). Nothing here throws for a bad value: the plan carries a failure the launch turns into
/// <c>LaunchResult.Refused</c>. Not public API.
/// </summary>
internal static class LaunchOptionsTranslator
{
    private static readonly IReadOnlyDictionary<string, object?> NoValues = new Dictionary<string, object?>();
    private static readonly IReadOnlyList<KeyValuePair<string, object?>> NoCustom = Array.Empty<KeyValuePair<string, object?>>();

    public static LaunchPlan Translate(
        NativePlatform platform,
        BugseeLaunchOptions? options,
        bool androidNdkPresent,
        Architecture architecture,
        CrashGateResolver? crashGate = null)
    {
        var values = options?.ExplicitValues ?? NoValues;
        var custom = options?.CustomOptions ?? NoCustom;

        // Custom options first so that a property set on the object always wins over a raw key for the same option.
        var raw = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var pair in custom)
        {
            raw[pair.Key] = pair.Value;
        }

        foreach (var entry in LaunchOptionMap.Entries)
        {
            if (values.TryGetValue(entry.Property, out var value) && value != null)
            {
                raw[entry.Key.Key] = Encode(entry.Kind, value);
            }
        }

        var stored = new List<string>();
        foreach (var name in LaunchOptionMap.StoreOnly)
        {
            if (values.ContainsKey(name))
            {
                stored.Add(name);
            }
        }

        var holdRelease = values.TryGetValue(AndroidStartupHold, out var hold) && hold is BugseeStartupHoldRelease h
            ? h
            : BugseeStartupHoldRelease.AfterFirstPublish;

        if (values.TryGetValue(BugseeLaunchOptions.EndpointName, out var endpoint) && endpoint is string endpointText)
        {
            try
            {
                raw[OptionKeys.HiddenEndpoint.Key] = EndpointOption.Normalize(endpointText);
            }
            catch (ArgumentException)
            {
                return Failed(LaunchPlanFailure.InvalidEndpoint, holdRelease);
            }
        }

        // Property, then a raw custom value, then the interim .NET default. The mask is validated either way.
        CrashSignals mask;
        CrashGateController? gateController = null;
        CrashSignals? explicitSignals = null;
        if (values.TryGetValue(BugseeLaunchOptions.CrashSignalsName, out var crash) && crash is BugseeCrashSignals explicitMask)
        {
            mask = (CrashSignals)(int)explicitMask;
            explicitSignals = mask;
        }
        else if (raw.TryGetValue(OptionKeys.CaptureCrashSignals.Key, out var customMask) && customMask is int customBits)
        {
            mask = (CrashSignals)customBits;
            explicitSignals = mask;
        }
        else
        {
            mask = CrashSignalMask.DefaultForDotNet(architecture);
        }

        // The gate (Android only): resolved before the mask is final. Inactive or failing means the mask stays as it is.
        if (platform == NativePlatform.Android)
        {
            try
            {
                var strategy = values.TryGetValue(BugseeLaunchOptions.CrashHandlerStrategyName, out var s) && s is BugseeCrashHandlerStrategy chosen
                    ? (int)chosen
                    : CrashGateStrategy.Default;
                var resolution = (crashGate ?? CrashGateLaunch.Android)(strategy, explicitSignals);
                if (explicitSignals == null && resolution.Plan.Active)
                {
                    mask = resolution.EffectiveMask;
                }
                gateController = resolution.Controller;
            }
            catch (Exception)
            {
                gateController = null; // the old default mask stays
            }
        }

        int maskValue;
        try
        {
            maskValue = CrashSignalMask.ToOptionValue(mask);
        }
        catch (ArgumentOutOfRangeException)
        {
            return Failed(LaunchPlanFailure.InvalidCrashSignals, holdRelease);
        }

        if (platform == NativePlatform.Android)
        {
            raw[OptionKeys.CaptureCrashSignals.Key] = maskValue;
        }
        else
        {
            // iOS takes the mask as its own launch argument; the key is never sent twice.
            raw.Remove(OptionKeys.CaptureCrashSignals.Key);
        }

        var gated = OptionKeyGate.Gate(platform, raw, androidNdkPresent);
        return new LaunchPlan(
            LaunchPlanFailure.None,
            gated.Accepted,
            mask,
            gated.DroppedForPlatform,
            gated.Unknown,
            stored,
            holdRelease,
            gateController);
    }

    private const string AndroidStartupHold = AndroidLaunchOptions.StartupHoldReleaseName;

    private static LaunchPlan Failed(LaunchPlanFailure failure, BugseeStartupHoldRelease holdRelease) =>
        new LaunchPlan(failure, NoValues, null, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), holdRelease);

    private static object Encode(LaunchValueKind kind, object value) => kind switch
    {
        LaunchValueKind.Enum => Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture),
        _ => value,
    };
}
