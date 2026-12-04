namespace BugseePlugin
{
    /// <summary>The outcome of <c>Bugsee.LaunchAsync</c> and <c>Bugsee.RelaunchAsync</c>.</summary>
    public enum LaunchResult
    {
        /// <summary>The native SDK accepted the launch and is running or starting. Use <c>Bugsee.WaitUntilLaunchedAsync</c> to confirm capture.</summary>
        Launched = 0,

        /// <summary>Bugsee is already launched or a launch is in progress; the options of this call were not applied.</summary>
        AlreadyRunning = 1,

        /// <summary>The SDK accepted the launch but capture has not started yet (for example the app is in the background). Wait with <c>Bugsee.WaitUntilLaunchedAsync</c>.</summary>
        Deferred = 2,

        /// <summary>Bugsee is stopping; launch again after <c>Bugsee.Stop</c> completed.</summary>
        StopInProgress = 3,

        /// <summary>The application token is null, empty or blank. No native call was made.</summary>
        InvalidToken = 4,

        /// <summary>The native SDK refused the launch, an option was invalid (for example the endpoint), or the native call failed.</summary>
        Refused = 5,

        /// <summary>There is no native Bugsee SDK in this build (plain net8.0).</summary>
        Unsupported = 6,
    }
}
