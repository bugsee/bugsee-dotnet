using System;
using System.Runtime.InteropServices;

namespace BugseePlugin.Internal.Crash;

/// <summary>
/// P/Invoke over <c>libbugseecrashgate.so</c> on Android and over the statically linked iOS glue (<c>__Internal</c>) on iOS.
/// Thin: no logic. When the library is not
/// packaged the first call throws <see cref="DllNotFoundException"/>, which <see cref="CrashGateController"/> turns into
/// <see cref="CrashGateOutcome.NativeUnavailable"/>.
/// </summary>
internal sealed class CrashGateInterop : ICrashGateNative
{
#if IOS
    private const string Library = "__Internal";
#else
    private const string Library = "bugseecrashgate";
#endif

    public static readonly CrashGateInterop Instance = new();

    private CrashGateInterop()
    {
    }

    public int Snapshot() => bgcg_snapshot();

    public int Install(int signals, int blockMode, ulong nullAreaLimit) => bgcg_install(signals, blockMode, (nuint)nullAreaLimit);

    public void Uninstall() => bgcg_uninstall();

    [DllImport(Library)]
    private static extern int bgcg_snapshot();

    [DllImport(Library)]
    private static extern int bgcg_install(int signals, int blockMode, nuint nullAreaLimit);

    [DllImport(Library)]
    private static extern void bgcg_uninstall();
}
