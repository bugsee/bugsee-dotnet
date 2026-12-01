using BugseePlugin.Internal.Facade.Performance;
using BugseePlugin.Platforms.Ios.Facade;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreatePerformanceNative(ref INativePerformance? native) => native = new IosNativePerformance();
    }
}
