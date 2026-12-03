using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Options;

/// <summary>
/// Bit values of the <c>capture.crash-signals</c> option (iOS <c>BugseeCrashSignals</c>, Android NDK
/// <c>CrashSignals</c>: "the bit values are the same as the iOS SDK's"). Extracted from the pinned sources and checked
/// by tests against Reports/Fixtures/native-enums.txt; do not hand-edit.
///
/// <see cref="Default"/> is the SDK's own "let the SDK choose" sentinel (valid only ALONE: iOS "this bit is only
/// honoured on its own"), not a .NET choice. The .NET choice is <see cref="CrashSignalMask.DefaultForDotNet()"/>,
/// a tested helper that the facade launch-options translation (LaunchOptionsTranslator) applies when the embedder chose nothing.
/// Not public API; the facade will hide it.
/// </summary>
[Flags]
internal enum CrashSignals
{
    None = 0,
    Abrt = 1 << 0,
    Segv = 1 << 1,
    Bus = 1 << 2,
    Ill = 1 << 3,
    Fpe = 1 << 4,
    Trap = 1 << 5,
    All = Abrt | Segv | Bus | Ill | Fpe | Trap,
    /// <summary>SDK sentinel "let the SDK choose" (1 &lt;&lt; 7). Not a .NET default.</summary>
    Default = 1 << 7,
}

/// <summary>Crash-signal mask rules. Not public API; the facade will hide it.</summary>
internal static class CrashSignalMask
{
    /// <summary>
    /// The mask the .NET wrapper passes when the embedder does not choose one. Decided from the native SDK sources
    /// (docs/facade/crash-mask-decision.md: neither SDK chains first or detects a runtime-handled fault, so SEGV/BUS cannot be
    /// reported safely under the SDK handler); NOT verified on a device. The .NET runtimes (CoreCLR, Mono, NativeAOT) turn hardware faults into managed exceptions
    /// with their own signal handlers: SIGSEGV is a <c>NullReferenceException</c>, SIGBUS is the same fault on some
    /// Apple and Android arm64 paths, and on x86/x64 SIGFPE is a <c>DivideByZeroException</c>. A crash reporter that
    /// treats those as native crashes reports every caught exception as a crash (Sentry documents exactly this for
    /// .NET on Android and iOS and offers chain-at-start or suppressing SIGSEGV). So:
    /// <list type="bullet">
    /// <item>SIGSEGV and SIGBUS are left out everywhere (the iOS SDK's own default for type DOTNET does the same).</item>
    /// <item>SIGFPE is left out on x86 and x64 (emulators, Intel simulators), where the runtime relies on it; on arm64
    /// the JIT checks the divisor itself, so it stays in.</item>
    /// <item>SIGABRT (fail-fast, runtime abort, uncaught NSException), SIGILL and SIGTRAP stay in.</item>
    /// </list>
    /// Trade-off, to be documented to embedders: a genuine native null dereference in a .NET app is not reported as
    /// a native crash with this mask; an embedder who wants it passes a mask explicitly.
    /// </summary>
    public static CrashSignals DefaultForDotNet(Architecture processArchitecture)
    {
        var mask = CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap;
        if (processArchitecture != Architecture.X86 && processArchitecture != Architecture.X64)
        {
            mask |= CrashSignals.Fpe;
        }
        return mask;
    }

    /// <summary>The proposal for the architecture this process runs on.</summary>
    public static CrashSignals DefaultForDotNet() => DefaultForDotNet(RuntimeInformation.ProcessArchitecture);

    /// <summary>
    /// Validates a caller-supplied mask: only known bits, and the <see cref="CrashSignals.Default"/> sentinel only on
    /// its own. Throws naming the rule, not the value.
    /// </summary>
    public static int ToOptionValue(CrashSignals mask)
    {
        var value = (int)mask;
        if ((value & ~(int)(CrashSignals.All | CrashSignals.Default)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mask), "Crash signal mask has unknown bits.");
        }
        if ((mask & CrashSignals.Default) != 0 && mask != CrashSignals.Default)
        {
            throw new ArgumentOutOfRangeException(nameof(mask), "The Default sentinel is only valid on its own.");
        }
        return value;
    }
}

/// <summary>iOS <c>BugseeCrashHandlerType</c> (iOS only option capture.crash-handler-type).</summary>
internal enum CrashHandlerType
{
    Bsd = 1,
    Mach = 2,
    MachAndBsd = 3,
}
