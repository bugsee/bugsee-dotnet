using System.Runtime.InteropServices;

namespace BugseePlayground.Errors;

/// <summary>Raises REAL native faults (not managed exceptions). Playground only; copied from the sample harness. Run only on an emulator or simulator.</summary>
internal static class NativeCrash
{
#if ANDROID
    private const string Libc = "libc";
#else
    private const string Libc = "/usr/lib/libSystem.dylib";
#endif

    [DllImport(Libc, EntryPoint = "memset")]
    private static extern IntPtr Memset(IntPtr dest, int value, UIntPtr count);

    [DllImport(Libc, EntryPoint = "abort")]
    private static extern void Abort();

    /// <summary>"segv": a hardware fault inside native code (memset on a near-null pointer). "abrt": abort().</summary>
    public static void Raise(string signal)
    {
        if (string.Equals(signal, "abrt", StringComparison.OrdinalIgnoreCase))
        {
            Abort();
        }
        else
        {
            Memset(new IntPtr(8), 1, new UIntPtr(64));
        }
    }

    /// <summary>Blocks the calling (UI) thread for the given time.</summary>
    public static void Hang(TimeSpan duration) => Thread.Sleep(duration);

    /// <summary>An unhandled managed exception on a plain background thread.</summary>
    public static void CrashOnBackgroundThread() =>
        new Thread(() => throw new InvalidOperationException("pg-bg-crash")) { IsBackground = true, Name = "pg-crash" }.Start();
}
