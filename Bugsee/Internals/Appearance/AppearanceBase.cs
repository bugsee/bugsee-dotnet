using System;
using BugseePlugin.Internals;

namespace BugseePlugin.Internals
{
    /// <summary>
    /// Base class for appearance properties containers
    /// </summary>
    internal class AppearanceBase
    {
        private Func<BugseeAppearanceProperties, Tuple<IBugseeColor?, string?>?, Tuple<IBugseeColor, string?>> getSetHandler;

        internal AppearanceBase(Func<BugseeAppearanceProperties, Tuple<IBugseeColor?, string?>?, Tuple<IBugseeColor, string?>> getSetHandler)
        {
            this.getSetHandler = getSetHandler;
        }


        internal Tuple<IBugseeColor, string?> g(BugseeAppearanceProperties prop)
        {
            return getSetHandler(prop, null);
        }

        internal void s(BugseeAppearanceProperties prop, Tuple<IBugseeColor?, string?> value)
        {
            getSetHandler(prop, value);
        }
    }
}
