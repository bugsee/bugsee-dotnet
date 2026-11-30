using System.Threading;
using BugseePlugin.Internal.Facade.Data;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 data area (user identifier, attributes, events, traces, app log, breadcrumbs, notify).
    // Android and iOS implement CreateDataNative in Platforms/<P>/Facade/Data/FacadeRuntime.Data.<P>.cs (phase (b)); every other
    // build (plain net8.0, tests) has no factory and runs on NeutralData. The seam is built exactly once, under a gate.
    internal sealed partial class FacadeRuntime
    {
        private INativeData? _data;
        private readonly object _dataGate = new object();
        private int _dataFactoryCalls;

        /// <summary>How many times the native seam factory ran (test hook: must never exceed 1).</summary>
        internal int DataFactoryCalls => Volatile.Read(ref _dataFactoryCalls);

        public INativeData Data
        {
            get
            {
                var seam = Volatile.Read(ref _data);
                if (seam != null) return seam;
                // Built exactly once: the native seam constructors subscribe to lifecycle, so a discarded racing instance would leak.
                lock (_dataGate)
                {
                    return _data ??= CreateOrNeutralData();
                }
            }
        }

        private INativeData CreateOrNeutralData()
        {
            Interlocked.Increment(ref _dataFactoryCalls);
            INativeData? native = null;
            CreateDataNative(ref native);
            return native ?? new NeutralData();
        }

        partial void CreateDataNative(ref INativeData? native);

        internal FacadeRuntime UseData(INativeData fake)
        {
            _data = fake;
            return this;
        }
    }
}
