using System;
using BugseePlugin.Internal.Facade.Appearance;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Colors and texts of the built-in Bugsee screens (<see cref="IBugseeAppearance.Report"/>, <see cref="IBugseeAppearance.Feedback"/>).
        /// A name the running platform lacks is ignored when set (one debug warning) and reads as null.
        /// </summary>
        /// <remarks>Without a native SDK: writes are dropped and reads return null. Never throws.</remarks>
        public static IBugseeAppearance Appearance => RootAppearance.Instance;

        /// <summary>Does nothing: Bugsee 7 reads the keyboard state itself.</summary>
        /// <param name="isVisible">Ignored.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        [Obsolete("Has no effect in Bugsee 7: the SDK tracks the keyboard itself.", false)]
        public static void SetKeyboardVisibility(bool isVisible)
        {
        }
    }
}
