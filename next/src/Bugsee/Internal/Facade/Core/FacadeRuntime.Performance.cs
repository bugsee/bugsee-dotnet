using System.Threading;
using BugseePlugin.Internal.Facade.Performance;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 spans area (transactions and spans).
    // Android and iOS implement CreatePerformanceNative in Platforms/<P>/Facade/Performance/FacadeRuntime.Performance.<P>.cs (phase (b)); every other
    // build (plain net8.0, tests) has no factory and runs on NeutralPerformance. The seam is built exactly once, under a gate.
    internal sealed partial class FacadeRuntime
    {
        private INativePerformance? _performance;
        private readonly object _performanceGate = new object();
        private int _performanceFactoryCalls;

        /// <summary>How many times the native seam factory ran (test hook: must never exceed 1).</summary>
        internal int PerformanceFactoryCalls => Volatile.Read(ref _performanceFactoryCalls);

        public INativePerformance Performance
        {
            get
            {
                var seam = Volatile.Read(ref _performance);
                if (seam != null) return seam;
                // Built exactly once: the native seam constructors subscribe to lifecycle, so a discarded racing instance would leak.
                lock (_performanceGate)
                {
                    return _performance ??= CreateOrNeutralPerformance();
                }
            }
        }

        private INativePerformance CreateOrNeutralPerformance()
        {
            Interlocked.Increment(ref _performanceFactoryCalls);
            INativePerformance? native = null;
            CreatePerformanceNative(ref native);
            return native ?? new NeutralPerformance();
        }

        partial void CreatePerformanceNative(ref INativePerformance? native);

        internal FacadeRuntime UsePerformance(INativePerformance fake)
        {
            _performance = fake;
            return this;
        }
    }
}
