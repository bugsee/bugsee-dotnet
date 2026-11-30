namespace BugseePlugin
{
    /// <summary>The versions of the wrapper and of the native Bugsee SDK behind it. See <c>Bugsee.Version</c>.</summary>
    public sealed class BugseeVersionInfo
    {
        internal BugseeVersionInfo(string wrapperVersion, string nativeSdkVersion, string? nativeSdkBuild)
        {
            WrapperVersion = wrapperVersion;
            NativeSdkVersion = nativeSdkVersion;
            NativeSdkBuild = nativeSdkBuild;
        }

        /// <summary>The version of this .NET package, or "unknown".</summary>
        public string WrapperVersion { get; }

        /// <summary>The version of the native SDK, or "unknown" when there is none (plain net8.0) or it cannot be read.</summary>
        public string NativeSdkVersion { get; }

        /// <summary>The build of the native SDK where the platform reports one (Android), otherwise null.</summary>
        public string? NativeSdkBuild { get; }
    }
}
