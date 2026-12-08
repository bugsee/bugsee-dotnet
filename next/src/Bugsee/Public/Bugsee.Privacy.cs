using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Privacy;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Starts a blackout: recordings and screenshots are black until <see cref="EndBlackout"/>. Works before launch (the
        /// SDK holds it).
        /// </summary>
        /// <remarks>Without a native SDK: remembered in memory (<see cref="IsBlackout"/> reads it back).</remarks>
        public static void StartBlackout() => Guard.Run(() => PrivacyOperations.StartBlackout(FacadeRuntime.Current));

        /// <summary>Ends a blackout started with <see cref="StartBlackout"/>.</summary>
        /// <remarks>Without a native SDK: clears the in-memory flag.</remarks>
        public static void EndBlackout() => Guard.Run(() => PrivacyOperations.EndBlackout(FacadeRuntime.Current));

        /// <summary>Whether a blackout is active.</summary>
        /// <remarks>Without a native SDK: the in-memory flag.</remarks>
        public static bool IsBlackout => Guard.Run(() => PrivacyOperations.IsBlackout(FacadeRuntime.Current), false);

        /// <summary>Pauses recording by starting a blackout. Use <see cref="StartBlackout"/>.</summary>
        /// <remarks>Without a native SDK: as <see cref="StartBlackout"/>.</remarks>
        [Obsolete("Use StartBlackout()/EndBlackout()", false)]
        public static void Pause() => StartBlackout();

        /// <summary>Resumes recording by ending the blackout. Use <see cref="EndBlackout"/>.</summary>
        /// <remarks>Without a native SDK: as <see cref="EndBlackout"/>.</remarks>
        [Obsolete("Use StartBlackout()/EndBlackout()", false)]
        public static void Resume() => EndBlackout();

        /// <summary>
        /// Hides a rectangle of the screen in recordings and screenshots. The unit is dp on Android and points on iOS, the
        /// origin is the top-left of the app window, and the rectangle applies to the main display. (The previous SDK passed the
        /// numbers to the platform unchanged, which on Android meant pixels; they are now converted.) Adding an equal rectangle twice
        /// keeps one.
        /// </summary>
        /// <param name="rect">The rectangle; its width and height must be greater than zero.</param>
        /// <remarks>Without a native SDK: remembered in memory (<see cref="GetAllSecureRects"/> reads it back).</remarks>
        public static void AddSecureRect(IBugseeSecureRect rect) =>
            Guard.Run(() => PrivacyOperations.AddSecureRect(FacadeRuntime.Current, rect));

        /// <summary>Removes a rectangle added with <see cref="AddSecureRect"/>; an equal rectangle is matched by its four numbers.</summary>
        /// <param name="rect">The rectangle.</param>
        /// <remarks>Without a native SDK: removes it from the in-memory set.</remarks>
        public static void RemoveSecureRect(IBugseeSecureRect rect) =>
            Guard.Run(() => PrivacyOperations.RemoveSecureRect(FacadeRuntime.Current, rect));

        /// <summary>The manual rectangles currently set, in the order they were added.</summary>
        /// <remarks>Without a native SDK: the in-memory set.</remarks>
        public static IBugseeSecureRect[] GetAllSecureRects() =>
            Guard.Run(() => PrivacyOperations.GetAllSecureRects(FacadeRuntime.Current), Array.Empty<IBugseeSecureRect>());

        /// <summary>Removes every manual rectangle (rectangles of controls marked secure are not affected).</summary>
        /// <remarks>Without a native SDK: clears the in-memory set.</remarks>
        public static void RemoveAllSecureRects() =>
            Guard.Run(() => PrivacyOperations.RemoveAllSecureRects(FacadeRuntime.Current));
    }
}
