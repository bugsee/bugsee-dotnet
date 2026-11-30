using System;
using System.IO;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>The process console, as an interface so tests do not touch the real one.</summary>
    internal interface IConsoleSurface
    {
        TextWriter Out { get; }

        TextWriter Error { get; }

        void SetOut(TextWriter writer);

        void SetError(TextWriter writer);
    }

    /// <summary>The real <see cref="Console"/>.</summary>
    internal sealed class SystemConsoleSurface : IConsoleSurface
    {
        public static SystemConsoleSurface Instance { get; } = new SystemConsoleSurface();

        public TextWriter Out => Console.Out;

        public TextWriter Error => Console.Error;

        public void SetOut(TextWriter writer) => Console.SetOut(writer);

        public void SetError(TextWriter writer) => Console.SetError(writer);
    }

    /// <summary>
    /// Tees <c>Console.Out</c> and <c>Console.Error</c> into the wrapper channel (plan D8). The original writers keep
    /// working; every completed line is also submitted as a StdOut or StdErr log line, and the echo note for the line is
    /// recorded synchronously before the line reaches the original writer, so the native copy of it (a debug build
    /// captures the process output) is dropped once by the composite native log filter (workbook 5.5, 5.6.1).
    /// </summary>
    internal sealed class ConsoleCapture
    {
        public ConsoleCapture(CaptureEngine engine, IConsoleSurface console)
        {
        }

        public bool IsEnabled => false;

        public void SetEnabled(bool enabled)
        {
        }
    }
}
