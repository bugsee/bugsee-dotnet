namespace BugseePlugin.Internal.Lifecycle
{
    /// <summary>
    /// What the managed layer believes the native SDK is doing. Derived ONLY from lifecycle
    /// events (workbook 4.6): Android has no status listener and the iOS delegate callback
    /// belongs to the app. <see cref="NotLaunched"/> is the initial value before any event
    /// has been seen; it is never produced by an event.
    /// </summary>
    internal enum SdkStatus
    {
        NotLaunched = 0,
        Launching,
        Launched,
        Stopping,
        Stopped,
    }
}
