namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>
    /// The one <see cref="IBugsee"/> implementation: every member forwards to the static <see cref="Bugsee"/>, so the
    /// two forms cannot drift. A module adds its forwarding members in the same <c>IBugsee.&lt;Area&gt;.cs</c> file
    /// that declares them on the interface (that file therefore has two namespace blocks).
    /// </summary>
    internal sealed partial class BugseeInstance : IBugsee
    {
        public static BugseeInstance Default { get; } = new BugseeInstance();

        public bool IsSupported => Bugsee.IsSupported;
    }
}
