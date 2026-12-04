using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Lifecycle;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>The lifecycle area of the composition root: its seam and the managed controller over it.</summary>
    internal sealed partial class FacadeRuntime
    {
        private readonly object _lifecycleGate = new object();
        private INativeLifecycle? _lifecycle;
        private LifecycleController? _lifecycleController;
        private IScheduler? _lifecycleScheduler;
        private Architecture? _lifecycleArchitecture;
        private IRuntimeProbe? _lifecycleProbe;

        public INativeLifecycle Lifecycle
        {
            get
            {
                lock (_lifecycleGate)
                {
                    return _lifecycle ??= CreateLifecycleOrNeutral();
                }
            }
        }

        /// <summary>The managed lifecycle logic every lifecycle member of the facade uses.</summary>
        public LifecycleController LifecycleController
        {
            get
            {
                lock (_lifecycleGate)
                {
                    return _lifecycleController ??= new LifecycleController(
                        _lifecycle ??= CreateLifecycleOrNeutral(),
                        Platform,
                        _lifecycleScheduler ?? SystemTimeSource.Instance,
                        _lifecycleProbe ?? SystemRuntimeProbe.Instance,
                        WrapperVersion.Current,
                        _lifecycleArchitecture ?? RuntimeInformation.ProcessArchitecture,
                        Recording);
                }
            }
        }

        private INativeLifecycle CreateLifecycleOrNeutral()
        {
            INativeLifecycle? native = null;
            CreateLifecycleNative(ref native);
            return native ?? NeutralLifecycle.Instance;
        }

        partial void CreateLifecycleNative(ref INativeLifecycle? native);

        /// <summary>Tests: the lifecycle seam, with a manual scheduler, an architecture and a probe where the test cares.</summary>
        internal FacadeRuntime UseLifecycle(
            INativeLifecycle fake,
            IScheduler? scheduler = null,
            Architecture? architecture = null,
            IRuntimeProbe? probe = null)
        {
            lock (_lifecycleGate)
            {
                _lifecycle = fake;
                _lifecycleScheduler = scheduler;
                _lifecycleArchitecture = architecture;
                _lifecycleProbe = probe;
                _lifecycleController = null;
            }
            return this;
        }
    }
}
