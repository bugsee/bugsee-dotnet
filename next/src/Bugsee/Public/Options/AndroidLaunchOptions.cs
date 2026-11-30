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

        internal const string NotificationBarTriggerName = "NotificationBarTrigger";
        internal const string LogLevelName = "LogLevel";
        internal const string VideoQualityName = "VideoQuality";
        internal const string ReportingTriggerByBroadcastName = "ReportingTriggerByBroadcast";
        internal const string ReportHandlerCallbackTimeoutName = "ReportHandlerCallbackTimeout";
        internal const string ReportingDefaultErrorPriorityName = "ReportingDefaultErrorPriority";
        internal const string VideoModeName = "VideoMode";
        internal const string ServiceModeName = "ServiceMode";
        internal const string NetworkResponseReadAheadName = "NetworkResponseReadAhead";

        /// <summary>
        /// When the managed side releases the Android startup hold (the hold keeps every display blacked out until the first
        /// secure rectangles are published). <see cref="BugseeStartupHoldRelease.AfterFirstPublish"/> (the default) releases
        /// after the secure rectangles were published; <see cref="BugseeStartupHoldRelease.Early"/> releases as soon as launch
        /// starts, before the native launch. Whatever the value, the hold is released on every launch path, failures included.
        /// To remove the hold at build time see docs/facade/p2-lifecycle.md.
        /// </summary>
        /// <remarks>Without a native SDK: stored, never used. Never throws.</remarks>
        public BugseeStartupHoldRelease StartupHoldRelease
        {
            get => Get(StartupHoldReleaseName, BugseeStartupHoldRelease.AfterFirstPublish);
            set => Put(StartupHoldReleaseName, value);
        }

        internal const string StartupHoldReleaseName = "StartupHoldRelease";

        /// <summary>Lets the user trigger a report from the notification bar. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool NotificationBarTrigger
        {
            get => Get(NotificationBarTriggerName, false);
            set
            {
                Put(NotificationBarTriggerName, value);
            }
        }

        /// <summary>Minimal log level of captured Logcat messages. No effect when CaptureLogs is off. Reads as <c>BugseeLogLevel.Verbose</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeLogLevel LogLevel
        {
            get => Get(LogLevelName, BugseeLogLevel.Verbose);
            set
            {
                Put(LogLevelName, value);
            }
        }

        /// <summary>Quality of the encoded video. Reads as <c>BugseeAndroidVideoQuality.Default</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeAndroidVideoQuality VideoQuality
        {
            get => Get(VideoQualityName, BugseeAndroidVideoQuality.Default);
            set
            {
                Put(VideoQualityName, value);
            }
        }

        /// <summary>Allows triggering a report with a broadcast intent. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ReportingTriggerByBroadcast
        {
            get => Get(ReportingTriggerByBroadcastName, false);
            set
            {
                Put(ReportingTriggerByBroadcastName, value);
            }
        }

        /// <summary>Timeout, in seconds, of the report handler callback. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int ReportHandlerCallbackTimeout
        {
            get => Get(ReportHandlerCallbackTimeoutName, 30);
            set
            {
            if (value < 0)
            {
                Reject(nameof(ReportHandlerCallbackTimeout));
                return;
            }
                Put(ReportHandlerCallbackTimeoutName, value);
            }
        }

        /// <summary>Default priority of error reports. Reads as <c>BugseeSeverityLevel.High</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeSeverityLevel ReportingDefaultErrorPriority
        {
            get => Get(ReportingDefaultErrorPriorityName, BugseeSeverityLevel.High);
            set
            {
                Put(ReportingDefaultErrorPriorityName, value);
            }
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public BugseeAndroidVideoMode VideoMode
        {
            get => Get(VideoModeName, BugseeAndroidVideoMode.V3);
            set => Put(VideoModeName, value);
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public bool ServiceMode
        {
            get => Get(ServiceModeName, false);
            set => Put(ServiceModeName, value);
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK has no such launch option; the value is kept for reading back and is not sent.", false)]
        public bool NetworkResponseReadAhead
        {
            get => Get(NetworkResponseReadAheadName, false);
            set => Put(NetworkResponseReadAheadName, value);
        }
    }
}
