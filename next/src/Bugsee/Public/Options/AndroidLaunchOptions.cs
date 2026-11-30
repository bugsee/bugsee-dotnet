#pragma warning disable RS0022 // the previous SDK's shape: only the two platform classes can be created, the base stays closed
using System;

namespace BugseePlugin
{
    /// <summary>Launch options for an Android app.</summary>
    public class AndroidLaunchOptions : BugseeLaunchOptions
    {
        /// <summary>Creates the options with every value unset.</summary>
        public AndroidLaunchOptions()
        {
        }

        /// <summary>Returns new options with every value unset.</summary>
        public static BugseeLaunchOptions GetDefaultOptions() => new AndroidLaunchOptions();

        /// <summary>When the Android startup hold is released. Stub.</summary>
        public BugseeStartupHoldRelease StartupHoldRelease { get; set; }

        /// <summary>Lets the user trigger a report from the notification bar. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool NotificationBarTrigger { get; set; }

        /// <summary>Minimal log level of captured Logcat messages. No effect when CaptureLogs is off. Reads as <c>BugseeLogLevel.Verbose</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeLogLevel LogLevel { get; set; }

        /// <summary>Quality of the encoded video. Reads as <c>BugseeAndroidVideoQuality.Default</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeAndroidVideoQuality VideoQuality { get; set; }

        /// <summary>Allows triggering a report with a broadcast intent. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ReportingTriggerByBroadcast { get; set; }

        /// <summary>Timeout, in seconds, of the report handler callback. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        public int ReportHandlerCallbackTimeout { get; set; }

        /// <summary>Default priority of error reports. Reads as <c>BugseeSeverityLevel.High</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeSeverityLevel ReportingDefaultErrorPriority { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public BugseeAndroidVideoMode VideoMode { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public bool ServiceMode { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public bool NetworkResponseReadAhead { get; set; }
    }
}
