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

        /// <summary>Captures disk space information. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool MonitorDiskSpace { get; set; }

        /// <summary>Captures the Bluetooth status. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool MonitorBluetoothStatus { get; set; }

        /// <summary>Captures OSLog messages. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CaptureOSLogs { get; set; }

        /// <summary>Captures AVPlayer video content. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CaptureAVPlayer { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK has no such launch option; use ScreenshotEnabled. The value is kept for reading back and is not sent.", false)]
        public bool ScreenshotToReport { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK removed this option; the value is kept for reading back and is not sent.", false)]
        public bool KillDetection { get; set; }

        /// <summary>Obsolete, kept for source compatibility.</summary>
        [Obsolete("The 7.x SDK has no matching launch option; the value is kept for reading back and is not sent.", false)]
        public BugseeIosVisualStyle Style { get; set; }
    }
}
