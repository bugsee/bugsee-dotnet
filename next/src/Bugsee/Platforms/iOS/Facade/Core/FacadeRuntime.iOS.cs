using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateNativeCore(ref INativeCore? core) => core = new BugseePlugin.Platforms.Ios.IosNativeCore();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>iOS implementation of the worked seam example (<see cref="INativeCore"/>).</summary>
    internal sealed class IosNativeCore : INativeCore
    {
        public NativePlatform? Platform => NativePlatform.Ios;
    }
}
