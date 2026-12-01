using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Platforms.Ios.Facade;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreatePrivacyNative(ref INativePrivacy? native) => native = new IosNativePrivacy();
    }
}
