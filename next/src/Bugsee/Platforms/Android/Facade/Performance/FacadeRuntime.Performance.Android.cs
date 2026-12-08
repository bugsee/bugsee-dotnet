using BugseePlugin.Internal.Facade.Performance;
using BugseePlugin.Platforms.Droid.Facade;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreatePerformanceNative(ref INativePerformance? native) => native = new AndroidNativePerformance();
    }
}
