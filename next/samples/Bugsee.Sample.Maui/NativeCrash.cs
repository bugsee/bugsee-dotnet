using System;
using System.Runtime.InteropServices;

namespace SampleApp;

/// <summary>Raises REAL native faults (not managed exceptions). Test-only.</summary>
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

    /// <summary>"segv": a hardware fault inside native code (memset on a null pointer). "abrt": abort().</summary>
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
}
