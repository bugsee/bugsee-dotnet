using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Platforms.Droid.Facade;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreatePrivacyNative(ref INativePrivacy? native) => native = new AndroidNativePrivacy();
    }
}
