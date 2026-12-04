using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>Capture area of the composition root (module P4). Pattern: docs/facade/design-rules.md, "Seams".</summary>
    internal sealed partial class FacadeRuntime
    {
        private INativeCapture? _capture;
        private CaptureEngine? _captureEngine;
        private IClock? _captureClock;
        private IScheduler? _captureScheduler;
        private IConsoleSurface? _captureConsole;
        private ITraceSurface? _captureTrace;
        private readonly object _captureGate = new object();

        /// <summary>The capture seam: the platform implementation, or the neutral one on plain net8.0.</summary>
        public INativeCapture Capture
        {
            get
            {
                if (_capture != null) return _capture;
                INativeCapture? native = null;
                CreateCaptureNative(ref native);
                return _capture ??= native ?? NeutralCapture.Instance;
            }
        }

        /// <summary>The capture logic over <see cref="Capture"/>. Created once; one engine per runtime.</summary>
        public CaptureEngine CaptureEngine
        {
            get
            {
                lock (_captureGate)
                {
                    return _captureEngine ??= new CaptureEngine(
                        Capture,
                        _captureClock ?? SystemTimeSource.Instance,
                        _captureScheduler ?? SystemTimeSource.Instance,
                        _captureConsole,
                        _captureTrace,
                        Recording);
                }
            }
        }

        partial void CreateCaptureNative(ref INativeCapture? native);

        /// <summary>Tests: use a fake seam (and optionally a manual clock and scheduler).</summary>
        internal FacadeRuntime UseCapture(INativeCapture fake, IClock? clock = null, IScheduler? scheduler = null, IConsoleSurface? console = null, ITraceSurface? trace = null)
        {
            _captureConsole = console;
            _captureTrace = trace;
            _capture = fake;
            _captureClock = clock;
            _captureScheduler = scheduler;
            _captureEngine = null;
            return this;
        }
    }
}
