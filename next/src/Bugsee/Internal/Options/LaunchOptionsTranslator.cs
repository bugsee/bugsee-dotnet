using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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
        BugseeStartupHoldRelease holdRelease)
    {
        Failure = failure;
        Options = options;
        CrashSignals = crashSignals;
        DroppedForPlatform = droppedForPlatform;
        Unknown = unknown;
        StoredOnly = storedOnly;
        HoldRelease = holdRelease;
    }

    public LaunchPlanFailure Failure { get; }
    public bool Ok => Failure == LaunchPlanFailure.None;
    public IReadOnlyDictionary<string, object?> Options { get; }
    public CrashSignals? CrashSignals { get; }
    public IReadOnlyList<string> DroppedForPlatform { get; }
    public IReadOnlyList<string> Unknown { get; }
    public IReadOnlyList<string> StoredOnly { get; }
    public BugseeStartupHoldRelease HoldRelease { get; }
}

/// <summary>Public launch options to native option keys (facade plan A7). Not public API.</summary>
internal static class LaunchOptionsTranslator
{
    public static LaunchPlan Translate(
        NativePlatform platform,
        BugseeLaunchOptions? options,
        bool androidNdkPresent,
        Architecture architecture)
    {
        return new LaunchPlan(
            LaunchPlanFailure.None,
            new Dictionary<string, object?>(),
            null,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            BugseeStartupHoldRelease.AfterFirstPublish);
    }
}
