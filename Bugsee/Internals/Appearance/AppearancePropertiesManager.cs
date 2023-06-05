using System;
namespace BugseePlugin.Internals
{
    internal sealed partial class AppearancePropertiesManager
    {
        internal AppearancePropertiesManager()
        {
        }

        internal static Tuple<IBugseeColor, string?> GetOrSetProperty(BugseeAppearanceProperties prop, Tuple<IBugseeColor?, string?>? value)
        {
            return GetOrSetPropertyPlatform(prop, value);
        }
    }
}
