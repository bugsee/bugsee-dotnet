using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>The members every launch options object has (the contract of the previous SDK).</summary>
    public interface IBugseeLaunchOptions
    {
        /// <summary>See <see cref="BugseeLaunchOptions.SerializeOptions"/>.</summary>
        IDictionary<string, object> SerializeOptions();

        /// <summary>See <see cref="BugseeLaunchOptions.SetCustomOption"/>.</summary>
        void SetCustomOption(string optionKey, object optionValue);

        /// <summary>See <see cref="BugseeLaunchOptions.FrameRate"/>.</summary>
        BugseeFrameRate FrameRate { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.MaxRecordingTime"/>.</summary>
        int MaxRecordingTime { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ShakeToReport"/>.</summary>
        bool ShakeToReport { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.CrashReport"/>.</summary>
        bool CrashReport { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.VideoEnabled"/>.</summary>
        bool VideoEnabled { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.CaptureLogs"/>.</summary>
        bool CaptureLogs { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.MonitorNetwork"/>.</summary>
        bool MonitorNetwork { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ReportPrioritySelector"/>.</summary>
        bool ReportPrioritySelector { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.DefaultCrashPriority"/>.</summary>
        BugseeSeverityLevel DefaultCrashPriority { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.DefaultBugPriority"/>.</summary>
        BugseeSeverityLevel DefaultBugPriority { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ScreenshotEnabled"/>.</summary>
        bool ScreenshotEnabled { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ViewHierarchyEnabled"/>.</summary>
        bool ViewHierarchyEnabled { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.WifiOnlyUpload"/>.</summary>
        bool WifiOnlyUpload { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.MaxDataSize"/>.</summary>
        int MaxDataSize { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.MaxNetworkBodySize"/>.</summary>
        int MaxNetworkBodySize { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.CaptureDeviceAndNetworkNames"/>.</summary>
        bool CaptureDeviceAndNetworkNames { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ReportSummaryRequired"/>.</summary>
        bool ReportSummaryRequired { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ReportDescriptionRequired"/>.</summary>
        bool ReportDescriptionRequired { get; set; }

        /// <summary>See <see cref="BugseeLaunchOptions.ReportEmailRequired"/>.</summary>
        bool ReportEmailRequired { get; set; }
    }
}
