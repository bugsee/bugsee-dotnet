namespace BugseePlugin.Internal.Crash;

/// <summary>
/// What has been proven on a device. Flipped by the person who ran the device matrix in docs/facade/p7-crashgate.md
/// section 9, in the same change that records the run; a test pins both at false so a flip is a conscious edit.
/// <c>static readonly</c>, not <c>const</c>: a const makes every branch on it an unreachable-code warning (an error here).
/// </summary>
internal static class CrashGateEvidence
{
    /// <summary>The Android Mono gate was verified on devices; only then does the default mask add SEGV and BUS.</summary>
    public static readonly bool DeviceVerified = false;

    /// <summary>The Apple gate was verified on a physical iPhone; only then does the planner accept Apple.</summary>
    public static readonly bool AppleGateEnabled = false;
}
