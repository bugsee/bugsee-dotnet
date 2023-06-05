using System;
using ObjCRuntime;


namespace BugseePlugin.iOS.Bindings
{
    [Native]
    internal enum BugseeLogLevel : ulong // nuint
    {
        Invalid = 0,
        Error,
        Warning,
        Info,
        Debug,
        Verbose
    }

    [Native]
    internal enum BugseeSeverityLevel : ulong // nuint
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4,
        Blocker = 5
    }

    [Native]
    internal enum BugseeFrameRate : ulong // nuint
    {
        Low = 1,
        High = 2
    }

    [Native]
    public enum BugseeNetworkType : ulong
    {
        Network,
        WebSocket,
        UDPSocket
    }

    [Native]
    public enum BugseeStyle : ulong
    {
        Light,
        Dusk,
        BasedOnStatusBar
    }

    [Native]
    public enum BugseeLifecycleEventType : ulong
    {
        /**
         * Event is dispatched when Bugsee was successfully launched
         */
        BugseeLifecycleEventLaunched = 0,
        /**
         * Event is dispatched when Bugsee is started after being stopped
         */
        BugseeLifecycleEventStarted = 1,
        /**
         * Event is dispatched when Bugsee is stopped
         */
        BugseeLifecycleEventStopped = 2,
        /**
         * Event is dispatched when Bugsee recording is resumed after being paused
         */
        BugseeLifecycleEventResumed = 3,
        /**
         * Event is dispatched when Bugsee recording is paused
         */
        BugseeLifecycleEventPaused = 4,
        /**
         * Event is dispatched when Bugsee is launched and pending crash report is
         * discovered. That usually means that app was relaunched after crash.
         */
        BugseeLifecycleEventRelaunchedAfterCrash = 5,
        /**
         * Event is dispatched before the reporting UI is shown
         */
        BugseeLifecycleEventBeforeReportShown = 6,
        /**
         * Event is dispatched when reporting UI is shown
         */
        BugseeLifecycleEventAfterReportShown = 7,
        /**
         * Event is dispatched when report is about to be uploaded to the server
         */
        BugseeLifecycleEventBeforeReportUploaded = 8,
        /**
         * Event is dispatched when report was successfully uploaded to the server
         */
        BugseeLifecycleEventAfterReportUploaded = 8,
        /**
         * Event is dispatched before the Feedback controller is shown
         */
        BugseeLifecycleEventBeforeFeedbackShown = 9,
        /**
         * Event is dispatched after the Feedback controller is shown
         */
        BugseeLifecycleEventAfterFeedbackShown = 10
    }
}
