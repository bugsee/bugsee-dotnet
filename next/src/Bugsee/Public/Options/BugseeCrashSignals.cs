using System;

namespace BugseePlugin
{
    /// <summary>
    /// The native crash signals Bugsee can catch (bit values are those of the native SDKs). Used by
    /// <see cref="BugseeLaunchOptions.CrashSignals"/>.
    /// </summary>
    [Flags]
    public enum BugseeCrashSignals
    {
        /// <summary>No signal: native crash handling is effectively off.</summary>
        None = 0,

        /// <summary>SIGABRT: fail-fast, runtime abort, uncaught native exception.</summary>
        Abrt = 1,

        /// <summary>SIGSEGV. The .NET runtimes turn a null dereference in managed code into a NullReferenceException with this signal.</summary>
        Segv = 2,

        /// <summary>SIGBUS. Same remark as <see cref="Segv"/> on some platforms.</summary>
        Bus = 4,

        /// <summary>SIGILL.</summary>
        Ill = 8,

        /// <summary>SIGFPE. On x86 and x64 the runtimes use it for integer division by zero.</summary>
        Fpe = 16,

        /// <summary>SIGTRAP.</summary>
        Trap = 32,

        /// <summary>Every signal above.</summary>
        All = Abrt | Segv | Bus | Ill | Fpe | Trap,

        /// <summary>Let the native SDK choose its own set. Valid only on its own.</summary>
        SdkDefault = 128,
    }

    /// <summary>
    /// RESERVED and currently INERT: the strategy the native crash handler would use to order itself against the .NET
    /// runtime's own signal handlers. Nothing reads <see cref="BugseeLaunchOptions.CrashHandlerStrategy"/> yet; the native
    /// crash gate that would is not built. The names are the ones other .NET crash reporters use.
    /// </summary>
    public enum BugseeCrashHandlerStrategy
    {
        /// <summary>No strategy chosen: the native SDK's default order (the handler runs, then the previous one).</summary>
        Default = 0,

        /// <summary>Reserved: call the runtime's handler first and report only if it did not recover the fault.</summary>
        ChainAtStart = 1,

        /// <summary>Reserved: install the handler before the runtime starts, so the runtime sees faults first.</summary>
        Preload = 2,

        /// <summary>Reserved: pick one of the above from the runtime and platform.</summary>
        Auto = 3,
    }

    /// <summary>When the managed side releases the Android startup hold (<see cref="AndroidLaunchOptions.StartupHoldRelease"/>).</summary>
    public enum BugseeStartupHoldRelease
    {
        /// <summary>After the first secure rectangles were published following the launch (the default).</summary>
        AfterFirstPublish = 0,

        /// <summary>As soon as launch starts, before the native launch is called.</summary>
        Early = 1,
    }
}
