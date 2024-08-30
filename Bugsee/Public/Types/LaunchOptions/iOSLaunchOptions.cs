using System;
using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// Contains options that help you configure the behavior of Bugsee.
    /// </summary>
    public class IOSLaunchOptions : BugseeLaunchOptions
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.IOSLaunchOptions"/> class.
        /// </summary>
        public IOSLaunchOptions() : base()
        {
            // Set defaults
            this.SetDefaults();
        }

        /// <summary>
        /// 
        /// </summary>
        protected override void SetDefaults()
        {
            base.SetDefaults();

            MonitorDiskSpace = false;
            ScreenshotToReport = true;
            KillDetection = false;
            MonitorBluetoothStatus = false;
            Style = BugseeIosVisualStyle.Default;
            CaptureOSLogs = false;
            CaptureAVPlayer = false;
        }

        /// <summary>
        /// Resets all the options to their default values.
        /// </summary>
        public override void Reset()
        {
            base.Reset();

            this.SetDefaults();
        }

        /// <summary>
        /// Returns a new instance of <see cref="T:BugseePlugin.IOSLaunchOptions"/>
        /// with all options set to their defaults.
        /// </summary>
        /// <returns>The default launch options.</returns>
        public static BugseeLaunchOptions GetDefaultOptions()
        {
            return new IOSLaunchOptions();
        }

        /// <summary>
        /// Controls whether Bugsee should monitor disk space. Disabled by default
        /// due to the privacy restrictions.
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool MonitorDiskSpace
        {
            get => (bool)this["MonitorDiskSpace"]!;
            set => this["MonitorDiskSpace"] = value;
        }

        /// <summary>
        /// Screenshot key to trigger report
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ScreenshotToReport
        {
            get => (bool)this["ScreenshotToReport"]!;
            set => this["ScreenshotToReport"] = value;
        }

        /// <summary>
        /// Detect abnormal termination (experimental)
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool KillDetection
        {
            get => (bool)this["BugseeKillDetectionKey"]!;
            set => this["BugseeKillDetectionKey"] = value;
        }

        /// <summary>
        /// Constantly monitor Bluetooth status
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool MonitorBluetoothStatus
        {
            get => (bool)this["MonitorBluetoothStatus"]!;
            set => this["MonitorBluetoothStatus"] = value;
        }

        /// <summary>
        /// Controls whether OSLog messages are captured. Disabled by
        /// default. Note that OSLog capturing incurs a performance
        /// slight penalty, thus, please measure the impact for your
        /// specific use case.
        /// </summary>
        public bool CaptureOSLogs
        {
            get => (bool)this["CaptureOSLogs"]!;
            set => this["CaptureOSLogs"] = value;
        }

        /// <summary>
        /// Defines the style which is used in Bugsee reporting UI
        /// </summary>
        /// <value>The style.</value>
        public BugseeIosVisualStyle Style
        {
            get
            {
                var styleObj = this["BugseeStyle"];

                if (styleObj != null)
                {
                    return (BugseeIosVisualStyle)Enum.Parse(typeof(BugseeIosVisualStyle), styleObj?.ToString() ?? "Default");
                }

                return BugseeIosVisualStyle.Default;
            }
            set
            {
                var newValue = Enum.GetName(typeof(BugseeIosVisualStyle), value);
                if (newValue != null)
                {
                    SetValueWithoutDefault("BugseeStyle", newValue);
                }
            }
        }

        /// <summary>
        /// Controls whether video inside AVPlayerLayer and within
        /// separate windows is captured. May incur a slight
        /// performance penalty. Disabled by default.
        /// </summary>
        public bool CaptureAVPlayer {
            get => (bool)this["CaptureAVPlayer"]!;
            set => this["CaptureAVPlayer"] = value;
        }
    }
}
