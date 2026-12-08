using System;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.Appearance"/>.</summary>
        IBugseeAppearance Appearance { get; }

        /// <summary>See <see cref="Bugsee.SetKeyboardVisibility"/>.</summary>
        [Obsolete("Has no effect in Bugsee 7: the SDK tracks the keyboard itself.", false)]
        void SetKeyboardVisibility(bool isVisible);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public IBugseeAppearance Appearance => Bugsee.Appearance;

#pragma warning disable CS0618 // forwarding to the obsolete static on purpose
        [System.Obsolete("Has no effect in Bugsee 7: the SDK tracks the keyboard itself.", false)]
        public void SetKeyboardVisibility(bool isVisible) => Bugsee.SetKeyboardVisibility(isVisible);
#pragma warning restore CS0618
    }
}
