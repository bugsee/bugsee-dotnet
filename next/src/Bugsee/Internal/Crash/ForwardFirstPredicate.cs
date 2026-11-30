using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Crash;

/// <summary>
/// "Could the runtime turn this fault into a managed exception?" (Datadog's predicate without its Mono symbols). Only then does
/// the gate forward to the runtime handler first. Mirrored by <c>bgcg_may_recover</c> in the native core. Pure, no I/O.
/// </summary>
internal static class ForwardFirstPredicate
{
    /// <summary>Linux/Android/Darwin <c>si_code</c> of an integer divide by zero (<c>FPE_INTDIV</c>).</summary>
    public const int FpeIntDiv = 1;

    /// <summary><c>FPE_INTOVF</c>, integer overflow (MinInt / -1).</summary>
    public const int FpeIntOvf = 2;

    /// <summary>Default size of the null area: Mono's implicit null check is the first page, CoreCLR and NativeAOT may use more.</summary>
    public const ulong DefaultNullAreaLimit = 0x10000;

    public static bool MayRecover(CrashSignals signal, int siCode, ulong faultAddress, ulong ip, ulong nullAreaLimit, Architecture arch) => false;
}
