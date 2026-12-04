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
        private readonly ITraceSurface _surface;
        private readonly object _gate = new object();
        private BugseeTraceListener? _listener;

        public TraceCapture(ITraceSurface surface)
        {
            _surface = surface;
        }

        public bool IsInstalled
        {
            get
            {
                lock (_gate)
                {
                    return _listener != null;
                }
            }
        }

        public void Install()
        {
            lock (_gate)
            {
                if (_listener != null)
                {
                    return;
                }
                var listener = new BugseeTraceListener();
                _surface.Add(listener);
                _listener = listener;
            }
        }

        public void Uninstall()
        {
            lock (_gate)
            {
                var listener = _listener;
                if (listener == null)
                {
                    return;
                }
                _listener = null;
                _surface.Remove(listener);
            }
        }
    }
}
