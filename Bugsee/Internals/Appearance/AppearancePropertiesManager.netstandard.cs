using System;
using BugseePlugin.Appearance;

namespace BugseePlugin.Internals
{
    internal sealed partial class AppearancePropertiesManager
    {
        private static Tuple<IBugseeColor, string?> GetOrSetPropertyPlatform(BugseeAppearanceProperties prop, Tuple<IBugseeColor?, string?>? value)
        {
            return Tuple.Create<IBugseeColor, string?>(BugseeColor.Empty, null);
        }
    }
}
