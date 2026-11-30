namespace BugseePlugin
{
    /// <summary>
    /// The Bugsee SDK entry point. All members are static and callable from any thread. Each module of the facade adds
    /// its members in its own partial file (<c>Bugsee.&lt;Area&gt;.cs</c>); this file holds only what belongs to no area.
    /// </summary>
    public static partial class Bugsee
    {
        /// <summary>Whether a native Bugsee SDK backs this build (Android and iOS). False on plain net8.0.</summary>
        public static bool IsSupported => false;

        /// <summary>The instance form of this API, for dependency injection and mocking.</summary>
        public static IBugsee GetInstance() => Internal.Facade.Core.BugseeInstance.Default;
    }
}
