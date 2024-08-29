using System;
using System.Collections.Generic;

namespace BugseePlugin
{
    internal class Element
    {
        public static Element FromDefaultValue(object? defaultValue)
        {
            var result = new Element();
            result.mDefaultValue = defaultValue;
            result.Value = defaultValue;
            return result;
        }

        public static Element FromCustomValue(object? customValue)
        {
            var result = new Element();
            result.Value = customValue;
            return result;
        }

        private Element()
        {
        }

        private object? mValue;
        private object? mDefaultValue;

        public object? Value
        {
            get => mValue;
            set => mValue = value;
        }

        public Object? DefaultValue { get => mDefaultValue; }
    }

    /// <summary>
    /// Base class for launch options. Must not be used
    /// directly. Use either AndroidLaunchOptions or
    /// IOSLaunchOptions instead.
    /// </summary>
    public class BugseeLaunchOptions : IBugseeLaunchOptions
    {
        private readonly IDictionary<string, Element> options;

        internal BugseeLaunchOptions()
        {
            this.options = new Dictionary<string, Element>();
            this.SetDefaults();
        }

        /// <summary>
        /// 
        /// </summary>
        protected virtual void SetDefaults()
        {
            MaxRecordingTime = 60;
            ShakeToReport = false;
            CrashReport = true;
            VideoEnabled = true;
            CaptureLogs = true;
            MonitorNetwork = true;
            ReportPrioritySelector = false;
            DefaultCrashPriority = BugseeSeverityLevel.Blocker;
            DefaultBugPriority = BugseeSeverityLevel.High;
            FrameRate = BugseeFrameRate.High;
            MaxDataSize = 50;
            WifiOnlyUpload = false;
            MaxNetworkBodySize = Internals.Utils.MAX_BODY_LENGTH;
            CaptureDeviceAndNetworkNames = false;
            ViewHierarchyEnabled = true;
            ReportSummaryRequired = false;
            ReportDescriptionRequired = false;
            ReportEmailRequired = false;
            ScreenshotEnabled = true;
            DetectAppExit = false;
        }

        /// <summary>
        /// Serializes options to the dictionary
        /// </summary>
        /// <returns></returns>
        public IDictionary<string, object> SerializeOptions()
        {
            var result = new Dictionary<string, object>();
            foreach (var entry in options)
            {
                if (entry.Value != null && entry.Value.Value != null && entry.Value.Value != entry.Value.DefaultValue)
                {
                    result[entry.Key] = entry.Value.Value;
                }
            }
            return result;
        }

        /// <summary>
        /// Resets all the options to their default values.
        /// </summary>
        public virtual void Reset()
        {
            this.options.Clear();
        }

        /// <summary>
        /// Sets custom option with provided key and value
        /// </summary>
        /// <param name="optionKey">Option key.</param>
        /// <param name="optionValue">Option value.</param>
        public void SetCustomOption(string optionKey, object optionValue)
        {
            // Add special handling for custom options here
            options[optionKey] = Element.FromCustomValue(optionValue);
        }

        internal void SetValueWithoutDefault(string key, object value)
        {
            if (options.ContainsKey(key))
            {
                options[key].Value = value;
            }
            else
            {
                var element = Element.FromCustomValue(value);
                options.Add(key, element);
            }
        }

        internal object? this[string key]
        {
            get
            {
                if (options.ContainsKey(key))
                {
                    return options[key].Value;
                }

                return null;
            }
            set
            {
                Element? element = null;
                if (!options.ContainsKey(key))
                {
                    element = Element.FromDefaultValue(value);
                    options.Add(key, element);
                }
                else
                {
                    element = options[key];
                }
                element.Value = value;
            }
        }

        /// <summary>
        /// Attempts to get the value and cast it to the specified type.
        /// </summary>
        /// <returns>Launch option value</returns>
        /// <param name="key">Launch option key</param>
        /// <typeparam name="T">The type to cast launch option to</typeparam>
        protected T? GetValueAs<T>(string key)
        {
            if (options.ContainsKey(key))
            {
                try
                {
                    var element = options[key];
                    return (element == null) ? default(T) : (T?)options[key].Value;
                }
                catch (Exception) { }
            }

            return default(T);
        }

        /// <summary>
        /// Gets or sets the frame rate.
        /// </summary>
        /// <value>The frame rate.</value>
        public BugseeFrameRate FrameRate
        {
            get => (BugseeFrameRate)(int)this["FrameRate"]!;
            set => this["FrameRate"] = (int)value;
        }

        /// <summary>
        /// Maximum recording duration
        /// </summary>
        /// <value>The max recording time.</value>
        public int MaxRecordingTime
        {
            get => (int)this["MaxRecordingTime"]!;
            set => this["MaxRecordingTime"] = value;
        }

        /// <summary>
        /// Shake gesture to trigger report
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ShakeToReport
        {
            get => (bool)this["ShakeToReport"]!;
            set => this["ShakeToReport"] = value;
        }

