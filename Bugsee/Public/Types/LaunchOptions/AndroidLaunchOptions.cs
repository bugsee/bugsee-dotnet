using System;
using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// Contains options that help you configure the behavior of Bugsee.
    /// </summary>
    public class AndroidLaunchOptions : BugseeLaunchOptions
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.AndroidLaunchOptions"/> class.
        /// </summary>
        public AndroidLaunchOptions() : base()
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

            NotificationBarTrigger = true;
            VideoMode = BugseeAndroidVideoMode.V3;
            VideoQuality = BugseeAndroidVideoQuality.Default;
            ServiceMode = false;
            LogLevel = BugseeLogLevel.Verbose;
            NetworkResponseReadAhead = false;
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
        /// Returns new instance with all options set to default values
        /// </summary>
        /// <returns>The default options.</returns>
        public static BugseeLaunchOptions GetDefaultOptions()
        {
            return new AndroidLaunchOptions();
        }

        /// <summary>
        /// Trigger report from notification bar
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool NotificationBarTrigger
        {
            get => (bool)this["NotificationBarTrigger"]!;
            set => this["NotificationBarTrigger"] = value;
        }

        /// <summary>
        /// Mode used to capture video
        /// </summary>
        public BugseeAndroidVideoMode VideoMode
        {
            get => (BugseeAndroidVideoMode)(int)this["VideoMode"]!;
            set => this["VideoMode"] = (int)value;
        }

        /// <summary>
        /// Should be used, when Bugsee is launched from service. If true, video is not recorded and
        /// recording is not stopped, when app goes to background; ShakeToTrigger and
        /// NotificationBarTrigger options are set to false automatically.
        /// </summary>
        /// <value><c>true</c> to enable; otherwise, <c>false</c>.</value>
        public bool ServiceMode
        {
            get => (bool)this["ServiceMode"]!;
            set => this["ServiceMode"] = value;
        }

        /// <summary>
        /// Minimal log level of Logcat messages, which will be attached to reports. Option has no effect if CaptureLogs option is false. Option has value of
        /// BugseeLogLevel type.
        /// </summary>
        /// <value>The log level.</value>
        public BugseeLogLevel LogLevel
        {
            get => (BugseeLogLevel)(int)this["LogLevel"]!;
            set => this["LogLevel"] = (int)value;
        }

        /// <summary>
        /// Gets or sets the video quality of the final encoded video
        /// </summary>
        public BugseeAndroidVideoQuality VideoQuality
        {
            get => (BugseeAndroidVideoQuality)(int)this["VideoQuality"]!;
            set => this["VideoQuality"] = (int)value;
        }

        /// <summary>
        /// EXPERIMENTAL. Controls the ReadAhead feature. When enabled, Bugsee will force
        /// response fetching regardless of the app behavior in that sense.
        ///
        /// Enabling this feature is similar behavior shown below to fetch all the requested data:
        /// <code>
        ///     var request = WebRequest.Create("https://example.com") as HttpWebRequest;
        ///     request.Method = "POST";
        ///     request.ContentType = "application/json";
        ///
        ///     var requestStream = request.GetRequestStream();
        ///     using (var writer = new StreamWriter(requestStream))
        ///         writer.Write("{ ... SOME JSON DATA ... }");
        ///
        ///     using (var response = await request.GetResponseAsync())
        ///     using (var responseStream = response.GetResponseStream())
        ///     using (var reader = new StreamReader(responseStream))
        ///     {
        ///         var result = reader.ReadToEnd();
        ///     }
        /// </code>
        /// </summary>
        public bool NetworkResponseReadAhead
        {
            get => Internals.BugseeGlobalOptions.IsNetworkReadAheadEnabled;
            set => Internals.BugseeGlobalOptions.IsNetworkReadAheadEnabled = value;
        }
    }
}
