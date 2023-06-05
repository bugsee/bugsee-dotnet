using System;
using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// Definition for the Bugsee launch options
    /// </summary>
	public interface IBugseeLaunchOptions
	{
        /// <summary>
        /// Serializes all options into the dictionary
        /// </summary>
        /// <returns></returns>
		IDictionary<string, object> SerializeOptions();

        /// <summary>
        /// Allows setting custom options
        /// </summary>
        /// <param name="optionKey"></param>
        /// <param name="optionValue"></param>
		void SetCustomOption(string optionKey, object optionValue);

        /// <summary>
        /// Gets or sets the video frame rate
        /// </summary>
        BugseeFrameRate FrameRate { get; set; }

        /// <summary>
        /// Maximum recording duration (in seconds)
        /// </summary>
        int MaxRecordingTime { get; set; }

        /// <summary>
        /// Shake gesture to trigger report
        /// </summary>
        bool ShakeToReport { get; set; }

        /// <summary>
        /// Catch and report application crashes and unhandled exceptions
        /// </summary>
        bool CrashReport { get; set; }

        /// <summary>
        /// Controls whether video recording is enabled
        /// </summary>
        bool VideoEnabled { get; set; }

        /// <summary>
        /// Controls whether console logs are captured
        /// </summary>
        bool CaptureLogs { get; set; }

        /// <summary>
        /// Capture network traffic
        /// </summary>
        bool MonitorNetwork { get; set; }

        /// <summary>
        /// Allow user to modify priority (in UI) when reporting manually
        /// </summary>
        bool ReportPrioritySelector { get; set; }

        /// <summary>
        /// Default priority for crashes
        /// </summary>
        BugseeSeverityLevel DefaultCrashPriority { get; set; }

        /// <summary>
        /// Default priority for bugs
        /// </summary>
        BugseeSeverityLevel DefaultBugPriority { get; set; }

        /// <summary>
        /// Attach screenshot to a report
        /// </summary>
        bool ScreenshotEnabled { get; set; }

        /// <summary>
        /// Enable View hierarchy capturing for bug reports
        /// </summary>
        bool ViewHierarchyEnabled { get; set; }

        /// <summary>
        /// Upload reports only when a device is connected to a Wi-Fi network
        /// </summary>
        bool WifiOnlyUpload { get; set; }

        /// <summary>
        /// Bugsee will avoid using more disk space than specified (in MB). If total Bugsee data size exceeds
        /// specified value, oldest recordings (even not sent) will be removed. Value should not be smaller
        /// </summary>
        int MaxDataSize { get; set; }

        /// <summary>
        /// The maximum size of network request/response body which is eligible
        /// for capture and storage
        /// </summary>
        int MaxNetworkBodySize { get; set; }

        /// <summary>
        /// Controls whether capturing of device and network names is enabled. If disabled a
        /// value of "redacted" will be used in place of a name
        /// </summary>
        bool CaptureDeviceAndNetworkNames { get; set; }

        /// <summary>
        /// Controls whether Summary field is defined as mandatory in bug reporting UI
        /// </summary>
        bool ReportSummaryRequired { get; set; }

        /// <summary>
        /// Controls whether Description field is defined as mandatory in bug reporting UI
        /// </summary>
        bool ReportDescriptionRequired { get; set; }

        /// <summary>
        /// Controls whether Email field is defined as mandatory in bug reporting UI
        /// </summary>
        bool ReportEmailRequired { get; set; }
    }
}

