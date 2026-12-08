namespace BugseePlugin
{
    /// <summary>
    /// The instance form of <see cref="Bugsee"/>, same members and same behavior, for dependency injection and
    /// mocking. Each module adds its members in <c>IBugsee.&lt;Area&gt;.cs</c>; a reflection test keeps the interface
    /// and the static class in step.
    /// </summary>
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.IsSupported"/>.</summary>
        bool IsSupported { get; }
    }
}
