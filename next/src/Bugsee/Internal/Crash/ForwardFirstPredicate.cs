using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>
/// "Could the runtime turn this fault into a managed exception?" (Datadog's predicate without its Mono symbols). Only then does
/// the gate forward to the runtime handler first. Mirrored by <c>bgcg_may_recover</c> in the native core. Pure, no I/O.
/// </summary>
internal static class ForwardFirstPredicate
{
    /// <summary>Linux/Android <c>si_code</c> of an integer divide by zero (<c>FPE_INTDIV</c>). Darwin uses 7 (and 8 for overflow), so this predicate is Android-only until an Apple value set is added; the native core uses the platform macros.</summary>
    public const int FpeIntDiv = 1;

    /// <summary><c>FPE_INTOVF</c>, integer overflow (MinInt / -1).</summary>
    public const int FpeIntOvf = 2;

    /// <summary>Default size of the null area: Mono's implicit null check is the first page, CoreCLR and NativeAOT may use more.</summary>
    public const ulong DefaultNullAreaLimit = 0x10000;

    public static bool MayRecover(CrashSignals signal, int siCode, ulong faultAddress, ulong ip, ulong nullAreaLimit, Architecture arch)
    {
        switch (signal)
        {
            case CrashSignals.Segv:
            case CrashSignals.Bus:
                // A jump to the faulting address (ip == address) is a call through a null pointer, not a read.
                return faultAddress < nullAreaLimit && faultAddress != ip;
            case CrashSignals.Fpe:
                // arm64 divides by zero without a signal and the runtimes emit an explicit check there.
                return (arch == Architecture.X86 || arch == Architecture.X64) && (siCode == FpeIntDiv || siCode == FpeIntOvf);
            default:
                // SIGABRT, SIGILL, SIGTRAP are never converted to managed exceptions; a combined mask is not one signal.
                return false;
        }
    }
}
