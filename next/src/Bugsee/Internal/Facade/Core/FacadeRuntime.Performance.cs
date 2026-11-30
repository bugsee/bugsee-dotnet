using System.Threading;
using BugseePlugin.Internal.Facade.Performance;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 spans area (transactions and spans).
    // PHASE (b): Platforms/<P>/Facade/Performance/FacadeRuntime.Performance.<P>.cs will implement CreatePerformanceNative once
    // the bindings land; until then every build, including Android and iOS, runs on NeutralPerformance.
    internal sealed partial class FacadeRuntime
    {
        private INativePerformance? _performance;
        private int _performanceFactoryCalls;

        /// <summary>How many times the native seam factory ran (test hook: must never exceed 1).</summary>
        internal int PerformanceFactoryCalls => Volatile.Read(ref _performanceFactoryCalls);

        public INativePerformance Performance => LazyInitializer.EnsureInitialized(ref _performance, CreateOrNeutralPerformance)!;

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
