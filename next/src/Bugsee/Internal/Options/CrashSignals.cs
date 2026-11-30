using System;
using Bugsee.Internal.Safety;

namespace Bugsee.Internal.Options;

/// <summary>
/// Bit values of the <c>capture.crash-signals</c> option (iOS <c>BugseeCrashSignals</c>, Android NDK
/// <c>CrashSignals</c>: "the bit values are the same as the iOS SDK's"). Extracted from the pinned sources and checked
/// by tests against Reports/Fixtures/native-enums.txt; do not hand-edit.
///
/// NO DEFAULT IS CHOSEN HERE. The mask for .NET is an open question for the SDK team (iOS leaves SEGV and BUS out
/// by default for type DOTNET/XAMARIN; whether that is right for CoreCLR/NativeAOT on iOS is unanswered; Android's
/// NDK default is every signal). Callers must pass a mask explicitly or leave the option unset; <see cref="Default"/>
/// is the SDK's own "let the SDK choose" sentinel, not a .NET choice, and is only valid ALONE (iOS: "this bit is only
/// honoured on its own"). Not public API; the facade will hide it.
/// </summary>
[Flags]
public enum CrashSignals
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
public static class CrashSignalMask
{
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
public enum CrashHandlerType
{
    Bsd = 1,
    Mach = 2,
    MachAndBsd = 3,
}
