using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateNativeCore(ref INativeCore? core) => core = new BugseePlugin.Platforms.Droid.AndroidNativeCore();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>Android implementation of the worked seam example (<see cref="INativeCore"/>).</summary>
    internal sealed class AndroidNativeCore : INativeCore
    {
        public NativePlatform? Platform => NativePlatform.Android;
    }
}
