using System.Diagnostics;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>The trace listener collection, as an interface so tests do not touch <see cref="Trace.Listeners"/>.</summary>
    internal interface ITraceSurface
    {
        void Add(TraceListener listener);

        void Remove(TraceListener listener);
    }

    /// <summary>The real <see cref="Trace.Listeners"/> (which <c>Debug</c> output also uses).</summary>
    internal sealed class SystemTraceSurface : ITraceSurface
    {
        public static SystemTraceSurface Instance { get; } = new SystemTraceSurface();

        public void Add(TraceListener listener) => Trace.Listeners.Add(listener);

        public void Remove(TraceListener listener) => Trace.Listeners.Remove(listener);
    }

    /// <summary>Installs and removes the one <see cref="BugseeTraceListener"/> (plan D7). Idempotent both ways.</summary>
    internal sealed class TraceCapture
    {
        public TraceCapture(ITraceSurface surface)
        {
        }

        public bool IsInstalled => false;

        public void Install()
        {
        }

        public void Uninstall()
        {
        }
    }
}
