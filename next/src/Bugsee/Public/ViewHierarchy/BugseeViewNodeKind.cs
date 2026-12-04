namespace BugseePlugin
{
    /// <summary>What a node of an app UI tree is, as far as the Bugsee view-hierarchy walk needs to know.</summary>
    public enum BugseeViewNodeKind
    {
        /// <summary>The application object (the root the provider names; providers do not return it as a node).</summary>
        Application = 0,

        /// <summary>A top-level window. Its platform handle is the native window owner (an Activity on Android, a UIWindow on iOS).</summary>
        Window = 1,

        /// <summary>A page or screen.</summary>
        Page = 2,

        /// <summary>A container of other views.</summary>
        Layout = 3,

        /// <summary>A leaf or ordinary view.</summary>
        View = 4,

        /// <summary>
        /// A node that has no native view of its own (for example a navigation shell item). It has no platform handle and is
        /// reported only when it has reported children; its bounds are the union of theirs.
        /// </summary>
        Composite = 5,
    }
}
