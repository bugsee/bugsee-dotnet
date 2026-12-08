using System;
using System.Runtime.InteropServices;

namespace BugseePlugin.Internal.Crash;

/// <summary>
/// P/Invoke over <c>libbugseecrashgate.so</c> on Android. Thin: no logic. When the library is not packaged the first call throws
/// <see cref="DllNotFoundException"/>, which <see cref="CrashGateController"/> turns into
/// <see cref="CrashGateOutcome.NativeUnavailable"/>. On iOS there is no native half, so no P/Invoke is declared at all (a
/// direct P/Invoke is resolved when the app is linked, and would fail the link with undefined symbols): every call reports
/// the library as unavailable.
/// </summary>
internal sealed class CrashGateInterop : ICrashGateNative
{
    public static readonly CrashGateInterop Instance = new();

    private CrashGateInterop()
    {
    }

#if IOS
    public int Snapshot() => throw new DllNotFoundException("no iOS crash gate");

    public int Install(int signals, int blockMode, ulong nullAreaLimit) => throw new DllNotFoundException("no iOS crash gate");

    public void Uninstall() => throw new DllNotFoundException("no iOS crash gate");
#else
    private const string Library = "bugseecrashgate";

    public int Snapshot() => bgcg_snapshot();

    public int Install(int signals, int blockMode, ulong nullAreaLimit) => bgcg_install(signals, blockMode, (nuint)nullAreaLimit);

    public void Uninstall() => bgcg_uninstall();

    [DllImport(Library)]
    private static extern int bgcg_snapshot();

    [DllImport(Library)]
    private static extern int bgcg_install(int signals, int blockMode, nuint nullAreaLimit);

    [DllImport(Library)]
    private static extern void bgcg_uninstall();
#endif
}
