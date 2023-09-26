using System;


namespace BugseePlugin
{
    /// <summary>
    /// Bugsee log level
    /// </summary>
    public enum BugseeLogLevel : ulong // nuint
    {
        /// <summary>
        /// Invalid logging level
        /// </summary>
        Invalid = 0,
        /// <summary>
        /// Error
        /// </summary>
        Error,
        /// <summary>
        /// Warning
        /// </summary>
        Warning,
        /// <summary>
        /// Informational message (default)
        /// </summary>
        Info,
        /// <summary>
        /// Debug message
        /// </summary>
        Debug,
        /// <summary>
        /// Verboase
        /// </summary>
        Verbose
    }

    /// <summary>
    /// Bugsee issue severity level
    /// </summary>
    public enum BugseeSeverityLevel : ulong // nuint
    {
        /// <summary>
        /// Low
        /// </summary>
        Low = 1,
        /// <summary>
        /// Medium
        /// </summary>
        Medium = 2,
        /// <summary>
        /// High
        /// </summary>
        High = 3,
        /// <summary>
        /// Critical
        /// </summary>
        Critical = 4,
        /// <summary>
        /// Blocker
        /// </summary>
        Blocker = 5
    }

    /// <summary>
    /// Bugsee frame rate.
    /// </summary>
    public enum BugseeFrameRate : ulong // nuint
    {
        /// <summary>
        /// Low frame rate
        /// </summary>
        Low = 1,
        /// <summary>
        /// Medium frame rate
        /// </summary>
        Medium = 2,
        /// <summary>
        /// High frame rate
        /// </summary>
        High = 3
    }

    /// <summary>
    /// Type of issue
    /// </summary>
    public enum BugseeIssueType : byte
    {
        /// <summary>
        /// Issue is a bug
        /// </summary>
        Bug = 1,
        /// <summary>
        /// Issue is error
        /// </summary>
        Error = 2,
        /// <summary>
        /// Issue is crash
        /// </summary>
        Crash = 3
    }

    /// <summary>
    /// Type of network event
    /// </summary>
    public enum BugseeNetworkEventType : byte
    {
        /// <summary>
        /// Event fired before request is being made (start of the reqeust)
        /// </summary>
        Before = 1, // before
        /// <summary>
        /// Request is completed
        /// </summary>
        Complete = 2, // complete
        /// <summary>
        /// Request was cancelled
        /// </summary>
        Cancel = 3, // cancel
        /// <summary>
        /// Request completed with error (or failed wihtout being sent)
        /// </summary>
        Error = 4 // error

    }

    /// <summary>
    /// Bugsee network event no body reason.
    /// </summary>
    public enum BugseeNetworkEventNoBodyReason : byte
    {
        /// <summary>
        /// No reason. Body must be available.
        /// </summary>
        None = 0,
        /// <summary>
        /// Body size is too large to be captured
        /// </summary>
        SizeTooLarge = 1, // size_too_large
        /// <summary>
        /// Request conten type is not supported
        /// </summary>
        UnsupportedContentType = 2, // unsupported_content_type
        /// <summary>
        /// Request/Reponse was not bundled with content type information
        /// </summary>
        NoContentType = 3, // no_content_type
        /// <summary>
        /// Body can't be read
        /// </summary>
        CantReadData = 4 // cant_read_data
    }

    /// <summary>
    /// Visual style options for UI on iOS
    /// </summary>
    public enum BugseeIosVisualStyle : byte
    {
        /// <summary>
        /// Use default color scheme
        /// </summary>
        Default = 1,
        /// <summary>
        /// Use fark color scheme
        /// </summary>
        Dark = 2,
        /// <summary>
        /// Color scheme is based on status bar
        /// </summary>
        BasedOnStatusBar = 3
    }

    /// <summary>
    /// Contains lifecycle event types
    /// </summary>
    public enum BugseeLifecycleEventType : ulong
    {
        /**
         * Event is dispatched when Bugsee was successfully launched
         */
        Launched = 0,
        /**
         * Event is dispatched when Bugsee is started after being stopped
         */
        Started = 1,
        /**
         * Event is dispatched when Bugsee is stopped
         */
        Stopped = 2,
        /**
         * Event is dispatched when Bugsee recording is resumed after being paused
         */
        Resumed = 3,
        /**
         * Event is dispatched when Bugsee recording is paused
         */
        Paused = 4,
        /**
         * Event is dispatched when Bugsee is launched and pending crash report is
         * discovered. That usually means that app was relaunched after crash.
         */
        RelaunchedAfterCrash = 5,
        /**
         * Event is dispatched before the reporting UI is shown
         */
        BeforeReportShown = 6,
        /**
         * Event is dispatched when reporting UI is shown
         */
        AfterReportShown = 7,
        /**
         * Event is dispatched when report is about to be uploaded to the server
         */
        BeforeReportUploaded = 8,
        /**
         * Event is dispatched when report was successfully uploaded to the server
         */
        AfterReportUploaded = 9,
        /**
         * Event is dispatched before the Feedback controller is shown
         */
        BeforeFeedbackShown = 10,
        /**
         * Event is dispatched after the Feedback controller is shown
         */
        AfterFeedbackShown = 11,
        /**
         * Event is dispatched right before bug/error/crash report is about to be assembled
         */
        BeforeReportAssembled = 12,
        /**
         * Event is dispatched right after bug/error/crash report is assembled
         */
        AfterReportAssembled = 13
    }

    /// <summary>
    /// Video capturing modes
    /// </summary>
    public enum BugseeAndroidVideoMode : int
    {
        /// <summary>
        /// No video
        /// </summary>
        None = 0,
        /// <summary>
        /// User is not asked to allow video recording, but frame rate is
        /// lower comparing to {@link VideoMode#V2} mode and some special views
        /// like status bar, soft keyboard and views, which contain Surface
        /// (MapView, VideoView, GlSurfaceView, etc.) are not recorded.
        /// </summary>
        V1 = 1,
        /// <summary>
        /// All types of views are recorded, but user is asked to allow
        /// video recording.
        /// </summary>
        V2 = 2,
        /// <summary>
        /// User is not asked to allow video recording, but frame rate is lower
        /// comparing to {@link VideoMode#V2} and system views like status bar
        /// and soft keyboard are not recorded. This mode is <b>experimental</b>
        /// and works only on Android API level 24 and higher. On lower API
        /// levels video mode is automatically switched to {@link VideoMode#V1}.
        /// </summary>
        V3 = 3
    }

    public enum BugseeAndroidVideoQuality : int
    {
        /// <summary>
        /// Default video quality suitable for most scenarios. The resulting video is
        /// encoded into container with resolution of up to 640x640
        /// </summary>
        Default = 0,
        /// <summary>
        /// Suitable for visual contents with medium original resolution (up to 2K pixels).
        /// The resulting video is encoded into container with resolution of up to 960x960
        /// </summary>
        Medium = 1,
        /// <summary>
        /// Suitable for visual contents with high original resolution (more than 2K pixels).
        /// The resulting video is encoded into container with resolution of up to 1280x1280
        /// </summary>
        High = 2
    }
}
