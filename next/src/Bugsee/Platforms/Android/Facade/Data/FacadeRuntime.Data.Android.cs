using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Platforms.Droid.Facade;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateDataNative(ref INativeData? native) => native = new AndroidNativeData();
    }
}