        /// <summary>
        /// Catch and report application crashes
        /// </summary>
        /// <value><c>true</c> if crash report; otherwise, <c>false</c>.</value>
        /// <remarks>
        /// iOS allows only one crash detector to be active at a time, if you insist
        /// on using an alternative solution for handling crashes, you might want to
        /// use this option and disable Bugsee from taking over.
        /// </remarks>
        public bool CrashReport
        {
            get => (bool)this["CrashReport"]!;
            set => this["CrashReport"] = value;
        }

        /// <summary>
        /// Enable video recording
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool VideoEnabled
        {
            get => (bool)this["VideoEnabled"]!;
            set => this["VideoEnabled"] = value;
        }

        /// <summary>
        /// Automatically capture all console logs
        /// </summary>
        /// <value><c>true</c> ito enable; otherwise, <c>false</c>.</value>
        public bool CaptureLogs
        {
            get => (bool)this["CaptureLogs"]!;
            set => this["CaptureLogs"] = value;
        }

        /// <summary>
        /// Capture network traffic
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool MonitorNetwork
        {
            get => (bool)this["MonitorNetwork"]!;
            set => this["MonitorNetwork"] = value;
        }

        /// <summary>
        /// Allow user to modify priority when reporting manually
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ReportPrioritySelector
        {
            get => (bool)this["BugseeReportPrioritySelector"]!;
            set => this["BugseeReportPrioritySelector"] = value;
        }

        /// <summary>
        /// Default priority for crashes
        /// </summary>
        /// <value>The default crash priority.</value>
        public BugseeSeverityLevel DefaultCrashPriority
        {
            get => (BugseeSeverityLevel)this["BugseeDefaultCrashPriority"]!;
            set => this["BugseeDefaultCrashPriority"] = value;
        }

        /// <summary>
        /// Default priority for bugs
        /// </summary>
        /// <value>The default bug priority.</value>
        public BugseeSeverityLevel DefaultBugPriority
        {
            get => (BugseeSeverityLevel)this["BugseeDefaultBugPriority"]!;
            set => this["BugseeDefaultBugPriority"] = value;
        }

        /// <summary>
        /// Attach screenshot to a report.
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ScreenshotEnabled
        {
            get
            {
                var result = this["ScreenshotEnabled"]!;
                return (result == null) ? VideoEnabled : (bool)result;
            }
            set => this["ScreenshotEnabled"] = value;
        }

        /// <summary>
        /// Enable View hierarchy capturing
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ViewHierarchyEnabled
        {
            get
            {
                var result = this["ViewHierarchyEnabled"]!;
                return (bool)result;
            }
            set => this["ViewHierarchyEnabled"] = value;
        }

        /// <summary>
        /// Upload reports only when a device is connected to a wifi network.
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool WifiOnlyUpload
        {
            get => (bool)this["WifiOnlyUpload"]!;
            set => this["WifiOnlyUpload"] = value;
        }

        /// <summary>
        /// Bugsee will avoid using more disk space than specified (in MB). If total Bugsee data size exceeds
        /// specified value, oldest recordings (even not sent) will be removed. Value should not be smaller
        /// than 10.
        /// </summary>
        /// <value>The size of the max data.</value>
        public int MaxDataSize
        {
            get => (int)this["MaxDataSize"]!;
            set => this["MaxDataSize"] = value;
        }

        /// <summary>
        /// The maximal size of network request/response body.
        /// </summary>
        /// <value>The maximal size of body in bytes.</value>
        public int MaxNetworkBodySize
        {
            get => (int)this["bodySizeLimit"]!;
            set
            {
                if (value >= Internals.Utils.MAX_BODY_LENGTH)  // Do not let set this less than default limit
                {
                    this["bodySizeLimit"] = Math.Min(Internals.Utils.MAX_BODY_SETTABLE_LENGTH, value);
                }
            }
        }

        /// <summary>
        /// Controls whether capturing of device and network names is enabled. If disabled a
        /// value of "redacted" will be used in place of a name
        /// </summary>
        public bool CaptureDeviceAndNetworkNames
        {
            get => (bool)this["CaptureDeviceAndNetworkNames"]!;
            set => this["CaptureDeviceAndNetworkNames"] = value;
        }

        /// <summary>
        /// Controls whether Summary field is defined as mandatory in bug reporting UI
        /// </summary>
        public bool ReportSummaryRequired
        {
            get => (bool)this["ReportSummaryRequired"]!;
            set => this["ReportSummaryRequired"] = value;
        }

        /// <summary>
        /// Controls whether Description field is defined as mandatory in bug reporting UI
        /// </summary>
        public bool ReportDescriptionRequired
        {
            get => (bool)this["ReportDescriptionRequired"]!;
            set => this["ReportDescriptionRequired"] = value;
        }

        /// <summary>
        /// Controls whether Email field is defined as mandatory in bug reporting UI
        /// </summary>
        public bool ReportEmailRequired
        {
            get => (bool)this["ReportEmailRequired"]!;
            set => this["ReportEmailRequired"] = value;
        }

        /// <summary>
        /// Detect any application process termination (i.e. user unloads an app, system
        /// terminates process, etc.) and report it as an error with "BugseeAppExit" domain.
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool DetectAppExit
        {
            get => (bool)this["DetectAppExit"]!;
            set => this["DetectAppExit"] = value;
        }
    }
}
