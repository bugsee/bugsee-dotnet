namespace BugseePlugin.Internal.Crash;

/// <summary>
/// The recovery check of the native crash gate (sentry-native CHAIN_AT_START, Datadog): the runtime's handler turned a hardware
/// fault into a managed exception if, when it returned, the interrupted context's program counter or stack pointer moved.
/// Mirrored by <c>bgcg_recovered</c> in the native core; both are tested against the same table. Pure, no I/O.
/// </summary>
internal static class RecoveryCheck
{
    public static bool Recovered(ulong ipBefore, ulong spBefore, ulong ipAfter, ulong spAfter) => ipBefore != ipAfter || spBefore != spAfter;
}
