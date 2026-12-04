using System;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.StartBlackout"/>.</summary>
        void StartBlackout();

        /// <summary>See <see cref="Bugsee.EndBlackout"/>.</summary>
        void EndBlackout();

        /// <summary>See <see cref="Bugsee.IsBlackout"/>.</summary>
        bool IsBlackout { get; }

        /// <summary>See <see cref="Bugsee.Pause"/>.</summary>
        [Obsolete("Use StartBlackout()/EndBlackout()", false)]
        void Pause();

        /// <summary>See <see cref="Bugsee.Resume"/>.</summary>
        [Obsolete("Use StartBlackout()/EndBlackout()", false)]
        void Resume();

        /// <summary>See <see cref="Bugsee.AddSecureRect"/>.</summary>
        void AddSecureRect(IBugseeSecureRect rect);

        /// <summary>See <see cref="Bugsee.RemoveSecureRect"/>.</summary>
        void RemoveSecureRect(IBugseeSecureRect rect);

        /// <summary>See <see cref="Bugsee.GetAllSecureRects"/>.</summary>
        IBugseeSecureRect[] GetAllSecureRects();

        /// <summary>See <see cref="Bugsee.RemoveAllSecureRects"/>.</summary>
        void RemoveAllSecureRects();
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void StartBlackout() => Bugsee.StartBlackout();

        public void EndBlackout() => Bugsee.EndBlackout();

        public bool IsBlackout => Bugsee.IsBlackout;

#pragma warning disable CS0618
        public void Pause() => Bugsee.Pause();

        public void Resume() => Bugsee.Resume();
#pragma warning restore CS0618

        public void AddSecureRect(IBugseeSecureRect rect) => Bugsee.AddSecureRect(rect);

        public void RemoveSecureRect(IBugseeSecureRect rect) => Bugsee.RemoveSecureRect(rect);

        public IBugseeSecureRect[] GetAllSecureRects() => Bugsee.GetAllSecureRects();

        public void RemoveAllSecureRects() => Bugsee.RemoveAllSecureRects();
    }
}
