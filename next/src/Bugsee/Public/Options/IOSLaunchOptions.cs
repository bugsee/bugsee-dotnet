#pragma warning disable RS0022 // the previous SDK's shape: only the two platform classes can be created, the base stays closed
using System;

namespace BugseePlugin
{
    /// <summary>Launch options for an iOS app.</summary>
    public class IOSLaunchOptions : BugseeLaunchOptions
    {
        /// <summary>Creates the options with every value unset.</summary>
        public IOSLaunchOptions()
        {
        }

        /// <summary>Returns new options with every value unset.</summary>
        public static BugseeLaunchOptions GetDefaultOptions() => new IOSLaunchOptions();

        internal const string MonitorDiskSpaceName = "MonitorDiskSpace";
        internal const string MonitorBluetoothStatusName = "MonitorBluetoothStatus";
        internal const string CaptureOSLogsName = "CaptureOSLogs";
        internal const string CaptureAVPlayerName = "CaptureAVPlayer";
        internal const string ScreenshotToReportName = "ScreenshotToReport";
        internal const string KillDetectionName = "KillDetection";
        internal const string StyleName = "Style";

        /// <summary>Captures disk space information. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool MonitorDiskSpace
        {
            get => Get(MonitorDiskSpaceName, false);
            set
            {
                Put(MonitorDiskSpaceName, value);
            }
        }

        /// <summary>Captures the Bluetooth status. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool MonitorBluetoothStatus
        {
            get => Get(MonitorBluetoothStatusName, false);
            set
            {
                Put(MonitorBluetoothStatusName, value);
            }
        }

        /// <summary>Captures OSLog messages. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CaptureOSLogs
        {
            get => Get(CaptureOSLogsName, false);
            set
            {
                Put(CaptureOSLogsName, value);
            }
        }

        /// <summary>Captures AVPlayer video content. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CaptureAVPlayer
        {
            get => Get(CaptureAVPlayerName, false);
            set
            {
                Put(CaptureAVPlayerName, value);
            }
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK has no such launch option; use ScreenshotEnabled. The value is kept for reading back and is not sent.", false)]
        public bool ScreenshotToReport
        {
            get => Get(ScreenshotToReportName, true);
            set => Put(ScreenshotToReportName, value);
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK removed this option; the value is kept for reading back and is not sent.", false)]
        public bool KillDetection
        {
            get => Get(KillDetectionName, false);
            set => Put(KillDetectionName, value);
        }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        [Obsolete("The 7.x SDK has no matching launch option; the value is kept for reading back and is not sent.", false)]
        public BugseeIosVisualStyle Style
        {
            get => Get(StyleName, BugseeIosVisualStyle.Default);
            set => Put(StyleName, value);
        }
    }
}
