using System.Threading;
using BugseePlugin.Internal.Facade.Data;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 data area (user identifier, attributes, events, traces, app log, breadcrumbs, notify).
    // PHASE (b): Platforms/<P>/Facade/Data/FacadeRuntime.Data.<P>.cs will implement CreateDataNative once the bindings
    // land; until then every build, including Android and iOS, runs on NeutralData.
    internal sealed partial class FacadeRuntime
    {
        private INativeData? _data;

        public INativeData Data => LazyInitializer.EnsureInitialized(ref _data, CreateOrNeutralData)!;

        private INativeData CreateOrNeutralData()
        {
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
