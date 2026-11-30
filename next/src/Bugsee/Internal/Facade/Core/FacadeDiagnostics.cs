using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>STUB (red commit): no output yet.</summary>
    internal static class FacadeDiagnostics
    {
        public static void Warn(string text)
        {
        }

        public static void WarnOnce(string key, string text)
        {
        }

        public static CapturedDiagnostics Capture(bool throwOnWrite = false) => new CapturedDiagnostics();
    }

    internal sealed class CapturedDiagnostics : IDisposable
    {
        public IReadOnlyList<string> Messages => Array.Empty<string>();

        public void Dispose()
        {
        }
    }
}
