using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    /// <summary>
    /// The Bugsee SDK entry point. All members are static and callable from any thread, and none of them throws into
    /// your code: a failure is dropped (with a warning in an attached debugger) and the member returns
    /// <c>false</c>, <c>null</c> or does nothing. Each module of the facade adds its members in its own partial file
    /// (<c>Bugsee.&lt;Area&gt;.cs</c>); this file holds only what belongs to no area.
    /// </summary>
    public static partial class Bugsee
    {
        /// <summary>
        /// Whether a native Bugsee SDK backs this build: true on Android and iOS, false on plain net8.0.
        /// </summary>
        /// <remarks>Without a native SDK: returns false. Never throws.</remarks>
        public static bool IsSupported => Guard.Run(() => FacadeRuntime.Current.IsSupported, false);

        /// <summary>The instance form of this API, for dependency injection and mocking.</summary>
        /// <remarks>Without a native SDK: returns an instance whose members behave as documented for the neutral platform.</remarks>
        public static IBugsee GetInstance() => BugseeInstance.Default;
    }
}
